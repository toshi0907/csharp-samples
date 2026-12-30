using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CommonUtil;
using Microsoft.Win32.SafeHandles;
using Timer = System.Windows.Forms.Timer;

[assembly: AssemblyTitle("PathFinder")]
[assembly: AssemblyProduct("PathFinder")]
[assembly: ComVisible(false)]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace PathFinder
{
    /// <summary>
    /// アプリケーションの入口です。
    /// </summary>
    public class Program
    {
        /// <summary>
        /// メイン ウィンドウを表示します。
        /// </summary>
        [STAThread]
        public static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    /// <summary>
    /// 検索条件の入力と検索結果の一覧を表示するウィンドウです。
    /// </summary>
    [DesignerCategory("Code")]
    public class MainForm : Form
    {
        private const int RefreshInterval = 200;
        private const int MaxPathLengthInMessage = 300;

        private readonly TextBox folderBox;
        private readonly TextBox searchBox;
        private readonly Button browseButton;
        private readonly Button searchButton;
        private readonly Button cancelButton;
        private readonly ListView resultList;
        private readonly Label statusLabel;
        private readonly Timer timer;
        private readonly Stopwatch watch = new Stopwatch();

        // 一覧は仮想モードで表示し、見えている行だけをここから作る
        private List<PathEntry> results = new List<PathEntry>();
        private PathSearch search;
        private PathEntry lastOpened;
        private int lastOpenedTime;

        /// <summary>
        /// ウィンドウを作成します。
        /// </summary>
        public MainForm()
        {
            folderBox = new TextBox
            {
                Name = "FolderBox",
                Dock = DockStyle.Fill,
                Height = 72,
                Multiline = true,
                WordWrap = false,
                ScrollBars = ScrollBars.Both,
                AllowDrop = true
            };
            folderBox.DragEnter += OnFolderDragEnter;
            folderBox.DragDrop += OnFolderDragDrop;
            searchBox = new TextBox { Name = "SearchBox", Dock = DockStyle.Fill };
            searchBox.KeyDown += OnSearchBoxKeyDown;
            browseButton = new Button { Name = "BrowseButton", Text = "参照...", AutoSize = true };
            browseButton.Click += OnBrowseClick;
            searchButton = new Button { Name = "SearchButton", Text = "検索", AutoSize = true };
            searchButton.Click += (sender, e) => StartSearch();
            cancelButton = new Button { Name = "CancelSearchButton", Text = "中止", AutoSize = true, Enabled = false };
            cancelButton.Click += (sender, e) => CancelSearch();

            var inputPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 4,
                RowCount = 2,
                Padding = new Padding(4)
            };
            inputPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            inputPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            inputPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            inputPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            inputPanel.Controls.Add(new Label { Text = "フォルダ\n（1 行に 1 つ）", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            inputPanel.Controls.Add(folderBox, 1, 0);
            inputPanel.Controls.Add(browseButton, 2, 0);
            inputPanel.Controls.Add(new Label { Text = "検索文字列", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
            inputPanel.Controls.Add(searchBox, 1, 1);
            inputPanel.Controls.Add(searchButton, 2, 1);
            inputPanel.Controls.Add(cancelButton, 3, 1);

            resultList = new BufferedListView
            {
                Name = "ResultList",
                Dock = DockStyle.Fill,
                View = View.Details,
                VirtualMode = true,
                FullRowSelect = true,
                MultiSelect = false,
                Activation = ItemActivation.OneClick
            };
            resultList.Columns.Add("種類", 70);
            resultList.Columns.Add("名前", 280);
            resultList.Columns.Add("場所", 480);
            resultList.RetrieveVirtualItem += OnRetrieveVirtualItem;
            resultList.ItemActivate += OnItemActivate;

            statusLabel = new Label
            {
                Name = "StatusLabel",
                Dock = DockStyle.Bottom,
                Height = 24,
                Padding = new Padding(4, 0, 4, 0),
                TextAlign = ContentAlignment.MiddleLeft,
                Text = "フォルダと検索文字列を指定して「検索」を押してください。"
            };

            timer = new Timer { Interval = RefreshInterval };
            timer.Tick += (sender, e) => ShowProgress();

            Text = "PathFinder";
            ClientSize = new Size(880, 520);
            MinimumSize = new Size(480, 240);
            StartPosition = FormStartPosition.CenterScreen;

            // Dock は後に追加したものから配置されるので、Fill のコントロールを先に追加する
            Controls.Add(resultList);
            Controls.Add(statusLabel);
            Controls.Add(inputPanel);
        }

        /// <summary>
        /// ウィンドウを閉じたら検索を中止します。
        /// </summary>
        /// <param name="e">イベントのデータ。</param>
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            CancelSearch();
            base.OnFormClosed(e);
        }

        /// <summary>
        /// 途中経過の表示に使うタイマーを破棄します。
        /// </summary>
        /// <param name="disposing">マネージ リソースを破棄する場合は true。</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
            }

            base.Dispose(disposing);
        }

        private void OnSearchBoxKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                StartSearch();
            }
        }

        private void OnFolderDragEnter(object sender, DragEventArgs e)
        {
            e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        }

        private void OnFolderDragDrop(object sender, DragEventArgs e)
        {
            var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths != null)
            {
                AddFolders(paths);
            }
        }

        private void AddFolders(params string[] paths)
        {
            var lines = new List<string>(folderBox.Lines);
            lines.RemoveAll(string.IsNullOrWhiteSpace);
            foreach (string path in paths)
            {
                if (!lines.Contains(path, StringComparer.OrdinalIgnoreCase))
                {
                    lines.Add(path);
                }
            }

            folderBox.Lines = lines.ToArray();
        }

        private void OnBrowseClick(object sender, EventArgs e)
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "追加するフォルダを選んでください。";
                dialog.ShowNewFolderButton = false;
                dialog.SelectedPath = folderBox.Lines.LastOrDefault(line => !string.IsNullOrWhiteSpace(line)) ?? string.Empty;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    AddFolders(dialog.SelectedPath);
                }
            }
        }

        private async void StartSearch()
        {
            if (search != null)
            {
                return;
            }

            PathSearch current;
            try
            {
                current = new PathSearch(folderBox.Lines, searchBox.Text);
            }
            catch (ArgumentException ex)
            {
                ShowWarning(ex.Message);
                return;
            }

            search = current;
            ShowResults(new List<PathEntry>());
            SetSearching(true);
            watch.Restart();
            ShowProgress();

            List<PathEntry> found = await Task.Run(() => current.Run());
            watch.Stop();
            search = null;
            if (IsDisposed)
            {
                return;
            }

            SetSearching(false);
            ShowResults(found);
            statusLabel.Text = (current.IsCancelled ? "中止しました。 " : "完了しました。 ") + FormatCounts(current);

            IList<string> errors = current.GetRootErrors();
            if (errors.Count > 0)
            {
                ShowWarning("検索できないフォルダがあります。\n" + string.Join("\n", errors.Select(error => StringUtility.Truncate(error, MaxPathLengthInMessage))));
            }
        }

        private void CancelSearch()
        {
            if (search != null)
            {
                search.Cancel();
            }
        }

        private void SetSearching(bool searching)
        {
            timer.Enabled = searching;
            searchButton.Enabled = !searching;
            cancelButton.Enabled = searching;
        }

        private void ShowProgress()
        {
            if (search != null)
            {
                search.CopyNewResults(results);
                resultList.VirtualListSize = results.Count;
                statusLabel.Text = "検索中... " + FormatCounts(search);
            }
        }

        private void ShowResults(List<PathEntry> entries)
        {
            // 並べ替えで行の内容が変わるので、前の選択を残さない
            resultList.SelectedIndices.Clear();
            results = entries;
            resultList.VirtualListSize = entries.Count;
            resultList.Invalidate();
        }

        private string FormatCounts(PathSearch target)
        {
            string text = string.Format(
                CultureInfo.CurrentCulture,
                "見つかった数: {0:N0} / 調べた数: {1:N0}（{2:F1} 秒）",
                results.Count,
                target.ScannedCount,
                watch.Elapsed.TotalSeconds);
            return target.FailedCount == 0
                ? text
                : text + string.Format(CultureInfo.CurrentCulture, " 読み取れなかったフォルダ: {0:N0}", target.FailedCount);
        }

        private void OnRetrieveVirtualItem(object sender, RetrieveVirtualItemEventArgs e)
        {
            PathEntry entry = results[e.ItemIndex];
            e.Item = new ListViewItem(new[] { entry.IsDirectory ? "フォルダ" : "ファイル", entry.Name, entry.DirectoryPath });
        }

        private async void OnItemActivate(object sender, EventArgs e)
        {
            if (resultList.SelectedIndices.Count == 0)
            {
                return;
            }

            // ダブルクリックしても 1 回だけ開く
            PathEntry entry = results[resultList.SelectedIndices[0]];
            int now = Environment.TickCount;
            if (entry == lastOpened && unchecked(now - lastOpenedTime) <= SystemInformation.DoubleClickTime)
            {
                return;
            }

            lastOpened = entry;
            lastOpenedTime = now;

            // 接続できないネットワーク パスの確認は時間がかかるので、別のスレッドで行う
            string error = null;
            try
            {
                if (!await Task.Run(() => FolderOpener.TryOpen(entry)))
                {
                    error = "見つからないか、パスが長すぎるため開けません。";
                }
            }
            catch (Win32Exception ex)
            {
                error = ex.Message;
            }

            if (error != null && !IsDisposed)
            {
                ShowWarning(error + "\n" + StringUtility.Truncate(entry.FullPath, MaxPathLengthInMessage));
            }
        }

        private void ShowWarning(string message)
        {
            MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    /// <summary>
    /// 件数が増えるたびにちらつかないようにした一覧です。
    /// </summary>
    [DesignerCategory("Code")]
    public class BufferedListView : ListView
    {
        /// <summary>
        /// 一覧を作成します。
        /// </summary>
        public BufferedListView()
        {
            DoubleBuffered = true;
        }
    }

    /// <summary>
    /// 見つかったフォルダまたはファイルを表します。
    /// </summary>
    public class PathEntry
    {
        /// <summary>
        /// 見つかったフォルダまたはファイルの情報を作成します。
        /// </summary>
        /// <param name="directoryPath">保存されているフォルダのパス。</param>
        /// <param name="name">名前。</param>
        /// <param name="isDirectory">フォルダの場合は true。</param>
        public PathEntry(string directoryPath, string name, bool isDirectory)
        {
            DirectoryPath = directoryPath;
            Name = name;
            IsDirectory = isDirectory;
        }

        /// <summary>
        /// 保存されているフォルダのパスを取得します。
        /// </summary>
        public string DirectoryPath { get; private set; }

        /// <summary>
        /// 名前を取得します。
        /// </summary>
        public string Name { get; private set; }

        /// <summary>
        /// フォルダかどうかを取得します。
        /// </summary>
        public bool IsDirectory { get; private set; }

        /// <summary>
        /// 絶対パスを取得します。
        /// </summary>
        public string FullPath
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
            int result = string.Compare(x.DirectoryPath, y.DirectoryPath, StringComparison.OrdinalIgnoreCase);
            return result != 0 ? result : string.Compare(x.Name, y.Name, StringComparison.OrdinalIgnoreCase);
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
        public bool IsMatch(string name)
        {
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

        private static bool IsWildcardMatch(string name, string upperPattern)
        {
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
    }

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

        /// <summary>
        /// 検索条件を指定して作成します。
        /// </summary>
        /// <param name="folderPaths">検索するフォルダの絶対パス（空の要素は無視する）。</param>
        /// <param name="searchText">検索文字列。</param>
        public PathSearch(string[] folderPaths, string searchText)
        {
            foreach (string folderPath in folderPaths)
            {
                // エクスプローラーの「パスのコピー」で付く二重引用符を取り除く
                string path = folderPath.Trim().Trim('"');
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
        public bool IsCancelled
        {
            get { return isCancelled; }
        }

        /// <summary>
        /// 調べたフォルダとファイルの数を取得します。
        /// </summary>
        public long ScannedCount
        {
            get { return Interlocked.Read(ref scannedCount); }
        }

        /// <summary>
        /// 読み取れなかったフォルダの数（指定したフォルダ自体は含まない）を取得します。
        /// </summary>
        public int FailedCount
        {
            get { return Thread.VolatileRead(ref failedCount); }
        }

        /// <summary>
        /// 検索し、終わるか中止するまで待ちます（1 つのインスタンスで 1 回だけ呼び出せます）。
        /// </summary>
        /// <returns>場所、名前の順に並べた結果。</returns>
        public List<PathEntry> Run()
        {
            lock (queueLock)
            {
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
        public void Cancel()
        {
            isCancelled = true;
            Stop(null);
        }

        /// <summary>
        /// 見つけた順の結果のうち、まだコピーしていないものを追加します。
        /// </summary>
        /// <param name="destination">これまでにこのメソッドでコピーした結果の一覧。</param>
        public void CopyNewResults(List<PathEntry> destination)
        {
            lock (resultLock)
            {
                destination.AddRange(results.GetRange(destination.Count, results.Count - destination.Count));
            }
        }

        /// <summary>
        /// 指定したフォルダのうち、読み取れなかったもののパスと理由を取得します。
        /// </summary>
        /// <returns>「パス: 理由」の一覧。</returns>
        public IList<string> GetRootErrors()
        {
            lock (resultLock)
            {
                return rootErrors.ToArray();
            }
        }

        private static string NormalizeRoot(string folderPath)
        {
            string path = folderPath.Replace('/', '\\');
            if (path.Length == 2 && path[1] == ':')
            {
                path += "\\";
            }

            // カレント ディレクトリによって指すものが変わるパスは受け付けない
            bool isDrivePath = path.Length >= 3 && path[1] == ':' && path[2] == '\\';
            if (!isDrivePath && !path.StartsWith("\\\\", StringComparison.Ordinal))
            {
                throw new ArgumentException("フォルダは絶対パスで指定してください。\n" + folderPath);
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
                throw new ArgumentException("フォルダのパスが正しくありません。\n" + path);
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
                        if (matcher.IsMatch(name))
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

        private static class NativeMethods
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
    /// 検索結果のフォルダをエクスプローラーで開くメソッドを提供します。
    /// </summary>
    public class FolderOpener : ProcessUtility
    {
        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected FolderOpener()
        {
        }

        /// <summary>
        /// フォルダならそのフォルダを、ファイルなら保存されているフォルダをファイルを選択した状態で開きます。
        /// </summary>
        /// <param name="entry">開くフォルダまたはファイル。</param>
        /// <returns>開いた場合は true、見つからない場合は false。</returns>
        public static bool TryOpen(PathEntry entry)
        {
            string path = entry.FullPath;
            if (entry.IsDirectory)
            {
                if (!Directory.Exists(path))
                {
                    return false;
                }

                OpenDirByExplorer(path);
                return true;
            }

            if (!File.Exists(path))
            {
                return false;
            }

            // カレント ディレクトリなどにある同名のファイルを起動しないよう、Windows フォルダのものを指定する
            string explorerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "EXPLORER.EXE");
            StartProcess(new ProcessStartInfo(explorerPath, "/select,\"" + path + "\""));
            return true;
        }
    }
}
