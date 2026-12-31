// バージョン: 1.0.0（変更点は doc/src/ClipOpenPanel/index.html の「更新履歴」を参照）

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CommonUtil
{
    /// <summary>
    /// クリップボードの内容を監視し、ファイル・フォルダ・URL を開くボタンと内容を表示するコントロールです。
    /// </summary>
    [DesignerCategory("Code")]
    public class ClipOpenPanel : UserControl
    {
        /// <summary>
        /// クリップボードを確認する間隔（ミリ秒）です。
        /// </summary>
        private const int MonitorInterval = 1000;

        /// <summary>
        /// メッセージに表示するパスの最大文字数です。
        /// </summary>
        private const int MaxPathLengthInMessage = 300;

        /// <summary>
        /// 内容を表示するラベルの高さです。
        /// </summary>
        private const int ContentHeight = 24;

        private readonly TableLayoutPanel buttonPanel;
        private readonly Button webButton;
        private readonly Button folderButton;
        private readonly Button fileButton;
        private readonly Label contentLabel;
        private readonly Timer timer;

        private string copyDirectory = string.Empty;
        private ClipOpenTarget target;
        private string content = string.Empty;
        private bool isFileDrop;
        private int contentNumber;
        private bool isChecking;

        /// <summary>
        /// コントロールを作成します。
        /// </summary>
        public ClipOpenPanel()
        {
            // 非表示のボタンがあっても他のボタンの位置が変わらないよう、列を固定する
            buttonPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 0,
                RowCount = 1,
                Padding = new Padding(6)
            };
            buttonPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            webButton = AddButton("WEB", OnWebClick);
            folderButton = AddButton("FOLDER", OnFolderClick);
            fileButton = AddButton("FILE", OnFileClick);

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

            Controls.Add(buttonPanel);
            Controls.Add(contentLabel);

            timer = new Timer { Interval = MonitorInterval };
            timer.Tick += OnMonitor;
        }

        /// <summary>
        /// FILE ボタンで開くファイルのコピー先のフォルダ（絶対パス）を取得または設定します。
        /// </summary>
        [DefaultValue("")]
        public virtual string CopyDirectory
        {
            get { return copyDirectory; }
            set { copyDirectory = value ?? string.Empty; }
        }

        /// <summary>
        /// コントロールの既定の大きさを取得します。
        /// </summary>
        protected override Size DefaultSize
        {
            get { return new Size(360, 96); }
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
        protected ClipOpenTarget Target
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
        /// コントロールが表示されたら、クリップボードの監視を始めます。
        /// </summary>
        /// <param name="e">イベントのデータ。</param>
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (DesignMode)
            {
                return;
            }

            timer.Start();

            // クリップボードの読み取りを待ってウィンドウの表示が遅れないよう、最初の確認は表示の処理が終わってから行う
            BeginInvoke(new EventHandler(OnMonitor), this, EventArgs.Empty);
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
        /// ボタンを非表示の状態で右端に追加します。
        /// </summary>
        /// <param name="text">ボタンの名前と表示する文字列。</param>
        /// <param name="onClick">ボタンを押したときの処理。</param>
        /// <returns>追加したボタン。</returns>
        protected Button AddButton(string text, EventHandler onClick)
        {
            // コンストラクター（派生クラスを含む）から呼ぶので、virtual にしない
            ThrowIfNull(text, "text");
            ThrowIfNull(onClick, "onClick");

            var button = new Button { Name = text, Text = text, Dock = DockStyle.Fill, Visible = false };
            button.Click += onClick;
            buttonPanel.ColumnCount++;
            buttonPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent));
            foreach (ColumnStyle style in buttonPanel.ColumnStyles)
            {
                style.Width = 100f / buttonPanel.ColumnCount;
            }

            buttonPanel.Controls.Add(button, buttonPanel.ColumnCount - 1, 0);
            return button;
        }

        private async void OnMonitor(object sender, EventArgs e)
        {
            // 非表示のタブなどにある間は、クリップボードを読み取らない
            if (IsDisposed || !Visible)
            {
                return;
            }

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
            ClipOpenTarget found = CreateTarget();
            await Task.Run(() => found.Load(newContent, newIsFileDrop));
            if (number != contentNumber || IsDisposed)
            {
                return;
            }

            isChecking = false;

            // 非表示の間はボタンの Visible が常に false で、ラベルだけが消えてしまうので、再び表示されてから確認し直す
            if (Visible)
            {
                UpdateTarget(found);
            }
        }

        private void UpdateTarget(ClipOpenTarget value)
        {
            target = value;
            ShowTarget(value);
            contentLabel.Text = HasVisibleButton() ? GetContentText(value, content) : string.Empty;
        }

        private bool HasVisibleButton()
        {
            // 派生クラスで追加したボタンも対象にする
            foreach (Control button in buttonPanel.Controls)
            {
                if (button.Visible)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// クリップボードの内容を判定する、空の ClipOpenTarget（または派生クラス）を作成します。
        /// </summary>
        /// <returns>作成したオブジェクト。</returns>
        protected virtual ClipOpenTarget CreateTarget()
        {
            return new ClipOpenTarget();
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
            try
            {
                IDataObject data = Clipboard.GetDataObject();
                if (data == null)
                {
                    return true;
                }

                // データがあるのに null が返るのは、読み取りに失敗した場合なので、次の監視で読み直す
                if (data.GetDataPresent(DataFormats.FileDrop, false))
                {
                    var paths = data.GetData(DataFormats.FileDrop, false) as string[];
                    if (paths == null)
                    {
                        return false;
                    }

                    // 複数ある場合は先頭の 1 つだけを対象にする
                    if (paths.Length > 0)
                    {
                        value = paths[0];
                        fromFileDrop = true;
                        return true;
                    }
                }

                if (data.GetDataPresent(DataFormats.UnicodeText, false))
                {
                    var text = data.GetData(DataFormats.UnicodeText, false) as string;
                    if (text == null)
                    {
                        return false;
                    }

                    value = GetFirstLine(text);
                }

                return true;
            }
            catch (ExternalException)
            {
                return false;
            }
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
        /// いずれかのボタンを表示しているときに、下部に表示する文字列を取得します。
        /// </summary>
        /// <param name="value">開けるもの（CreateTarget で作成したもの）。</param>
        /// <param name="convertedContent">ConvertContent で変換した後の内容。</param>
        /// <returns>ファイル名またはフォルダ名（どちらでもない場合は変換した後の内容）。</returns>
        protected virtual string GetContentText(ClipOpenTarget value, string convertedContent)
        {
            ThrowIfNull(value, "value");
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
            foreach (string line in (text ?? string.Empty).Split('\r', '\n'))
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
        protected virtual void ShowTarget(ClipOpenTarget value)
        {
            ThrowIfNull(value, "value");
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
        protected virtual void Open(Func<string> open)
        {
            ThrowIfNull(open, "open");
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
        /// 開けなかった理由を、コントロールがあるウィンドウのタイトルを付けて表示します。
        /// </summary>
        /// <param name="message">開けなかった理由。</param>
        protected virtual void ShowError(string message)
        {
            Control owner = TopLevelControl ?? this;
            MessageBox.Show(owner, message, owner.Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        /// <summary>
        /// ファイルまたはフォルダが見つからない場合のメッセージを作成します。
        /// </summary>
        /// <param name="path">見つからないパス。</param>
        /// <returns>メッセージ。</returns>
        protected static string CreateNotFoundMessage(string path)
        {
            return "ファイルまたはフォルダが見つかりません。\n" + TruncatePath(path);
        }

        /// <summary>
        /// WEB ボタンの処理として、URL を既定のブラウザーで開きます。
        /// </summary>
        /// <param name="url">開く URL。</param>
        /// <returns>開いた場合は null、開けなかった場合は理由。</returns>
        protected virtual string OpenUrl(Uri url)
        {
            ThrowIfNull(url, "url");

            // ブラウザーのアドレス バーと同じように開けるよう、エスケープした URL を渡す
            StartProcess(new ProcessStartInfo(url.AbsoluteUri));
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

            // カレント ディレクトリなどにある同名のファイルを起動しないよう、Windows フォルダのものを指定する
            string explorerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "EXPLORER.EXE");

            // コンマや空白を含むパスも 1 つの引数として渡すため、二重引用符で囲む
            StartProcess(new ProcessStartInfo(explorerPath, "\"" + Path.GetFullPath(path) + "\""));
            return null;
        }

        /// <summary>
        /// FILE ボタンの処理として、ファイルを CopyDirectory へコピーし、コピー先のファイルを既定のアプリで開きます。
        /// </summary>
        /// <param name="path">開くファイルのパス。</param>
        /// <returns>開いた場合は null、開けなかった場合は理由。</returns>
        protected virtual string OpenFile(string path)
        {
            string directory = CopyDirectory;
            if (!ClipOpenTarget.IsAbsolutePath(directory))
            {
                return "コピー先のフォルダ（CopyDirectory）を絶対パスで指定してください。";
            }

            if (!File.Exists(path))
            {
                return CreateNotFoundMessage(path);
            }

            string copiedPath = Path.GetFullPath(Path.Combine(directory, Path.GetFileName(path)));
            if (string.Equals(Path.GetFullPath(path), copiedPath, StringComparison.OrdinalIgnoreCase))
            {
                return "コピー先のフォルダにあるファイルは、コピーして開けません。\n" + TruncatePath(path);
            }

            Directory.CreateDirectory(directory);
            File.Copy(path, copiedPath, true);

            // 読み取り専用・隠しファイル・システムの属性もコピーされ、次に上書きできなくなるため外す
            File.SetAttributes(copiedPath, File.GetAttributes(copiedPath) & ~(FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System));
            StartProcess(new ProcessStartInfo(copiedPath));
            return null;
        }

        /// <summary>
        /// プロセスを起動し、終了を待たずに戻ります。
        /// </summary>
        /// <param name="startInfo">起動情報。</param>
        protected virtual void StartProcess(ProcessStartInfo startInfo)
        {
            ThrowIfNull(startInfo, "startInfo");

            // Dispose してもプロセスは終了しない（既存のプロセスで開いた場合は null が返る）
            using (Process.Start(startInfo))
            {
            }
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
                || ex is Win32Exception;
        }

        private static string TruncatePath(string path)
        {
            return path == null || path.Length <= MaxPathLengthInMessage ? path : path.Substring(0, MaxPathLengthInMessage - 1) + "…";
        }

        private static void ThrowIfNull(object value, string paramName)
        {
            if (value == null)
            {
                throw new ArgumentNullException(paramName);
            }
        }
    }

    /// <summary>
    /// クリップボードの内容から開けるものを表します。
    /// </summary>
    public class ClipOpenTarget
    {
        /// <summary>
        /// ブラウザーで開く URL を取得します（無い場合は null）。
        /// </summary>
        public virtual Uri Url { get; protected set; }

        /// <summary>
        /// エクスプローラーで開くフォルダのパスを取得します（無い場合は null）。
        /// </summary>
        public virtual string FolderPath { get; protected set; }

        /// <summary>
        /// コピーして開くファイルのパスを取得します（無い場合は null）。
        /// </summary>
        public virtual string FilePath { get; protected set; }

        /// <summary>
        /// クリップボードの内容から開けるものを調べ、プロパティに設定します（画面とは別のスレッドで呼ばれます）。
        /// </summary>
        /// <param name="content">ファイルのドロップ リストの先頭のパス、またはテキストの最初の行。</param>
        /// <param name="isFileDrop">ドロップ リストのパスの場合は true。</param>
        public virtual void Load(string content, bool isFileDrop)
        {
            ThrowIfNull(content, "content");
            Url = null;
            FolderPath = null;
            FilePath = null;

            if (!isFileDrop)
            {
                Uri uri;
                if (TryCreateWebUrl(content, out uri))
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
            return path != null
                && path.Length >= 3
                && ((path[1] == ':' && IsSeparator(path[2])) || (IsSeparator(path[0]) && IsSeparator(path[1])));
        }

        /// <summary>
        /// 文字列が http・https の URL の場合に、URL として取得します。
        /// </summary>
        /// <param name="value">対象の文字列。</param>
        /// <param name="url">取得した URL（http・https の URL でない場合は null）。</param>
        /// <returns>http・https の URL の場合は true。</returns>
        protected static bool TryCreateWebUrl(string value, out Uri url)
        {
            if (Uri.TryCreate(value, UriKind.Absolute, out url)
                && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps)
                && !string.IsNullOrEmpty(url.Host))
            {
                return true;
            }

            url = null;
            return false;
        }

        private static bool IsSeparator(char value)
        {
            return value == Path.DirectorySeparatorChar || value == Path.AltDirectorySeparatorChar;
        }

        private static void ThrowIfNull(object value, string paramName)
        {
            if (value == null)
            {
                throw new ArgumentNullException(paramName);
            }
        }
    }
}
