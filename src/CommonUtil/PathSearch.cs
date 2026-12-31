// バージョン: 1.0.0（変更点は doc/src/PathSearch/index.html の「更新履歴」を参照）

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace CommonUtil
{
    /// <summary>
    /// フォルダ以下を複数のスレッドで検索します。
    /// </summary>
    public class PathSearch
    {
        private const int MinThreadCount = 4;
        private const int MaxThreadCount = 16;

        private readonly NameMatcher matcher;

        // 指定したフォルダの下に別の指定したフォルダがあっても、同じフォルダを 2 回調べないために使う
        private readonly HashSet<string> roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> rootErrors = new List<string>();
        private readonly object queueLock = new object();
        private readonly object resultLock = new object();

        // 後に見つけたフォルダから調べて、待っているフォルダの数が増えすぎないようにする
        private readonly Stack<string> waiting = new Stack<string>();
        private readonly List<PathEntry> results = new List<PathEntry>();

        // 待っているフォルダと調べているフォルダの合計。0 になったら終わり
        private int remaining;
        private Exception error;
        private volatile bool isCancelled;
        private volatile bool isStopped;
        private long scannedCount;
        private int failedCount;
        private bool isStarted;

        /// <summary>
        /// 検索条件を指定して作成します。
        /// </summary>
        /// <param name="folderPaths">検索するフォルダの絶対パス（空の要素は無視する）。</param>
        /// <param name="searchText">検索文字列。</param>
        public PathSearch(string[] folderPaths, string searchText)
        {
            ThrowIfNull(folderPaths, "folderPaths");
            foreach (string folderPath in folderPaths)
            {
                // エクスプローラーの「パスのコピー」で付く二重引用符を取り除く
                string path = (folderPath ?? string.Empty).Trim().Trim('"');
                if (path.Length > 0)
                {
                    roots.Add(NormalizeRoot(path));
                }
            }

            if (roots.Count == 0)
            {
                throw new ArgumentException("フォルダを指定してください。");
            }

            matcher = new NameMatcher(searchText);
        }

        /// <summary>
        /// 中止したかどうかを取得します。
        /// </summary>
        public virtual bool IsCancelled
        {
            get { return isCancelled; }
        }

        /// <summary>
        /// 調べたフォルダとファイルの数を取得します。
        /// </summary>
        public virtual long ScannedCount
        {
            get { return Interlocked.Read(ref scannedCount); }
        }

        /// <summary>
        /// 読み取れなかったフォルダの数（指定したフォルダ自体は含まない）を取得します。
        /// </summary>
        public virtual int FailedCount
        {
            get { return Thread.VolatileRead(ref failedCount); }
        }

        /// <summary>
        /// 検索し、終わるか中止するまで待ちます（1 つのインスタンスで 1 回だけ呼び出せます）。
        /// </summary>
        /// <returns>場所、名前の順に並べた結果。</returns>
        public virtual List<PathEntry> Run()
        {
            lock (queueLock)
            {
                if (isStarted)
                {
                    throw new InvalidOperationException("検索は 1 つのインスタンスで 1 回だけ実行できます。");
                }

                isStarted = true;
                foreach (string root in roots)
                {
                    waiting.Push(root);
                }

                remaining = roots.Count;
            }

            // 処理の大半はディスクやネットワークの待ちなので、CPU の数より多いスレッドで並行して読み取る。
            // スレッド プールは待っている間にスレッドが増えにくいので使わない
            int threadCount = Math.Max(MinThreadCount, Math.Min(MaxThreadCount, Environment.ProcessorCount * 2));
            for (int i = 0; i < threadCount; i++)
            {
                new Thread(Work) { IsBackground = true, Name = "PathSearch" }.Start();
            }

            // 応答の無いネットワークを読み取っているスレッドがあっても、中止したらすぐに戻る
            lock (queueLock)
            {
                while (remaining > 0 && !isStopped)
                {
                    Monitor.Wait(queueLock);
                }

                if (error != null)
                {
                    ExceptionDispatchInfo.Capture(error).Throw();
                }
            }

            List<PathEntry> sorted;
            lock (resultLock)
            {
                sorted = new List<PathEntry>(results);
            }

            sorted.Sort(PathEntry.Compare);
            return sorted;
        }

        /// <summary>
        /// 検索を中止します。
        /// </summary>
        public virtual void Cancel()
        {
            isCancelled = true;
            Stop(null);
        }

        /// <summary>
        /// 見つけた順の結果のうち、まだコピーしていないものを追加します。
        /// </summary>
        /// <param name="destination">これまでにこのメソッドでコピーした結果の一覧。</param>
        public virtual void CopyNewResults(List<PathEntry> destination)
        {
            ThrowIfNull(destination, "destination");
            lock (resultLock)
            {
                destination.AddRange(results.GetRange(destination.Count, results.Count - destination.Count));
            }
        }

        /// <summary>
        /// 指定したフォルダのうち、読み取れなかったもののパスと理由を取得します。
        /// </summary>
        /// <returns>「パス: 理由」の一覧。</returns>
        public virtual IList<string> GetRootErrors()
        {
            lock (resultLock)
            {
                return rootErrors.ToArray();
            }
        }

        /// <summary>
        /// 検索文字列から作成した判定の条件を取得します。
        /// </summary>
        protected NameMatcher Matcher
        {
            get { return matcher; }
        }

        /// <summary>
        /// 見つけたフォルダまたはファイルを結果に含めるかどうかを判定します（複数のスレッドから同時に呼び出されます）。
        /// </summary>
        /// <param name="directoryPath">保存されているフォルダのパス。</param>
        /// <param name="name">名前。</param>
        /// <param name="isDirectory">フォルダの場合は true。</param>
        /// <returns>結果に含める場合は true。</returns>
        protected virtual bool IsMatch(string directoryPath, string name, bool isDirectory)
        {
            return matcher.IsMatch(name);
        }

        /// <summary>
        /// 検索するフォルダのパスを、末尾の \ や .. などを含まない絶対パスにします。
        /// </summary>
        /// <param name="folderPath">フォルダの絶対パス。</param>
        /// <returns>変換したパス。</returns>
        protected static string NormalizeRoot(string folderPath)
        {
            ThrowIfNullOrEmpty(folderPath, "folderPath");
            string path = folderPath.Replace('/', '\\');
            if (path.Length == 2 && path[1] == ':')
            {
                path += "\\";
            }

            // カレント ディレクトリによって指すものが変わるパスは受け付けない
            bool isDrivePath = path.Length >= 3 && path[1] == ':' && path[2] == '\\';
            if (!isDrivePath && !path.StartsWith("\\\\", StringComparison.Ordinal))
            {
                throw new PathSearchFolderException("フォルダは絶対パスで指定してください。", folderPath);
            }

            path = GetFullPath(path).TrimEnd('\\');
            return path.Length == 2 ? path + "\\" : path;
        }

        /// <summary>
        /// .. などを含まないパスにします（Path.GetFullPath は 260 文字以上のパスで例外になるので使いません）。
        /// </summary>
        private static string GetFullPath(string path)
        {
            var buffer = new StringBuilder(NativeMethods.MaxExtendedPath);
            int length = NativeMethods.GetFullPathName(path, buffer.Capacity, buffer, IntPtr.Zero);
            if (length == 0 || length >= buffer.Capacity)
            {
                throw new PathSearchFolderException("フォルダのパスが正しくありません。", path);
            }

            return buffer.ToString();
        }

        /// <summary>
        /// 260 文字以上のパスも読み取れる形式にします。
        /// </summary>
        private static string ToExtendedPath(string path)
        {
            return path.StartsWith("\\\\", StringComparison.Ordinal) ? "\\\\?\\UNC\\" + path.Substring(2) : "\\\\?\\" + path;
        }

        private void Stop(Exception reason)
        {
            lock (queueLock)
            {
                error = error ?? reason;
                isStopped = true;
                Monitor.PulseAll(queueLock);
            }
        }

        private void Work()
        {
            try
            {
                var folders = new List<string>();
                var found = new List<PathEntry>();
                while (true)
                {
                    string folder;
                    lock (queueLock)
                    {
                        while (waiting.Count == 0 && remaining > 0 && !isStopped)
                        {
                            Monitor.Wait(queueLock);
                        }

                        if (isStopped || remaining == 0)
                        {
                            return;
                        }

                        folder = waiting.Pop();
                    }

                    // ロックを減らすため、1 つのフォルダを読み終わってからまとめて追加する
                    folders.Clear();
                    found.Clear();
                    ReadFolder(folder, folders, found);
                    Complete(folders, found);
                }
            }
            catch (Exception ex)
            {
                // スレッドの例外でアプリが終了しないよう、Run の呼び出し元に伝える
                Stop(ex);
            }
        }

        private void Complete(List<string> folders, List<PathEntry> found)
        {
            if (found.Count > 0)
            {
                lock (resultLock)
                {
                    // 中止して戻った後に結果を増やさない
                    if (!isStopped)
                    {
                        results.AddRange(found);
                    }
                }
            }

            lock (queueLock)
            {
                foreach (string folder in folders)
                {
                    waiting.Push(folder);
                }

                remaining += folders.Count - 1;
                if (remaining == 0 || folders.Count > 1)
                {
                    Monitor.PulseAll(queueLock);
                }
            }
        }

        private void ReadFolder(string folder, List<string> folders, List<PathEntry> found)
        {
            int count = 0;
            NativeMethods.FindData data;
            using (NativeMethods.SafeFindHandle handle = NativeMethods.FindFirstFileEx(
                PathEntry.Combine(ToExtendedPath(folder), "*"),
                NativeMethods.FindExInfoBasic,
                out data,
                NativeMethods.FindExSearchNameMatch,
                IntPtr.Zero,
                NativeMethods.FindFirstExLargeFetch))
            {
                int code = handle.IsInvalid ? Marshal.GetLastWin32Error() : 0;
                if (code == NativeMethods.ErrorFileNotFound)
                {
                    // ドライブのルートに何も無い場合（ルート以外では . と .. が必ず見つかる）
                    return;
                }

                while (code == 0 && !isStopped)
                {
                    string name = data.FileName;
                    if (name != "." && name != "..")
                    {
                        count++;
                        bool isDirectory = (data.Attributes & NativeMethods.AttributeDirectory) != 0;
                        if (IsMatch(folder, name, isDirectory))
                        {
                            found.Add(new PathEntry(folder, name, isDirectory));
                        }

                        if (isDirectory && !IsLink(ref data))
                        {
                            // 指定したフォルダは最初に登録してあるので、ここでは追加しない
                            string path = PathEntry.Combine(folder, name);
                            if (!roots.Contains(path))
                            {
                                folders.Add(path);
                            }
                        }
                    }

                    if (!NativeMethods.FindNextFile(handle, out data))
                    {
                        code = Marshal.GetLastWin32Error();
                    }
                }

                Interlocked.Add(ref scannedCount, count);
                if (code != 0 && code != NativeMethods.ErrorNoMoreFiles)
                {
                    // 読み取れないフォルダがあっても、ほかのフォルダの検索は続ける
                    if (roots.Contains(folder))
                    {
                        lock (resultLock)
                        {
                            rootErrors.Add(folder + ": " + new Win32Exception(code).Message);
                        }

                        return;
                    }

                    Interlocked.Increment(ref failedCount);
                }
            }
        }

        /// <summary>
        /// ジャンクションやシンボリック リンクかどうかを判定します（OneDrive のフォルダなどは含みません）。
        /// </summary>
        private static bool IsLink(ref NativeMethods.FindData data)
        {
            // リンク先へ進むと、同じ場所を何度も調べたり、終わらなくなったりする
            return (data.Attributes & NativeMethods.AttributeReparsePoint) != 0
                && (data.ReparseTag & NativeMethods.ReparseTagNameSurrogate) != 0;
        }

        /// <summary>
        /// 値が null の場合に <see cref="ArgumentNullException"/> を投げます。
        /// </summary>
        private static void ThrowIfNull(object value, string paramName)
        {
            if (value == null)
            {
                throw new ArgumentNullException(paramName);
            }
        }

        /// <summary>
        /// 文字列が null または空文字列の場合に例外を投げます。
        /// </summary>
        private static void ThrowIfNullOrEmpty(string value, string paramName)
        {
            ThrowIfNull(value, paramName);
            if (value.Length == 0)
            {
                throw new ArgumentException("空文字列は指定できません。", paramName);
            }
        }

        private class NativeMethods
        {
            // 短い名前を取得せず、1 回の問い合わせで多くの項目を読み取る（どちらも高速化のため。Windows 7 以降）
            public const int FindExInfoBasic = 1;
            public const int FindFirstExLargeFetch = 2;
            public const int FindExSearchNameMatch = 0;

            public const uint AttributeDirectory = 0x10;
            public const uint AttributeReparsePoint = 0x400;
            public const uint ReparseTagNameSurrogate = 0x20000000;
            public const int MaxExtendedPath = 32768;
            public const int ErrorFileNotFound = 2;
            public const int ErrorNoMoreFiles = 18;

            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "GetFullPathNameW", ExactSpelling = true)]
            public static extern int GetFullPathName(string fileName, int bufferLength, StringBuilder buffer, IntPtr filePart);

            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "FindFirstFileExW", ExactSpelling = true)]
            public static extern SafeFindHandle FindFirstFileEx(
                string fileName, int infoLevel, out FindData data, int searchOp, IntPtr searchFilter, int additionalFlags);

            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "FindNextFileW", ExactSpelling = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool FindNextFile(SafeFindHandle handle, out FindData data);

            [DllImport("kernel32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            private static extern bool FindClose(IntPtr handle);

            [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
            public struct FindData
            {
                public uint Attributes;
                public uint CreationTimeLow;
                public uint CreationTimeHigh;
                public uint LastAccessTimeLow;
                public uint LastAccessTimeHigh;
                public uint LastWriteTimeLow;
                public uint LastWriteTimeHigh;
                public uint FileSizeHigh;
                public uint FileSizeLow;
                public uint ReparseTag;
                public uint Reserved;

                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
                public string FileName;

                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)]
                public string AlternateFileName;
            }

            public class SafeFindHandle : SafeHandleZeroOrMinusOneIsInvalid
            {
                private SafeFindHandle()
                    : base(true)
                {
                }

                protected override bool ReleaseHandle()
                {
                    return FindClose(handle);
                }
            }
        }
    }

    /// <summary>
    /// 見つかったフォルダまたはファイルを表します。
    /// </summary>
    public class PathEntry
    {
        private readonly string directoryPath;
        private readonly string name;
        private readonly bool isDirectory;

        /// <summary>
        /// 見つかったフォルダまたはファイルの情報を作成します。
        /// </summary>
        /// <param name="directoryPath">保存されているフォルダのパス。</param>
        /// <param name="name">名前。</param>
        /// <param name="isDirectory">フォルダの場合は true。</param>
        public PathEntry(string directoryPath, string name, bool isDirectory)
        {
            ThrowIfNullOrEmpty(directoryPath, "directoryPath");
            ThrowIfNullOrEmpty(name, "name");
            this.directoryPath = directoryPath;
            this.name = name;
            this.isDirectory = isDirectory;
        }

        /// <summary>
        /// 保存されているフォルダのパスを取得します。
        /// </summary>
        public virtual string DirectoryPath
        {
            get { return directoryPath; }
        }

        /// <summary>
        /// 名前を取得します。
        /// </summary>
        public virtual string Name
        {
            get { return name; }
        }

        /// <summary>
        /// フォルダかどうかを取得します。
        /// </summary>
        public virtual bool IsDirectory
        {
            get { return isDirectory; }
        }

        /// <summary>
        /// 絶対パスを取得します。
        /// </summary>
        public virtual string FullPath
        {
            get { return Combine(DirectoryPath, Name); }
        }

        /// <summary>
        /// フォルダのパスと名前をつなげます。
        /// </summary>
        /// <param name="directoryPath">フォルダのパス。</param>
        /// <param name="name">名前。</param>
        /// <returns>つなげたパス。</returns>
        public static string Combine(string directoryPath, string name)
        {
            ThrowIfNull(directoryPath, "directoryPath");
            ThrowIfNull(name, "name");
            return directoryPath.EndsWith("\\", StringComparison.Ordinal) ? directoryPath + name : directoryPath + "\\" + name;
        }

        /// <summary>
        /// 場所、名前の順に、大文字と小文字を区別しないで比較します。
        /// </summary>
        /// <param name="x">比較する値。</param>
        /// <param name="y">比較する値。</param>
        /// <returns>x が前なら負、後なら正、同じなら 0。</returns>
        public static int Compare(PathEntry x, PathEntry y)
        {
            ThrowIfNull(x, "x");
            ThrowIfNull(y, "y");
            int result = string.Compare(x.DirectoryPath, y.DirectoryPath, StringComparison.OrdinalIgnoreCase);
            return result != 0 ? result : string.Compare(x.Name, y.Name, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 値が null の場合に <see cref="ArgumentNullException"/> を投げます。
        /// </summary>
        private static void ThrowIfNull(object value, string paramName)
        {
            if (value == null)
            {
                throw new ArgumentNullException(paramName);
            }
        }

        /// <summary>
        /// 文字列が null または空文字列の場合に例外を投げます。
        /// </summary>
        private static void ThrowIfNullOrEmpty(string value, string paramName)
        {
            ThrowIfNull(value, paramName);
            if (value.Length == 0)
            {
                throw new ArgumentException("空文字列は指定できません。", paramName);
            }
        }
    }

    /// <summary>
    /// 名前が検索文字列に一致するかどうかを判定します。
    /// </summary>
    public class NameMatcher
    {
        private static readonly char[] Wildcards = { '*', '?' };

        private readonly List<string> parts = new List<string>();
        private readonly List<string> patterns = new List<string>();

        /// <summary>
        /// 検索文字列を空白で区切り、判定の条件を作成します。
        /// </summary>
        /// <param name="searchText">検索文字列。</param>
        public NameMatcher(string searchText)
        {
            foreach (string term in (searchText ?? string.Empty).Split((char[])null, StringSplitOptions.RemoveEmptyEntries))
            {
                if (term.IndexOfAny(Wildcards) >= 0)
                {
                    patterns.Add(term.ToUpperInvariant());
                }
                else
                {
                    parts.Add(term);
                }
            }

            if (parts.Count == 0 && patterns.Count == 0)
            {
                throw new ArgumentException("検索文字列を入力してください。");
            }
        }

        /// <summary>
        /// 名前がすべての条件に一致するかどうかを判定します。
        /// </summary>
        /// <param name="name">フォルダまたはファイルの名前。</param>
        /// <returns>一致する場合は true。</returns>
        public virtual bool IsMatch(string name)
        {
            ThrowIfNull(name, "name");
            foreach (string part in parts)
            {
                if (name.IndexOf(part, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return false;
                }
            }

            foreach (string pattern in patterns)
            {
                if (!IsWildcardMatch(name, pattern))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// 名前の全体がワイルドカード（* と ?）を含むパターンに一致するかどうかを判定します。
        /// </summary>
        /// <param name="name">フォルダまたはファイルの名前。</param>
        /// <param name="upperPattern">大文字にしたパターン。</param>
        /// <returns>一致する場合は true。</returns>
        protected static bool IsWildcardMatch(string name, string upperPattern)
        {
            ThrowIfNull(name, "name");
            ThrowIfNull(upperPattern, "upperPattern");
            int n = 0;
            int p = 0;
            int star = -1;
            int retry = 0;
            while (n < name.Length)
            {
                // 名前には * を使えないので、パターンの * は必ずワイルドカードとして扱ってよい
                if (p < upperPattern.Length && upperPattern[p] == '*')
                {
                    star = p++;
                    retry = n;
                }
                else if (p < upperPattern.Length && (upperPattern[p] == '?' || upperPattern[p] == char.ToUpperInvariant(name[n])))
                {
                    p++;
                    n++;
                }
                else if (star >= 0)
                {
                    // 直前の * に含める文字を 1 つ増やしてやり直す
                    p = star + 1;
                    n = ++retry;
                }
                else
                {
                    return false;
                }
            }

            while (p < upperPattern.Length && upperPattern[p] == '*')
            {
                p++;
            }

            return p == upperPattern.Length;
        }

        /// <summary>
        /// 値が null の場合に <see cref="ArgumentNullException"/> を投げます。
        /// </summary>
        private static void ThrowIfNull(object value, string paramName)
        {
            if (value == null)
            {
                throw new ArgumentNullException(paramName);
            }
        }
    }

    /// <summary>
    /// 検索するフォルダのパスが正しくないことを表す例外です。
    /// </summary>
    public class PathSearchFolderException : ArgumentException
    {
        private readonly string folderPath;

        /// <summary>
        /// メッセージと、正しくないパスを指定して作成します。
        /// </summary>
        /// <param name="message">パスを含まないメッセージ。</param>
        /// <param name="folderPath">正しくないパス。</param>
        public PathSearchFolderException(string message, string folderPath)
            : base(message)
        {
            this.folderPath = folderPath;
        }

        /// <summary>
        /// 正しくないパスを取得します。
        /// </summary>
        public virtual string FolderPath
        {
            get { return folderPath; }
        }
    }
}
