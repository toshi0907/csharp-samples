using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Configuration;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using CommonUtil;

[assembly: AssemblyTitle("WindowSwitcher")]
[assembly: AssemblyProduct("WindowSwitcher")]
[assembly: ComVisible(false)]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace WindowSwitcher
{
    /// <summary>
    /// アプリケーションの入口です。
    /// </summary>
    public class Program
    {
        /// <summary>
        /// 設定を読み込み、対象アプリの監視を始めます。
        /// </summary>
        [STAThread]
        public static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            IList<string> processNames;
            try
            {
                processNames = SwitcherSettings.GetTargetProcessNames();
            }
            catch (ConfigurationErrorsException)
            {
                MessageBox.Show(
                    "設定ファイル（WindowSwitcher.exe.config）を読み込めません。",
                    "WindowSwitcher",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            Application.Run(new FormWindowSwitcher(processNames));
        }
    }

    /// <summary>
    /// 設定ファイル（App.config）を読み込みます。
    /// </summary>
    public class SwitcherSettings
    {
        /// <summary>対象アプリのプロセス名の設定のキーです。</summary>
        public const string TargetProcessNamesKey = "TargetProcessNames";

        private const string DefaultProcessName = "Code";
        private const string ExeExtension = ".exe";

        /// <summary>
        /// 設定ファイルから対象アプリのプロセス名を取得します。
        /// </summary>
        /// <returns>プロセス名の一覧。</returns>
        public static IList<string> GetTargetProcessNames()
        {
            return ParseProcessNames(ConfigurationManager.AppSettings[TargetProcessNamesKey]);
        }

        /// <summary>
        /// ; で区切った文字列をプロセス名の一覧に変換します。
        /// </summary>
        /// <param name="value">変換する文字列。</param>
        /// <returns>プロセス名の一覧。1 つも無い場合は既定のプロセス名。</returns>
        public static IList<string> ParseProcessNames(string value)
        {
            List<string> names = (value ?? string.Empty).Split(';')
                .Select(name => RemoveExeExtension(name.Trim()))
                .Where(name => name.Length > 0)
                .ToList();
            return names.Count > 0 ? names : new List<string> { DefaultProcessName };
        }

        private static string RemoveExeExtension(string name)
        {
            // プロセス名には拡張子が付かないので、付けて指定された場合も使えるようにする
            return name.EndsWith(ExeExtension, StringComparison.OrdinalIgnoreCase)
                ? name.Substring(0, name.Length - ExeExtension.Length)
                : name;
        }
    }

    /// <summary>
    /// アクティブな対象アプリのウィンドウの上に、同じアプリのウィンドウの一覧を表示するウィンドウです。
    /// </summary>
    [DesignerCategory("Code")]
    public class FormWindowSwitcher : Form
    {
        private const int MinimumWidth = 300;
        private const int MinimumHeight = 28;
        private const int ButtonHeight = 20;
        private const int ButtonTextPadding = 12;
        private const int ActiveInterval = 200;
        private const int IdleInterval = 1000;
        private const int ButtonsInterval = 1000;

        private const int WsExTopMost = 0x00000008;
        private const int WsExToolWindow = 0x00000080;

        // タイトルの & を、アクセス キーの指定として扱わない
        private const TextFormatFlags TitleFormat = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine
            | TextFormatFlags.EndEllipsis | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;

        private readonly HashSet<string> processNames;
        private readonly FlowLayoutPanel buttonPanel;
        private readonly Font activeFont;
        private readonly ToolTip titleToolTip;
        private readonly Timer timerActive;
        private readonly Timer timerButtons;
        private readonly ContextMenuStrip trayMenu;
        private readonly NotifyIcon trayIcon;
        private IntPtr activeHandle = IntPtr.Zero;
        private string activeProcessName = string.Empty;
        private bool exiting;

        /// <summary>
        /// ウィンドウを作成します。
        /// </summary>
        /// <param name="processNames">対象アプリのプロセス名（大文字と小文字は区別しない）。</param>
        public FormWindowSwitcher(IEnumerable<string> processNames)
        {
            this.processNames = new HashSet<string>(processNames, StringComparer.OrdinalIgnoreCase);

            Text = "WindowSwitcher";
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            BackColor = Color.DarkGray;
            Size = new Size(MinimumWidth, MinimumHeight);
            activeFont = new Font(Font, FontStyle.Bold);

            buttonPanel = new FlowLayoutPanel
            {
                Name = "ButtonPanel",
                Dock = DockStyle.Fill,
                Padding = new Padding(1)
            };
            Controls.Add(buttonPanel);

            // このウィンドウは通常アクティブにならないので、アクティブでなくても表示する
            titleToolTip = new ToolTip { ShowAlways = true };

            trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("終了", null, ExitItem_Click);
            trayIcon = new NotifyIcon
            {
                Icon = SystemIcons.Application,
                Text = "WindowSwitcher",
                ContextMenuStrip = trayMenu
            };

            timerActive = new Timer { Interval = ActiveInterval };
            timerActive.Tick += TimerActive_Tick;
            timerButtons = new Timer { Interval = ButtonsInterval };
            timerButtons.Tick += TimerButtons_Tick;
        }

        /// <summary>
        /// 表示したときに、対象のウィンドウからフォーカスを奪わないようにします。
        /// </summary>
        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        /// <summary>
        /// 最前面に表示し、Alt + Tab の一覧に出さないためのスタイルを追加します。
        /// </summary>
        protected override CreateParams CreateParams
        {
            get
            {
                // TopMost プロパティを使うと、ShowWithoutActivation が効かずにアクティブになることがある
                CreateParams createParams = base.CreateParams;
                createParams.ExStyle |= WsExTopMost | WsExToolWindow;
                return createParams;
            }
        }

        /// <summary>
        /// 監視を始め、ウィンドウを隠します。
        /// </summary>
        /// <param name="e">イベントのデータ。</param>
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            trayIcon.Visible = true;
            timerActive.Start();
            timerButtons.Start();

            // 読み込みの途中では隠せないので、完了した後に隠す
            BeginInvoke(new MethodInvoker(Hide));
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
        /// タイマー、通知領域のアイコン、ツール チップ、フォントを破棄します。
        /// </summary>
        /// <param name="disposing">マネージ リソースも破棄する場合は true。</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timerActive.Dispose();
                timerButtons.Dispose();
                trayIcon.Dispose();
                trayMenu.Dispose();
                titleToolTip.Dispose();
            }

            base.Dispose(disposing);

            // ボタンが使っているので、ボタンを破棄した後に破棄する
            if (disposing)
            {
                activeFont.Dispose();
            }
        }

        private void TimerActive_Tick(object sender, EventArgs e)
        {
            // このウィンドウを操作している間は、表示したままにする
            if (ActiveForm == this)
            {
                return;
            }

            WindowHandleItem active = WindowHandleUtility.GetActiveWindowItem();
            if (active == null || !processNames.Contains(active.ProcessName))
            {
                activeHandle = IntPtr.Zero;
                Hide();
                timerActive.Interval = IdleInterval;
                return;
            }

            timerActive.Interval = ActiveInterval;
            if (active.Handle != activeHandle)
            {
                activeHandle = active.Handle;
                activeProcessName = active.ProcessName;
                UpdateButtons();
            }

            ShowAbove(WindowHandleUtility.GetWindowRect(activeHandle).ToRectangle());
        }

        private void TimerButtons_Tick(object sender, EventArgs e)
        {
            if (activeHandle != IntPtr.Zero)
            {
                UpdateButtons();
            }
        }

        private void ShowAbove(Rectangle target)
        {
            int width = Math.Max(target.Width, MinimumWidth);
            int height = LayoutButtons(width);
            int top = target.Top - height;

            // 最大化されている場合など、画面の上端との間に収まらないときは表示しない
            if (target.IsEmpty || top < Screen.FromRectangle(target).WorkingArea.Top)
            {
                Hide();
                return;
            }

            Bounds = new Rectangle(target.Left, top, width, height);
            Show();
        }

        /// <summary>
        /// ボタンの幅を決め、すべてのボタンを折り返して表示するのに必要な高さを返します。
        /// </summary>
        private int LayoutButtons(int width)
        {
            foreach (Button button in buttonPanel.Controls)
            {
                // 強調が切り替わっても並びが変わらないよう、常に太字の幅にする（省略を指定すると、省略した後の幅になるので外す）
                int textWidth = TextRenderer.MeasureText(button.AccessibleName, activeFont, Size.Empty, TitleFormat & ~TextFormatFlags.EndEllipsis).Width;
                button.Width = Math.Min(textWidth + ButtonTextPadding, width - buttonPanel.Padding.Horizontal - button.Margin.Horizontal);
            }

            return Math.Max(buttonPanel.GetPreferredSize(new Size(width, 0)).Height, MinimumHeight);
        }

        private void UpdateButtons()
        {
            // ほかの対象アプリのボタンも、並び順が変わらないように隠して残す
            List<WindowHandleItem> items = WindowHandleUtility.GetWindows().Where(item => processNames.Contains(item.ProcessName)).ToList();
            var handles = new HashSet<IntPtr>(items.Select(item => item.Handle));

            buttonPanel.SuspendLayout();

            // 列挙中のコレクションから削除しないよう、先に一覧を作る
            foreach (Button button in buttonPanel.Controls.Cast<Button>().Where(button => !handles.Contains((IntPtr)button.Tag)).ToList())
            {
                titleToolTip.SetToolTip(button, null);
                button.Dispose();
            }

            Dictionary<IntPtr, Button> buttons = buttonPanel.Controls.Cast<Button>().ToDictionary(button => (IntPtr)button.Tag);
            foreach (WindowHandleItem item in items)
            {
                Button button;
                if (!buttons.TryGetValue(item.Handle, out button))
                {
                    button = CreateButton(item.Handle);
                    buttonPanel.Controls.Add(button);
                }

                if (button.AccessibleName != item.Title)
                {
                    button.AccessibleName = item.Title;
                    titleToolTip.SetToolTip(button, item.Title);
                    button.Invalidate();
                }

                button.Font = item.Handle == activeHandle ? activeFont : Font;
                button.Visible = string.Equals(item.ProcessName, activeProcessName, StringComparison.OrdinalIgnoreCase);
            }

            buttonPanel.ResumeLayout();
        }

        private static Button CreateButton(IntPtr handle)
        {
            var button = new Button
            {
                Height = ButtonHeight,
                FlatStyle = FlatStyle.Flat,
                ForeColor = Color.White,
                Tag = handle
            };
            button.Paint += Button_Paint;
            button.Click += delegate { WindowHandleUtility.ActivateWindow(handle); };
            return button;
        }

        private static void Button_Paint(object sender, PaintEventArgs e)
        {
            // Text プロパティでは、幅に収まらないタイトルが複数行に折り返されて見えなくなるため、1 行で描画する
            var button = (Button)sender;
            TextRenderer.DrawText(e.Graphics, button.AccessibleName, button.Font, button.ClientRectangle, button.ForeColor, TitleFormat);
        }

        private void ExitItem_Click(object sender, EventArgs e)
        {
            exiting = true;
            Close();
        }
    }
}
