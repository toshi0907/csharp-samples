using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Configuration;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Windows.Forms;
using CommonUtil;

[assembly: AssemblyTitle("SimpleNotify")]
[assembly: AssemblyProduct("SimpleNotify")]
[assembly: ComVisible(false)]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace SimpleNotify
{
    /// <summary>
    /// アプリケーションの入口です。
    /// </summary>
    public class Program
    {
        /// <summary>
        /// 設定を読み込み、監視を始めます。
        /// </summary>
        [STAThread]
        public static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            NotifyStore store;
            try
            {
                store = NotifyStore.FromSettings();
                store.EnsureFolder();
            }
            catch (Exception ex)
            {
                if (!NotifyStore.IsExpected(ex))
                {
                    throw;
                }

                // 意図しない場所のファイルを削除しないよう、設定に問題がある場合は既定のフォルダを使わずに終了する
                MessageBox.Show(
                    "監視フォルダーを使えません。\nSimpleNotify.exe.config の " + NotifyStore.WatchFolderKey
                        + " に、書き込みできる通知専用のフォルダを絶対パスで設定してください（空の場合は、実行ファイルと同じフォルダの Notify）。",
                    "SimpleNotify",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            Application.Run(new FormSimpleNotify(store));
        }
    }

    /// <summary>
    /// 通知ファイル 1 つ分の、表示した内容を表します。
    /// </summary>
    public class NotifyFile
    {
        /// <summary>
        /// パスと内容を指定して作成します。
        /// </summary>
        /// <param name="path">ファイルのパス。</param>
        /// <param name="content">ファイルの内容（読み取れない場合はエラー内容）。</param>
        public NotifyFile(string path, string content)
        {
            FilePath = path;
            Content = content;
        }

        /// <summary>ファイルのパスを取得します。</summary>
        public string FilePath { get; private set; }

        /// <summary>ファイルの内容（読み取れない場合はエラー内容）を取得します。</summary>
        public string Content { get; private set; }

        /// <summary>ファイル名を取得します。</summary>
        public string FileName
        {
            get { return Path.GetFileName(FilePath); }
        }
    }

    /// <summary>
    /// 監視フォルダーの通知ファイルを読み込み・削除します。
    /// </summary>
    public class NotifyStore
    {
        /// <summary>監視フォルダーの設定のキーです。</summary>
        public const string WatchFolderKey = "StringCheckPath";

        private readonly string watchFolder;

        /// <summary>
        /// 監視フォルダーを指定して作成します。
        /// </summary>
        /// <param name="watchFolder">監視フォルダーの絶対パス。</param>
        public NotifyStore(string watchFolder)
        {
            // カレント ディレクトリやカレント ドライブによって場所が変わるパス（"a"、"\a"、"C:a"）は使わない
            if (Path.GetPathRoot(watchFolder).Length < 3)
            {
                throw new ArgumentException("フォルダは絶対パスで指定してください。");
            }

            this.watchFolder = Path.GetFullPath(watchFolder);
        }

        /// <summary>
        /// 設定ファイル（App.config）のフォルダを使って作成します。
        /// </summary>
        /// <returns>作成したインスタンス。</returns>
        public static NotifyStore FromSettings()
        {
            string value = Environment.ExpandEnvironmentVariables(ConfigurationManager.AppSettings[WatchFolderKey] ?? string.Empty).Trim();
            return new NotifyStore(value.Length == 0 ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Notify") : value);
        }

        /// <summary>
        /// 設定の読み込みやファイルの操作で起こり得る例外かどうかを返します。
        /// </summary>
        /// <param name="ex">発生した例外。</param>
        /// <returns>起こり得る例外の場合は true。</returns>
        public static bool IsExpected(Exception ex)
        {
            return ex is IOException
                || ex is UnauthorizedAccessException
                || ex is SecurityException
                || ex is ArgumentException
                || ex is NotSupportedException
                || ex is ConfigurationErrorsException;
        }

        /// <summary>
        /// 監視フォルダーが無ければ作成します。
        /// </summary>
        public void EnsureFolder()
        {
            Directory.CreateDirectory(watchFolder);
        }

        /// <summary>
        /// 監視フォルダーの直下にあるすべてのファイルを読み込みます。
        /// </summary>
        /// <returns>読み込んだファイル。</returns>
        public List<NotifyFile> ReadFiles()
        {
            return Directory.GetFiles(watchFolder).Select(path => new NotifyFile(path, ReadContent(path))).ToList();
        }

        /// <summary>
        /// 読み込んだ後に内容が変わっていなければ、ファイルを削除します。
        /// </summary>
        /// <param name="file">削除するファイル。</param>
        public void Delete(NotifyFile file)
        {
            // 同じ名前で書き換えられた内容はまだ表示していないので、残して次の確認で通知する（既に無いファイルも、ここで対象から外れる）
            if (ReadContent(file.FilePath) == file.Content)
            {
                File.Delete(file.FilePath);
            }
        }

        private static string ReadContent(string path)
        {
            try
            {
                return FileUtility.ReadAllTextShared(path, Encoding.GetEncoding("shift_jis"));
            }
            catch (Exception ex)
            {
                // 1 つのファイルが読めなくても、ほかの通知を表示できるようにする
                return string.Format("[読み取りエラー: {0}]", ex.Message);
            }
        }
    }

    /// <summary>
    /// 監視フォルダーのファイルを通知として表示するウィンドウです。
    /// </summary>
    [DesignerCategory("Code")]
    public class FormSimpleNotify : Form
    {
        private const int FormWidth = 400;
        private const int ItemMargin = 20;
        private const int CheckInterval = 2000;

        private static readonly Point DefaultLocation = new Point(0, 0);

        private readonly NotifyStore store;
        private readonly Size defaultSize;
        private readonly Label labelTitle;
        private readonly TextBox textBoxContent;
        private readonly Timer timerCheck;
        private readonly ContextMenuStrip trayMenu;
        private readonly NotifyIcon trayIcon;
        private List<NotifyFile> displayedFiles = new List<NotifyFile>();
        private bool exiting;

        /// <summary>
        /// ウィンドウを作成します。
        /// </summary>
        /// <param name="store">通知ファイルの読み込みと削除に使うインスタンス。</param>
        public FormSimpleNotify(NotifyStore store)
        {
            this.store = store;

            Text = "通知";
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.None;
            TopMost = true;
            BackColor = Color.LightYellow;
            Location = DefaultLocation;

            int width = FormWidth - ItemMargin * 2;
            int top = ItemMargin;
            labelTitle = new Label
            {
                Name = "TitleLabel",
                Location = new Point(ItemMargin, top),
                Size = new Size(width, 40),
                Text = "通知なし",
                TextAlign = ContentAlignment.TopLeft,
                AutoEllipsis = true,

                // ファイル名の & を、アクセス キーの指定として扱わない
                UseMnemonic = false
            };
            top += labelTitle.Height + ItemMargin;

            textBoxContent = new TextBox
            {
                Name = "ContentBox",
                Multiline = true,
                Location = new Point(ItemMargin, top),
                Size = new Size(width, 100),
                Enabled = false
            };
            top += textBoxContent.Height + ItemMargin;

            var okButton = new Button
            {
                Name = "OkButton",
                Text = "OK",
                Location = new Point(ItemMargin, top),
                Size = new Size(width, 30),
                FlatStyle = FlatStyle.Flat
            };
            okButton.Click += OkButton_Click;
            top += okButton.Height + ItemMargin;

            Controls.AddRange(new Control[] { labelTitle, textBoxContent, okButton });
            defaultSize = new Size(FormWidth, top);
            Size = defaultSize;

            trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("終了", null, ExitItem_Click);
            trayIcon = new NotifyIcon
            {
                Icon = SystemIcons.Information,
                Text = "SimpleNotify",
                ContextMenuStrip = trayMenu
            };

            timerCheck = new Timer { Interval = CheckInterval };
            timerCheck.Tick += TimerCheck_Tick;
        }

        /// <summary>
        /// 監視を始め、ウィンドウを隠します。
        /// </summary>
        /// <param name="e">イベントのデータ。</param>
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            trayIcon.Visible = true;
            timerCheck.Start();

            // 読み込みの途中では隠せないので、完了した後に隠す
            BeginInvoke(new MethodInvoker(Hide));
        }

        /// <summary>
        /// 位置が変わった場合に元に戻します。
        /// </summary>
        /// <param name="e">イベントのデータ。</param>
        protected override void OnMove(EventArgs e)
        {
            base.OnMove(e);
            ResetBounds();
        }

        /// <summary>
        /// 利用者が閉じた場合は、終了せずに隠して監視を続けます。
        /// </summary>
        /// <param name="e">イベントのデータ。</param>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Windows のシャットダウンやログオフ、タスク マネージャーからの終了は妨げない
            if (e.CloseReason == CloseReason.UserClosing && !exiting)
            {
                e.Cancel = true;
                Hide();
            }

            base.OnFormClosing(e);
        }

        /// <summary>
        /// タイマーと、通知領域のアイコンを破棄します。
        /// </summary>
        /// <param name="disposing">マネージ リソースも破棄する場合は true。</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timerCheck.Dispose();
                trayIcon.Dispose();
                trayMenu.Dispose();
            }

            base.Dispose(disposing);
        }

        private void ResetBounds()
        {
            // 最小化している間の位置と大きさは、元に戻す対象ではない（コンストラクターでの設定中も何もしない）
            if (WindowState != FormWindowState.Normal || defaultSize.IsEmpty)
            {
                return;
            }

            if (Size != defaultSize)
            {
                Size = defaultSize;
            }

            if (Location != DefaultLocation)
            {
                Location = DefaultLocation;
            }
        }

        private void TimerCheck_Tick(object sender, EventArgs e)
        {
            ResetBounds();

            List<NotifyFile> files;
            try
            {
                files = store.ReadFiles();
            }
            catch (Exception ex)
            {
                if (!NotifyStore.IsExpected(ex))
                {
                    throw;
                }

                // 監視フォルダーに一時的に接続できない場合などは、表示を変えずに次の確認を待つ
                return;
            }

            if (files.Count == 0)
            {
                displayedFiles = files;
                Hide();
                return;
            }

            ShowFiles(files);
        }

        private void ShowFiles(List<NotifyFile> files)
        {
            string separator = Environment.NewLine + "--------------------" + Environment.NewLine;
            labelTitle.Text = "＜通知＞" + Environment.NewLine + string.Join(Environment.NewLine, files.Select(file => file.FileName));
            textBoxContent.Text = Environment.NewLine + string.Join(separator, files.Select(FormatFile));
            displayedFiles = files;

            if (!Visible)
            {
                Show();
                WindowState = FormWindowState.Normal;
                Activate();
            }
        }

        private static string FormatFile(NotifyFile file)
        {
            string header = "【" + file.FileName + "】";
            return file.Content.Trim().Length == 0 ? header : header + Environment.NewLine + file.Content;
        }

        private void OkButton_Click(object sender, EventArgs e)
        {
            Hide();

            // 監視フォルダーを取得し直すと、表示した後に追加されたファイルまで削除してしまうので、表示したファイルだけを使う
            List<NotifyFile> files = displayedFiles;
            displayedFiles = new List<NotifyFile>();
            string error = null;
            foreach (NotifyFile file in files)
            {
                try
                {
                    store.Delete(file);
                }
                catch (Exception ex)
                {
                    if (!NotifyStore.IsExpected(ex))
                    {
                        throw;
                    }

                    // 削除できないファイルがあっても、残りのファイルは削除する
                    error = error ?? ex.Message;
                }
            }

            if (error != null)
            {
                MessageBox.Show(this, "ファイルの削除に失敗しました: " + error, "SimpleNotify", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ExitItem_Click(object sender, EventArgs e)
        {
            exiting = true;
            Close();
        }
    }
}
