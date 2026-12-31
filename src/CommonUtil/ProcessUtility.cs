// バージョン: 1.2.0（変更点は doc/src/ProcessUtility/index.html の「更新履歴」を参照）

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace CommonUtil
{
    /// <summary>
    /// フォルダ・ファイル・URL を、エクスプローラーや既定のアプリ、VSCode で開くメソッドと、コマンドを実行して出力を取得するメソッドを提供します。
    /// </summary>
    public class ProcessUtility
    {
        /// <summary>
        /// 強制終了した後に、プロセスの終了と出力の読み取りの完了を待つ時間の上限（ミリ秒）です。
        /// </summary>
        private const int KillWaitMilliseconds = 5000;

        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected ProcessUtility()
        {
        }

        /// <summary>
        /// フォルダ、またはファイルのあるフォルダをエクスプローラーで開きます。
        /// </summary>
        /// <param name="path">フォルダまたはファイルのパス。</param>
        public static void OpenDirByExplorer(string path)
        {
            string directory = FindDirectory(path);
            if (directory != null)
            {
                // コンマや空白を含むパスも 1 つの引数として渡すため、二重引用符で囲む
                StartProcess(new ProcessStartInfo(GetExplorerPath(), "\"" + directory + "\""));
            }
        }

        /// <summary>
        /// ファイルのあるフォルダを、ファイルを選択した状態でエクスプローラーで開きます。
        /// </summary>
        /// <param name="path">選択するファイルのパス。</param>
        /// <returns>開いた場合は true、ファイルが存在しない場合は false。</returns>
        public static bool TrySelectFileByExplorer(string path)
        {
            ProcessStartInfo startInfo = CreateSelectFileStartInfo(path);
            if (startInfo == null)
            {
                return false;
            }

            StartProcess(startInfo);
            return true;
        }

        /// <summary>
        /// ファイルを指定したフォルダへコピーし、コピー先のファイルを既定のアプリで開きます。
        /// </summary>
        /// <param name="path">開くファイルのパス。</param>
        /// <param name="copyDirPath">コピー先のフォルダのパス。</param>
        public static void OpenFileWithCopy(string path, string copyDirPath)
        {
            string copiedPath = CopyToDirectory(path, copyDirPath);
            if (copiedPath != null)
            {
                StartProcess(new ProcessStartInfo(copiedPath));
            }
        }

        /// <summary>
        /// 絶対 URL として正しい形式の場合だけ、URL を既定のアプリで開きます。
        /// </summary>
        /// <param name="url">開く URL。</param>
        public static void OpenWebUrl(string url)
        {
            if (Uri.IsWellFormedUriString(url, UriKind.Absolute))
            {
                StartProcess(new ProcessStartInfo(url));
            }
        }

        /// <summary>
        /// ワークスペース ファイルを VSCode で開きます。
        /// </summary>
        /// <param name="workspaceFile">開くワークスペース ファイルのパス。</param>
        /// <param name="vsCodeExePath">VSCode の実行ファイルのパス。</param>
        public static void OpenInVsCode(string workspaceFile, string vsCodeExePath)
        {
            StartProcess(CreateVsCodeStartInfo(workspaceFile, vsCodeExePath));
        }

        /// <summary>
        /// コマンドを実行し、終了するまで待って終了コードと出力を返します。
        /// </summary>
        /// <param name="fileName">実行ファイルのパスまたは名前。</param>
        /// <param name="arguments">コマンド ライン引数。</param>
        /// <returns>実行した結果。</returns>
        public static ProcessRunResult Run(string fileName, string arguments)
        {
            return Run(fileName, arguments, Timeout.Infinite);
        }

        /// <summary>
        /// コマンドを実行し、終了するかタイムアウトするまで待って終了コードと出力を返します。
        /// </summary>
        /// <param name="fileName">実行ファイルのパスまたは名前。</param>
        /// <param name="arguments">コマンド ライン引数。</param>
        /// <param name="timeoutMilliseconds">終了を待つ時間の上限（ミリ秒）。-1 の場合は無制限。</param>
        /// <returns>実行した結果。</returns>
        public static ProcessRunResult Run(string fileName, string arguments, int timeoutMilliseconds)
        {
            return Run(fileName, arguments, timeoutMilliseconds, null, null);
        }

        /// <summary>
        /// 作業フォルダと出力の文字コードを指定してコマンドを実行し、終了するかタイムアウトするまで待って終了コードと出力を返します。
        /// </summary>
        /// <param name="fileName">実行ファイルのパスまたは名前。</param>
        /// <param name="arguments">コマンド ライン引数。</param>
        /// <param name="timeoutMilliseconds">終了を待つ時間の上限（ミリ秒）。-1 の場合は無制限。</param>
        /// <param name="workingDirectory">作業フォルダのパス。null の場合は現在のカレント ディレクトリ。</param>
        /// <param name="outputEncoding">標準出力と標準エラーの文字コード。null の場合は既定の文字コード。</param>
        /// <returns>実行した結果。</returns>
        public static ProcessRunResult Run(string fileName, string arguments, int timeoutMilliseconds, string workingDirectory, Encoding outputEncoding)
        {
            return RunProcess(CreateRunStartInfo(fileName, arguments, workingDirectory, outputEncoding), timeoutMilliseconds);
        }

        /// <summary>
        /// パスがフォルダならそのフォルダ、ファイルならファイルのあるフォルダの絶対パスを返します。
        /// </summary>
        /// <param name="path">フォルダまたはファイルのパス。</param>
        /// <returns>フォルダの絶対パス。どちらも存在しない場合は null。</returns>
        protected static string FindDirectory(string path)
        {
            if (Directory.Exists(path))
            {
                return Path.GetFullPath(path);
            }

            // ファイル名だけの相対パスでもフォルダを求められるよう、絶対パスにしてから取り出す
            return File.Exists(path) ? Path.GetDirectoryName(Path.GetFullPath(path)) : null;
        }

        /// <summary>
        /// ファイルを選択した状態でエクスプローラーを開くための起動情報を作ります。
        /// </summary>
        /// <param name="path">選択するファイルのパス。</param>
        /// <returns>エクスプローラーの起動情報。ファイルが存在しない場合は null。</returns>
        protected static ProcessStartInfo CreateSelectFileStartInfo(string path)
        {
            // エクスプローラーは相対パスや / 区切りのパスを選択できないので、絶対パスにする
            return File.Exists(path)
                ? new ProcessStartInfo(GetExplorerPath(), "/select,\"" + Path.GetFullPath(path) + "\"")
                : null;
        }

        /// <summary>
        /// ファイルを指定したフォルダへ同じ名前で上書きコピーします。
        /// </summary>
        /// <param name="path">コピーするファイルのパス。</param>
        /// <param name="copyDirPath">コピー先のフォルダのパス。</param>
        /// <returns>コピー先のファイルの絶対パス。コピーするファイルが存在しない場合は null。</returns>
        protected static string CopyToDirectory(string path, string copyDirPath)
        {
            ThrowIfNullOrEmpty(copyDirPath, "copyDirPath");
            if (!File.Exists(path))
            {
                return null;
            }

            string copiedPath = Path.GetFullPath(Path.Combine(copyDirPath, Path.GetFileName(path)));
            File.Copy(path, copiedPath, true);

            // 読み取り専用・隠しファイル・システムの属性もコピーされ、次に上書きできなくなるため外す
            File.SetAttributes(copiedPath, File.GetAttributes(copiedPath) & ~(FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System));
            return copiedPath;
        }

        /// <summary>
        /// ワークスペース ファイルを VSCode で開くための起動情報を作ります。
        /// </summary>
        /// <param name="workspaceFile">開くワークスペース ファイルのパス。</param>
        /// <param name="vsCodeExePath">VSCode の実行ファイルのパス。</param>
        /// <returns>VSCode の起動情報。</returns>
        protected static ProcessStartInfo CreateVsCodeStartInfo(string workspaceFile, string vsCodeExePath)
        {
            ThrowIfNullOrEmpty(workspaceFile, "workspaceFile");
            ThrowIfNullOrEmpty(vsCodeExePath, "vsCodeExePath");

            if (workspaceFile.IndexOf('"') >= 0)
            {
                throw new ArgumentException("二重引用符を含むパスは指定できません。", "workspaceFile");
            }

            // - で始まると、ファイルではなく VSCode のオプションとして解釈される
            if (workspaceFile[0] == '-')
            {
                throw new ArgumentException("- で始まるパスは指定できません。", "workspaceFile");
            }

            // 末尾の \ が閉じの二重引用符をエスケープしないよう、末尾の \ だけ 2 重にする
            int trailingCount = workspaceFile.Length - workspaceFile.TrimEnd('\\').Length;
            string arguments = "--no-sandbox \"" + workspaceFile + new string('\\', trailingCount) + "\"";

            var startInfo = new ProcessStartInfo(vsCodeExePath, arguments);
            startInfo.UseShellExecute = false;
            return startInfo;
        }

        /// <summary>
        /// プロセスを起動し、終了を待たずに戻ります。
        /// </summary>
        /// <param name="startInfo">起動情報。</param>
        protected static void StartProcess(ProcessStartInfo startInfo)
        {
            ThrowIfNull(startInfo, "startInfo");

            // Dispose してもプロセスは終了しない（既存のプロセスで開いた場合は null が返る）
            using (Process.Start(startInfo))
            {
            }
        }

        /// <summary>
        /// コンソール ウィンドウを表示せずにコマンドを実行するための起動情報を作ります。
        /// </summary>
        /// <param name="fileName">実行ファイルのパスまたは名前。</param>
        /// <param name="arguments">コマンド ライン引数。</param>
        /// <param name="workingDirectory">作業フォルダのパス。null の場合は現在のカレント ディレクトリ。</param>
        /// <param name="outputEncoding">標準出力と標準エラーの文字コード。null の場合は既定の文字コード。</param>
        /// <returns>コマンドの起動情報。</returns>
        protected static ProcessStartInfo CreateRunStartInfo(string fileName, string arguments, string workingDirectory, Encoding outputEncoding)
        {
            ThrowIfNullOrEmpty(fileName, "fileName");

            var startInfo = new ProcessStartInfo(fileName, arguments ?? string.Empty);
            startInfo.CreateNoWindow = true;
            startInfo.WorkingDirectory = workingDirectory ?? string.Empty;
            SetRedirection(startInfo);
            startInfo.StandardOutputEncoding = outputEncoding;
            startInfo.StandardErrorEncoding = outputEncoding;
            return startInfo;
        }

        /// <summary>
        /// プロセスを起動し、終了するかタイムアウトするまで待って終了コードと出力を返します。
        /// </summary>
        /// <param name="startInfo">起動情報。</param>
        /// <param name="timeoutMilliseconds">終了を待つ時間の上限（ミリ秒）。-1 の場合は無制限。</param>
        /// <returns>実行した結果。</returns>
        protected static ProcessRunResult RunProcess(ProcessStartInfo startInfo, int timeoutMilliseconds)
        {
            ThrowIfNull(startInfo, "startInfo");
            ThrowIfOutOfRange(timeoutMilliseconds, Timeout.Infinite, int.MaxValue, "timeoutMilliseconds");
            SetRedirection(startInfo);

            // ジョブに入れておくと、途中のプロセスが先に終了していても、残った子孫のプロセスをまとめて終了できる
            using (SafeFileHandle job = NativeMethods.CreateJobObject(IntPtr.Zero, null))
            using (var process = new Process())
            {
                process.StartInfo = startInfo;
                var stopwatch = Stopwatch.StartNew();
                process.Start();

                // 失敗しても（ジョブの入れ子ができない Windows 7 など）、親子関係をたどって終了できるので続ける
                NativeMethods.AssignProcessToJobObject(job, process.Handle);

                // 片方の出力が一杯になって止まらないよう、標準出力と標準エラーを別々のスレッドで同時に読む
                var output = new OutputReader(process.StandardOutput);
                var error = new OutputReader(process.StandardError);

                // 入力を待つコマンドが止まったままにならないよう、すぐに入力の終わりを知らせる
                process.StandardInput.Close();

                bool completed = WaitForCompletion(process, output, error, stopwatch, timeoutMilliseconds);
                if (!completed)
                {
                    KillProcessTree(process, job);
                    WaitForCompletion(process, output, error, Stopwatch.StartNew(), KillWaitMilliseconds);
                }

                var result = new ProcessRunResult();
                result.TimedOut = !completed;
                result.ExitCode = completed ? process.ExitCode : (int?)null;
                result.StandardOutput = output.GetText();
                result.StandardError = error.GetText();
                return result;
            }
        }

        /// <summary>
        /// エクスプローラーの実行ファイルのパスを返します。
        /// </summary>
        private static string GetExplorerPath()
        {
            // カレント ディレクトリなどにある同名のファイルを起動しないよう、Windows フォルダのものを指定する
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "EXPLORER.EXE");
        }

        /// <summary>
        /// 標準入出力をリダイレクトする設定にします。
        /// </summary>
        private static void SetRedirection(ProcessStartInfo startInfo)
        {
            startInfo.UseShellExecute = false;
            startInfo.RedirectStandardInput = true;
            startInfo.RedirectStandardOutput = true;
            startInfo.RedirectStandardError = true;
        }

        /// <summary>
        /// プロセスが終了し、出力をすべて読み終わるまで待ちます。
        /// </summary>
        private static bool WaitForCompletion(Process process, OutputReader output, OutputReader error, Stopwatch stopwatch, int timeoutMilliseconds)
        {
            return process.WaitForExit(GetRemaining(stopwatch, timeoutMilliseconds))
                && output.Wait(GetRemaining(stopwatch, timeoutMilliseconds))
                && error.Wait(GetRemaining(stopwatch, timeoutMilliseconds));
        }

        /// <summary>
        /// タイムアウトまでの残り時間（ミリ秒）を返します。
        /// </summary>
        private static int GetRemaining(Stopwatch stopwatch, int timeoutMilliseconds)
        {
            return timeoutMilliseconds == Timeout.Infinite
                ? Timeout.Infinite
                : (int)Math.Max(0, timeoutMilliseconds - stopwatch.ElapsedMilliseconds);
        }

        /// <summary>
        /// プロセスと、その子孫のプロセスを強制終了します。
        /// </summary>
        private static void KillProcessTree(Process process, SafeFileHandle job)
        {
            // ジョブに入れる前に起動した子プロセスや、ジョブに入れられなかった場合のため、親子関係でも探しておく
            List<Process> descendants = FindDescendants(process);
            try
            {
                NativeMethods.TerminateJobObject(job, 1);

                // 子プロセスの終了を受けて次のコマンドを実行しないよう、親から順に終了する
                KillProcess(process);
                descendants.ForEach(KillProcess);
            }
            finally
            {
                descendants.ForEach(descendant => descendant.Dispose());
            }
        }

        /// <summary>
        /// プロセスを強制終了します（既に終了している場合や、終了できない場合は何もしません）。
        /// </summary>
        private static void KillProcess(Process process)
        {
            try
            {
                process.Kill();
            }
            catch (InvalidOperationException)
            {
            }
            catch (Win32Exception)
            {
            }
        }

        /// <summary>
        /// 実行中の子孫のプロセスを、親に近い順に返します。
        /// </summary>
        private static List<Process> FindDescendants(Process root)
        {
            DateTime snapshotTime = DateTime.Now;
            List<KeyValuePair<int, int>> entries = GetProcessEntries();
            var descendants = new List<Process>();
            for (int i = -1; i < descendants.Count; i++)
            {
                Process parent = i < 0 ? root : descendants[i];
                foreach (KeyValuePair<int, int> entry in entries)
                {
                    if (entry.Value == parent.Id)
                    {
                        Process child = OpenChildProcess(entry.Key, parent.StartTime, snapshotTime);
                        if (child != null)
                        {
                            descendants.Add(child);
                        }
                    }
                }
            }

            return descendants;
        }

        /// <summary>
        /// 開始日時が指定した範囲にあるプロセスを開きます（範囲外の場合や開けない場合は null）。
        /// </summary>
        private static Process OpenChildProcess(int processId, DateTime minStartTime, DateTime maxStartTime)
        {
            Process process = null;
            try
            {
                process = Process.GetProcessById(processId);

                // ハンドルを開いたままにして、確認してから終了するまでの間に ID が別のプロセスに再利用されないようにする
                IntPtr handle = process.Handle;

                // ID の再利用で親子に見えるだけの、無関係なプロセスを除く
                if (handle != IntPtr.Zero && process.StartTime >= minStartTime && process.StartTime <= maxStartTime)
                {
                    return process;
                }
            }
            catch (ArgumentException)
            {
            }
            catch (InvalidOperationException)
            {
            }
            catch (Win32Exception)
            {
            }

            if (process != null)
            {
                process.Dispose();
            }

            return null;
        }

        /// <summary>
        /// 実行中のすべてのプロセスの ID（キー）と親プロセスの ID（値）を返します。
        /// </summary>
        private static List<KeyValuePair<int, int>> GetProcessEntries()
        {
            var entries = new List<KeyValuePair<int, int>>();
            using (SafeFileHandle snapshot = NativeMethods.CreateToolhelp32Snapshot(NativeMethods.TH32CS_SNAPPROCESS, 0))
            {
                if (snapshot.IsInvalid)
                {
                    return entries;
                }

                var entry = new NativeMethods.PROCESSENTRY32();
                entry.dwSize = Marshal.SizeOf(typeof(NativeMethods.PROCESSENTRY32));
                for (bool found = NativeMethods.Process32First(snapshot, ref entry); found; found = NativeMethods.Process32Next(snapshot, ref entry))
                {
                    entries.Add(new KeyValuePair<int, int>(entry.th32ProcessID, entry.th32ParentProcessID));
                }
            }

            return entries;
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

        /// <summary>
        /// 整数が範囲外の場合に <see cref="ArgumentOutOfRangeException"/> を投げます。
        /// </summary>
        private static void ThrowIfOutOfRange(int value, int min, int max, string paramName)
        {
            if (value < min || value > max)
            {
                throw new ArgumentOutOfRangeException(
                    paramName,
                    value,
                    string.Format("{0} 以上 {1} 以下の値を指定してください。", min, max));
            }
        }

        /// <summary>
        /// 出力を専用のスレッドで最後まで読み取ります。
        /// </summary>
        private class OutputReader
        {
            private readonly StreamReader reader;
            private readonly StringBuilder text = new StringBuilder();
            private readonly Thread thread;
            private ExceptionDispatchInfo error;

            public OutputReader(StreamReader reader)
            {
                this.reader = reader;
                thread = new Thread(Read);
                thread.IsBackground = true;
                thread.Start();
            }

            public bool Wait(int timeoutMilliseconds)
            {
                return thread.Join(timeoutMilliseconds);
            }

            public string GetText()
            {
                // 強制終了できないプロセスが出力を開いたままの場合は、まだ読み取り中のことがある
                lock (text)
                {
                    if (error != null)
                    {
                        error.Throw();
                    }

                    return text.ToString();
                }
            }

            private void Read()
            {
                try
                {
                    using (reader)
                    {
                        var buffer = new char[4096];
                        int count;
                        while ((count = reader.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            lock (text)
                            {
                                text.Append(buffer, 0, count);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    // このスレッドで例外を投げるとアプリが終了するため、呼び出し元のスレッドで投げ直す
                    lock (text)
                    {
                        error = ExceptionDispatchInfo.Capture(ex);
                    }
                }
            }
        }

        /// <summary>
        /// Win32 API の宣言です。
        /// </summary>
        private class NativeMethods
        {
            public const int TH32CS_SNAPPROCESS = 0x00000002;

            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            public static extern SafeFileHandle CreateJobObject(IntPtr lpJobAttributes, string lpName);

            [DllImport("kernel32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool AssignProcessToJobObject(SafeFileHandle hJob, IntPtr hProcess);

            [DllImport("kernel32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool TerminateJobObject(SafeFileHandle hJob, int uExitCode);

            [DllImport("kernel32.dll", SetLastError = true)]
            public static extern SafeFileHandle CreateToolhelp32Snapshot(int dwFlags, int th32ProcessID);

            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool Process32First(SafeFileHandle hSnapshot, ref PROCESSENTRY32 lppe);

            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool Process32Next(SafeFileHandle hSnapshot, ref PROCESSENTRY32 lppe);

#pragma warning disable 0649

            /// <summary>
            /// Win32 の PROCESSENTRY32W 構造体です。
            /// </summary>
            [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
            public struct PROCESSENTRY32
            {
                public int dwSize;
                public int cntUsage;
                public int th32ProcessID;
                public IntPtr th32DefaultHeapID;
                public int th32ModuleID;
                public int cntThreads;
                public int th32ParentProcessID;
                public int pcPriClassBase;
                public int dwFlags;

                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
                public string szExeFile;
            }

#pragma warning restore 0649
        }
    }

    /// <summary>
    /// <see cref="ProcessUtility"/> の Run メソッドでコマンドを実行した結果を表します。
    /// </summary>
    public class ProcessRunResult
    {
        /// <summary>
        /// 終了コード（タイムアウトした場合は null）を取得または設定します。
        /// </summary>
        public virtual int? ExitCode { get; set; }

        /// <summary>
        /// 標準出力の文字列を取得または設定します。
        /// </summary>
        public virtual string StandardOutput { get; set; }

        /// <summary>
        /// 標準エラーの文字列を取得または設定します。
        /// </summary>
        public virtual string StandardError { get; set; }

        /// <summary>
        /// タイムアウトして強制終了したかどうかを取得または設定します。
        /// </summary>
        public virtual bool TimedOut { get; set; }
    }
}
