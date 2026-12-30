using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Configuration;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading.Tasks;
using System.Windows.Forms;
using CommonUtil;

[assembly: AssemblyTitle("ClipOpen")]
[assembly: AssemblyProduct("ClipOpen")]
[assembly: ComVisible(false)]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace ClipOpen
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
    /// クリップボードの内容を監視し、開くボタンを表示するウィンドウです。
    /// </summary>
    [DesignerCategory("Code")]
    public class MainForm : Form
    {
        private const string CopyDirectoryKey = "CopyDirectory";
        private const int MaxPathLengthInMessage = 300;
        private const int MonitorInterval = 1000;

        // 使用中のクリップボードを待って画面が固まらないよう、監視では再試行を少なくする（次の監視で読み直す）
        private const int ReadRetryCount = 2;
        private const int ReadRetryInterval = 50;

        private readonly Button webButton;
        private readonly Button folderButton;
        private readonly Button fileButton;
        private readonly Timer timer;
        private readonly CopiedFiles copiedFiles = new CopiedFiles();

        private ClipTarget target = new ClipTarget();
        private string content = string.Empty;
        private bool isFileDrop;
        private int contentNumber;
        private bool isChecking;

        /// <summary>
        /// ウィンドウを作成します。
        /// </summary>
        public MainForm()
        {
            // 非表示のボタンがあっても他のボタンの位置が変わらないよう、列を固定する
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                Padding = new Padding(6)
            };
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            webButton = AddButton(panel, "WEB", OnWebClick);
            folderButton = AddButton(panel, "FOLDER", OnFolderClick);
            fileButton = AddButton(panel, "FILE", OnFileClick);

            Text = "ClipOpen";
            ClientSize = new Size(360, 72);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            Controls.Add(panel);

            timer = new Timer { Interval = MonitorInterval };
            timer.Tick += OnMonitor;
        }

        /// <summary>
        /// ウィンドウを表示したら、クリップボードの監視を始めます。
        /// </summary>
        /// <param name="e">イベントのデータ。</param>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            timer.Start();
            OnMonitor(this, EventArgs.Empty);
        }

        /// <summary>
        /// ウィンドウを閉じたら、開くために作ったコピーを削除します。
        /// </summary>
        /// <param name="e">イベントのデータ。</param>
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop();
            IList<string> remaining = copiedFiles.Delete();

            // Windows の終了を妨げないよう、利用者が閉じたときだけ知らせる
            if (remaining.Count > 0 && e.CloseReason == CloseReason.UserClosing)
            {
                string message = "開いているか、変更されたため、削除していないコピーが " + remaining.Count + " 個あります。不要になったら削除してください。\n"
                    + StringUtility.Truncate(Path.GetDirectoryName(remaining[0]), MaxPathLengthInMessage);
                MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            base.OnFormClosed(e);
        }

        /// <summary>
        /// 監視に使うタイマーを破棄します。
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

        private static Button AddButton(TableLayoutPanel panel, string text, EventHandler onClick)
        {
            var button = new Button { Name = text, Text = text, Dock = DockStyle.Fill, Visible = false };
            button.Click += onClick;
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / panel.ColumnCount));
            panel.Controls.Add(button, panel.ColumnStyles.Count - 1, 0);
            return button;
        }

        private async void OnMonitor(object sender, EventArgs e)
        {
            string newContent;
            bool newIsFileDrop;
            if (!TryReadClipboard(out newContent, out newIsFileDrop))
            {
                return;
            }

            if (newContent != content || newIsFileDrop != isFileDrop)
            {
                content = newContent;
                isFileDrop = newIsFileDrop;
                contentNumber++;
                isChecking = false;

                // 確認が終わるまでの間に、前の内容のボタンを押せないようにする
                ShowTarget(new ClipTarget());
            }

            if (isChecking)
            {
                return;
            }

            // 接続できないネットワーク パスの確認は時間がかかるので、別のスレッドで行う
            isChecking = true;
            int number = contentNumber;
            ClipTarget found = await Task.Run(() => ClipTarget.Find(newContent, newIsFileDrop));
            if (number != contentNumber || IsDisposed)
            {
                return;
            }

            isChecking = false;
            ShowTarget(found);
        }

        private static bool TryReadClipboard(out string value, out bool fromFileDrop)
        {
            value = string.Empty;
            fromFileDrop = false;

            IList<string> paths;
            if (!ClipboardUtility.TryGetFileDropList(out paths, ReadRetryCount, ReadRetryInterval))
            {
                return false;
            }

            // 複数ある場合は先頭の 1 つだけを対象にする
            if (paths.Count > 0)
            {
                value = paths[0];
                fromFileDrop = true;
                return true;
            }

            string text;
            if (!ClipboardUtility.TryGetText(out text, ReadRetryCount, ReadRetryInterval))
            {
                return false;
            }

            value = GetFirstLine(text);
            return true;
        }

        private static string GetFirstLine(string text)
        {
            foreach (string line in StringUtility.SplitLines(text))
            {
                string value = line.Trim();

                // エクスプローラーの「パスのコピー」で付く二重引用符を取り除く
                if (value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"')
                {
                    value = value.Substring(1, value.Length - 2).Trim();
                }

                if (value.Length > 0)
                {
                    return value;
                }
            }

            return string.Empty;
        }

        private void ShowTarget(ClipTarget value)
        {
            target = value;
            webButton.Visible = value.Url != null;
            folderButton.Visible = value.FolderPath != null;
            fileButton.Visible = value.FilePath != null;
        }

        private void OnWebClick(object sender, EventArgs e)
        {
            Uri url = target.Url;
            Open(() =>
            {
                FileOpener.OpenUrl(url);
                return null;
            });
        }

        private void OnFolderClick(object sender, EventArgs e)
        {
            string path = target.FolderPath;
            Open(() =>
            {
                if (!Directory.Exists(path))
                {
                    return CreateNotFoundMessage(path);
                }

                ProcessUtility.OpenDirByExplorer(path);
                return null;
            });
        }

        private void OnFileClick(object sender, EventArgs e)
        {
            string path = target.FilePath;
            Open(() => OpenFile(path));
        }

        /// <summary>
        /// 開く処理を実行し、開けなかった場合は理由を表示します。
        /// </summary>
        private void Open(Func<string> open)
        {
            string error;
            try
            {
                error = open();
            }
            catch (Exception ex)
            {
                if (!IsExpected(ex))
                {
                    throw;
                }

                error = ex.Message;
            }

            if (error != null)
            {
                MessageBox.Show(this, error, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static string CreateNotFoundMessage(string path)
        {
            return "ファイルまたはフォルダが見つかりません。\n" + StringUtility.Truncate(path, MaxPathLengthInMessage);
        }

        private string OpenFile(string path)
        {
            string setting = ConfigurationManager.AppSettings[CopyDirectoryKey];
            string copyDirectory = Environment.ExpandEnvironmentVariables(setting ?? string.Empty).Trim();
            if (!ClipTarget.IsAbsolutePath(copyDirectory))
            {
                return "ClipOpen.exe.config の " + CopyDirectoryKey + " に、コピー先のフォルダを絶対パスで指定してください。";
            }

            string copiedPath = Path.GetFullPath(Path.Combine(copyDirectory, Path.GetFileName(path)));
            if (string.Equals(Path.GetFullPath(path), copiedPath, StringComparison.OrdinalIgnoreCase))
            {
                return "コピー先のフォルダにあるファイルは、コピーして開けません。\n" + StringUtility.Truncate(path, MaxPathLengthInMessage);
            }

            Directory.CreateDirectory(copyDirectory);
            return FileOpener.TryOpenCopy(path, copyDirectory, copiedFiles) ? null : CreateNotFoundMessage(path);
        }

        private static bool IsExpected(Exception ex)
        {
            return ex is IOException
                || ex is UnauthorizedAccessException
                || ex is SecurityException
                || ex is ArgumentException
                || ex is NotSupportedException
                || ex is Win32Exception
                || ex is ConfigurationErrorsException;
        }
    }

    /// <summary>
    /// クリップボードの内容から開けるものを表します。
    /// </summary>
    public class ClipTarget
    {
        /// <summary>
        /// ブラウザーで開く URL を取得します（無い場合は null）。
        /// </summary>
        public Uri Url { get; private set; }

        /// <summary>
        /// エクスプローラーで開くフォルダのパスを取得します（無い場合は null）。
        /// </summary>
        public string FolderPath { get; private set; }

        /// <summary>
        /// コピーして開くファイルのパスを取得します（無い場合は null）。
        /// </summary>
        public string FilePath { get; private set; }

        /// <summary>
        /// クリップボードの内容から開けるものを調べます。
        /// </summary>
        /// <param name="content">ファイルのドロップ リストの先頭のパス、またはテキストの最初の行。</param>
        /// <param name="isFileDrop">ドロップ リストのパスの場合は true。</param>
        /// <returns>開けるもの。</returns>
        public static ClipTarget Find(string content, bool isFileDrop)
        {
            var target = new ClipTarget();
            if (!isFileDrop)
            {
                // IsUrl は二重引用符を取り除いて判定するので、そのままでも URL として解析できることを確認する
                Uri uri;
                if (PathTypeUtility.IsUrl(content, Uri.UriSchemeHttp, Uri.UriSchemeHttps) && Uri.TryCreate(content, UriKind.Absolute, out uri))
                {
                    target.Url = uri;
                    return target;
                }

                if (content.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || !IsAbsolutePath(content))
                {
                    return target;
                }
            }

            if (Directory.Exists(content))
            {
                target.FolderPath = content;
            }
            else if (File.Exists(content))
            {
                target.FilePath = content;
                target.FolderPath = Path.GetDirectoryName(Path.GetFullPath(content));
            }

            return target;
        }

        /// <summary>
        /// カレント ディレクトリやカレント ドライブによって指すものが変わらないパスかどうかを判定します。
        /// </summary>
        /// <param name="path">判定するパス。</param>
        /// <returns>絶対パスの場合は true。</returns>
        public static bool IsAbsolutePath(string path)
        {
            // Path.IsPathRooted は "C:file" や "\file" でも true になるので使わない
            return path.Length >= 3
                && ((path[1] == ':' && IsSeparator(path[2])) || (IsSeparator(path[0]) && IsSeparator(path[1])));
        }

        private static bool IsSeparator(char value)
        {
            return value == Path.DirectorySeparatorChar || value == Path.AltDirectorySeparatorChar;
        }
    }

    /// <summary>
    /// 開くために作ったコピーを記録し、まとめて削除します。
    /// </summary>
    public class CopiedFiles
    {
        private readonly Dictionary<string, Tuple<long, DateTime>> files =
            new Dictionary<string, Tuple<long, DateTime>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// 作ったコピーを記録します。
        /// </summary>
        /// <param name="path">コピーの絶対パス。</param>
        public void Add(string path)
        {
            files[path] = GetState(path);
        }

        /// <summary>
        /// 記録したコピーを、変更されたものと使用中のものを除いて削除します。
        /// </summary>
        /// <returns>削除しなかったコピーのパス。</returns>
        public IList<string> Delete()
        {
            var remaining = new List<string>();
            foreach (KeyValuePair<string, Tuple<long, DateTime>> file in files)
            {
                try
                {
                    if (!File.Exists(file.Key))
                    {
                        continue;
                    }

                    // 利用者がコピーに加えた変更を失わないよう、変更されたものは残す
                    if (GetState(file.Key).Equals(file.Value))
                    {
                        File.Delete(file.Key);
                        continue;
                    }
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }

                remaining.Add(file.Key);
            }

            return remaining;
        }

        private static Tuple<long, DateTime> GetState(string path)
        {
            var info = new FileInfo(path);
            return Tuple.Create(info.Length, info.LastWriteTimeUtc);
        }
    }

    /// <summary>
    /// 開けなかった場合が分かるように、ファイルと URL を開くメソッドを提供します。
    /// </summary>
    public class FileOpener : ProcessUtility
    {
        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected FileOpener()
        {
        }

        /// <summary>
        /// ファイルをコピーし、コピー先のファイルを既定のアプリで開きます。
        /// </summary>
        /// <param name="path">開くファイルのパス。</param>
        /// <param name="copyDirectory">コピー先のフォルダのパス。</param>
        /// <param name="copiedFiles">作ったコピーの記録先。</param>
        /// <returns>開いた場合は true、ファイルが存在しない場合は false。</returns>
        public static bool TryOpenCopy(string path, string copyDirectory, CopiedFiles copiedFiles)
        {
            string copiedPath = CopyToDirectory(path, copyDirectory);
            if (copiedPath == null)
            {
                return false;
            }

            // 開くのに失敗してもコピーが残らないよう、先に記録する
            copiedFiles.Add(copiedPath);
            StartProcess(new ProcessStartInfo(copiedPath));
            return true;
        }

        /// <summary>
        /// URL を既定のブラウザーで開きます。
        /// </summary>
        /// <param name="uri">開く URL。</param>
        public static void OpenUrl(Uri uri)
        {
            // OpenWebUrl は、エスケープされていない文字を含む URL では何もしない。
            // ブラウザーのアドレス バーと同じように開けるよう、エスケープした URL を渡す
            StartProcess(new ProcessStartInfo(uri.AbsoluteUri));
        }
    }
}
