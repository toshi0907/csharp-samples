using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using CommonUtil;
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
            catch (PathSearchFolderException ex)
            {
                // 例外のメッセージにはパスが含まれないので、入力されたパスを付けて表示する
                ShowWarning(ex.Message + "\n" + ex.FolderPath);
                return;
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
                if (!await Task.Run(() => TryOpen(entry)))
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

        /// <summary>
        /// フォルダならそのフォルダを、ファイルなら保存されているフォルダをファイルを選択した状態で開きます。
        /// </summary>
        private static bool TryOpen(PathEntry entry)
        {
            string path = entry.FullPath;
            if (!entry.IsDirectory)
            {
                return ProcessUtility.TrySelectFileByExplorer(path);
            }

            if (!Directory.Exists(path))
            {
                return false;
            }

            ProcessUtility.OpenDirByExplorer(path);
            return true;
        }

        private void ShowWarning(string message)
        {
            MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
