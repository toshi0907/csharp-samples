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
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected Program()
        {
        }

        /// <summary>
        /// メイン ウィンドウを表示します。
        /// </summary>
        [STAThread]
        public static void Main()
        {
            Run(() => new MainForm());
        }

        /// <summary>
        /// 指定したウィンドウ（MainForm の派生クラスなど）を表示し、閉じられるまで待ちます。
        /// </summary>
        /// <param name="createForm">ウィンドウを作成する処理。</param>
        public static void Run(Func<MainForm> createForm)
        {
            // 描画の設定はウィンドウを作成する前に行う必要があるので、作成する処理を受け取る
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(createForm());
        }
    }

    /// <summary>
    /// クリップボードの内容を監視し、開くボタンと内容を表示するウィンドウです。
    /// </summary>
    [DesignerCategory("Code")]
    public class MainForm : Form
    {
        private const string CopyDirectoryKey = "CopyDirectory";
        private const int MaxPathLengthInMessage = 300;
        private const int MonitorInterval = 1000;
        private const int ButtonWidth = 120;
        private const int ButtonAreaHeight = 72;
        private const int ContentHeight = 24;

        // 使用中のクリップボードを待って画面が固まらないよう、監視では再試行を少なくする（次の監視で読み直す）
        private const int ReadRetryCount = 2;
        private const int ReadRetryInterval = 50;

        private readonly TableLayoutPanel panel;
        private readonly Button webButton;
        private readonly Button folderButton;
        private readonly Button fileButton;
        private readonly Label contentLabel;
        private readonly Timer timer;

        private ClipTarget target;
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
            panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 0,
                RowCount = 1,
                Padding = new Padding(6)
            };
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            webButton = AddColumn("WEB", OnWebClick);
            folderButton = AddColumn("FOLDER", OnFolderClick);
            fileButton = AddColumn("FILE", OnFileClick);

            // 長い内容は末尾を省略する（マウス ポインターを合わせると全体が表示される）
            contentLabel = new Label
            {
                Dock = DockStyle.Bottom,
                Height = ContentHeight,
                Padding = new Padding(6, 0, 6, 6),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                UseMnemonic = false
            };

            Text = "ClipOpen";
            ClientSize = new Size(ButtonWidth * panel.ColumnCount, ButtonAreaHeight + ContentHeight);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            Controls.Add(panel);
            Controls.Add(contentLabel);

            timer = new Timer { Interval = MonitorInterval };
            timer.Tick += OnMonitor;
        }

        /// <summary>
        /// WEB ボタンを取得します。
        /// </summary>
        protected Button WebButton
        {
            get { return webButton; }
        }

        /// <summary>
        /// FOLDER ボタンを取得します。
        /// </summary>
        protected Button FolderButton
        {
            get { return folderButton; }
        }

        /// <summary>
        /// FILE ボタンを取得します。
        /// </summary>
        protected Button FileButton
        {
            get { return fileButton; }
        }

        /// <summary>
        /// 表示中のボタンで開くものを取得します（CreateTarget で作成したもの）。
        /// </summary>
        protected ClipTarget Target
        {
            get
            {
                // コンストラクターから virtual メンバーを呼ばないよう、最初に使うときに作成する
                if (target == null)
                {
                    target = CreateTarget();
                }

                return target;
            }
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

        /// <summary>
        /// ボタンを非表示の状態で右端に追加し、その分だけウィンドウの幅を広げます。
        /// </summary>
        /// <param name="text">ボタンの名前と表示する文字列。</param>
        /// <param name="onClick">ボタンを押したときの処理。</param>
        /// <returns>追加したボタン。</returns>
        protected Button AddButton(string text, EventHandler onClick)
        {
            Button button = AddColumn(text, onClick);
            ClientSize = new Size(ClientSize.Width + ButtonWidth, ClientSize.Height);
            return button;
        }

        private Button AddColumn(string text, EventHandler onClick)
        {
            var button = new Button { Name = text, Text = text, Dock = DockStyle.Fill, Visible = false };
            button.Click += onClick;
            panel.ColumnCount++;
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent));
            foreach (ColumnStyle style in panel.ColumnStyles)
            {
                style.Width = 100f / panel.ColumnCount;
            }

            panel.Controls.Add(button, panel.ColumnCount - 1, 0);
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

            newContent = ConvertContent(newContent, newIsFileDrop) ?? string.Empty;
            if (newContent != content || newIsFileDrop != isFileDrop)
            {
                content = newContent;
                isFileDrop = newIsFileDrop;
                contentNumber++;
                isChecking = false;

                // 確認が終わるまでの間に、前の内容のボタンを押せないようにする
                UpdateTarget(CreateTarget());
            }

            if (isChecking)
            {
                return;
            }

            // 接続できないネットワーク パスの確認は時間がかかるので、別のスレッドで行う
            isChecking = true;
            int number = contentNumber;
            ClipTarget found = CreateTarget();
            await Task.Run(() => found.Load(newContent, newIsFileDrop));
            if (number != contentNumber || IsDisposed)
            {
                return;
            }

            isChecking = false;
            UpdateTarget(found);
        }

        private void UpdateTarget(ClipTarget value)
        {
            target = value;
            ShowTarget(value);
            contentLabel.Text = HasVisibleButton() ? GetContentText(value, content) : string.Empty;
        }

        private bool HasVisibleButton()
        {
            // 派生クラスで追加したボタンも対象にする
            foreach (Control button in panel.Controls)
            {
                if (button.Visible)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// クリップボードの内容を判定する、空の ClipTarget（または派生クラス）を作成します。
        /// </summary>
        /// <returns>作成したオブジェクト。</returns>
        protected virtual ClipTarget CreateTarget()
        {
            return new ClipTarget();
        }

        /// <summary>
        /// 判定に使う内容をクリップボードから読み取ります。
        /// </summary>
        /// <param name="value">ファイルのドロップ リストの先頭のパス、またはテキストの最初の行。</param>
        /// <param name="fromFileDrop">ドロップ リストのパスの場合は true。</param>
        /// <returns>読み取れた場合は true、使用中などで読み取れなかった場合は false。</returns>
        protected virtual bool TryReadClipboard(out string value, out bool fromFileDrop)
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

        /// <summary>
        /// クリップボードから読み取った内容を、判定の前に変換します（既定では何も変換しません）。
        /// </summary>
        /// <param name="value">TryReadClipboard で読み取った内容。</param>
        /// <param name="fromFileDrop">ドロップ リストのパスの場合は true。</param>
        /// <returns>判定と表示に使う内容。</returns>
        protected virtual string ConvertContent(string value, bool fromFileDrop)
        {
            return value;
        }

        /// <summary>
        /// いずれかのボタンを表示しているときに、ウィンドウの下部に表示する文字列を取得します。
        /// </summary>
        /// <param name="value">開けるもの（CreateTarget で作成したもの）。</param>
        /// <param name="convertedContent">ConvertContent で変換した後の内容。</param>
        /// <returns>ファイル名またはフォルダ名（どちらでもない場合は変換した後の内容）。</returns>
        protected virtual string GetContentText(ClipTarget value, string convertedContent)
        {
            if (value.FilePath != null)
            {
                return Path.GetFileName(value.FilePath);
            }

            // Path.GetFileName は、末尾に区切り文字があるパスやドライブのルートで空文字列になるので使わない
            return value.FolderPath != null ? new DirectoryInfo(value.FolderPath).Name : convertedContent;
        }

        /// <summary>
        /// 空でない最初の行を、前後の空白と二重引用符を取り除いて取得します。
        /// </summary>
        /// <param name="text">対象の文字列。</param>
        /// <returns>最初の行（無い場合は空文字列）。</returns>
        protected static string GetFirstLine(string text)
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

        /// <summary>
        /// 開けるものに合わせて、ボタンの表示を切り替えます。
        /// </summary>
        /// <param name="value">開けるもの（CreateTarget で作成したもの）。</param>
        protected virtual void ShowTarget(ClipTarget value)
        {
            webButton.Visible = value.Url != null;
            folderButton.Visible = value.FolderPath != null;
            fileButton.Visible = value.FilePath != null;
        }

        private void OnWebClick(object sender, EventArgs e)
        {
            Uri url = Target.Url;
            Open(() => OpenUrl(url));
        }

        private void OnFolderClick(object sender, EventArgs e)
        {
            string path = Target.FolderPath;
            Open(() => OpenFolder(path));
        }

        private void OnFileClick(object sender, EventArgs e)
        {
            string path = Target.FilePath;
            Open(() => OpenFile(path));
        }

        /// <summary>
        /// 開く処理を実行し、開けなかった場合は理由を表示します。
        /// </summary>
        /// <param name="open">開く処理（開いた場合は null、開けなかった場合は理由を返す）。</param>
        protected void Open(Func<string> open)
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
                ShowError(error);
            }
        }

        /// <summary>
        /// 開けなかった理由を表示します。
        /// </summary>
        /// <param name="message">開けなかった理由。</param>
        protected virtual void ShowError(string message)
        {
            MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        /// <summary>
        /// ファイルまたはフォルダが見つからない場合のメッセージを作成します。
        /// </summary>
        /// <param name="path">見つからないパス。</param>
        /// <returns>メッセージ。</returns>
        protected static string CreateNotFoundMessage(string path)
        {
            return "ファイルまたはフォルダが見つかりません。\n" + StringUtility.Truncate(path, MaxPathLengthInMessage);
        }

        /// <summary>
        /// WEB ボタンの処理として、URL を既定のブラウザーで開きます。
        /// </summary>
        /// <param name="url">開く URL。</param>
        /// <returns>開いた場合は null、開けなかった場合は理由。</returns>
        protected virtual string OpenUrl(Uri url)
        {
            FileOpener.OpenUrl(url);
            return null;
        }

        /// <summary>
        /// FOLDER ボタンの処理として、フォルダをエクスプローラーで開きます。
        /// </summary>
        /// <param name="path">開くフォルダのパス。</param>
        /// <returns>開いた場合は null、開けなかった場合は理由。</returns>
        protected virtual string OpenFolder(string path)
        {
            if (!Directory.Exists(path))
            {
                return CreateNotFoundMessage(path);
            }

            ProcessUtility.OpenDirByExplorer(path);
            return null;
        }

        /// <summary>
        /// ファイルのコピー先のフォルダを、設定ファイルから取得します。
        /// </summary>
        /// <returns>コピー先のフォルダのパス（設定が無い場合は空文字列）。</returns>
        protected virtual string GetCopyDirectory()
        {
            string setting = ConfigurationManager.AppSettings[CopyDirectoryKey];
            return Environment.ExpandEnvironmentVariables(setting ?? string.Empty).Trim();
        }

        /// <summary>
        /// FILE ボタンの処理として、ファイルをコピーし、コピー先のファイルを既定のアプリで開きます。
        /// </summary>
        /// <param name="path">開くファイルのパス。</param>
        /// <returns>開いた場合は null、開けなかった場合は理由。</returns>
        protected virtual string OpenFile(string path)
        {
            string copyDirectory = GetCopyDirectory();
            if (!ClipTarget.IsAbsolutePath(copyDirectory))
            {
                // 継承したアプリでは、そのアプリの設定ファイルを使う
                string configName = Path.GetFileName(AppDomain.CurrentDomain.SetupInformation.ConfigurationFile);
                return configName + " の " + CopyDirectoryKey + " に、コピー先のフォルダを絶対パスで指定してください。";
            }

            string copiedPath = Path.GetFullPath(Path.Combine(copyDirectory, Path.GetFileName(path)));
            if (string.Equals(Path.GetFullPath(path), copiedPath, StringComparison.OrdinalIgnoreCase))
            {
                return "コピー先のフォルダにあるファイルは、コピーして開けません。\n" + StringUtility.Truncate(path, MaxPathLengthInMessage);
            }

            Directory.CreateDirectory(copyDirectory);
            return FileOpener.TryOpenCopy(path, copyDirectory) ? null : CreateNotFoundMessage(path);
        }

        /// <summary>
        /// 開く処理の例外が、メッセージを表示して続けるものかどうかを判定します。
        /// </summary>
        /// <param name="ex">発生した例外。</param>
        /// <returns>メッセージを表示して続ける場合は true、そのまま投げる場合は false。</returns>
        protected virtual bool IsExpected(Exception ex)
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
        public Uri Url { get; protected set; }

        /// <summary>
        /// エクスプローラーで開くフォルダのパスを取得します（無い場合は null）。
        /// </summary>
        public string FolderPath { get; protected set; }

        /// <summary>
        /// コピーして開くファイルのパスを取得します（無い場合は null）。
        /// </summary>
        public string FilePath { get; protected set; }

        /// <summary>
        /// クリップボードの内容から開けるものを調べ、プロパティに設定します（画面とは別のスレッドで呼ばれます）。
        /// </summary>
        /// <param name="content">ファイルのドロップ リストの先頭のパス、またはテキストの最初の行。</param>
        /// <param name="isFileDrop">ドロップ リストのパスの場合は true。</param>
        public virtual void Load(string content, bool isFileDrop)
        {
            if (!isFileDrop)
            {
                // IsUrl は二重引用符を取り除いて判定するので、そのままでも URL として解析できることを確認する
                Uri uri;
                if (PathTypeUtility.IsUrl(content, Uri.UriSchemeHttp, Uri.UriSchemeHttps) && Uri.TryCreate(content, UriKind.Absolute, out uri))
                {
                    Url = uri;
                    return;
                }

                if (content.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || !IsAbsolutePath(content))
                {
                    return;
                }
            }

            if (Directory.Exists(content))
            {
                FolderPath = content;
            }
            else if (File.Exists(content))
            {
                FilePath = content;
                FolderPath = Path.GetDirectoryName(Path.GetFullPath(content));
            }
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
        /// <returns>開いた場合は true、ファイルが存在しない場合は false。</returns>
        public static bool TryOpenCopy(string path, string copyDirectory)
        {
            string copiedPath = CopyToDirectory(path, copyDirectory);
            if (copiedPath == null)
            {
                return false;
            }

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
