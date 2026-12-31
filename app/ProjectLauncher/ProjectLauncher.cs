using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Configuration;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Windows.Forms;
using CommonUtil;

[assembly: AssemblyTitle("ProjectLauncher")]
[assembly: AssemblyProduct("ProjectLauncher")]
[assembly: ComVisible(false)]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace ProjectLauncher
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
            Application.Run(new MainForm(LauncherSettings.Load()));
        }
    }

    /// <summary>
    /// アプリの設定です。
    /// </summary>
    public class LauncherSettings
    {
        /// <summary>ベースフォルダのキーです。</summary>
        public const string BaseDirectoryKey = "BaseDirectory";

        /// <summary>「Proj」ボタンで開くパスのキーです。</summary>
        public const string ProjPathKey = "ProjPath";

        private const string WindowLeftKey = "WindowLeft";
        private const string WindowTopKey = "WindowTop";
        private const string WindowWidthKey = "WindowWidth";
        private const int MinWindowWidth = 220;
        private const int MaxCoordinate = 100000;

        /// <summary>
        /// 既定値で設定を作成します。
        /// </summary>
        public LauncherSettings()
        {
            WindowLeft = 0;
            WindowTop = 900;
            WindowWidth = 300;
        }

        /// <summary>プロジェクトのフォルダを置くフォルダの絶対パス（未設定の場合は null）を取得または設定します。</summary>
        public string BaseDirectory { get; set; }

        /// <summary>「Proj」ボタンで開くファイルまたはフォルダの絶対パス（未設定の場合は null）を取得または設定します。</summary>
        public string ProjPath { get; set; }

        /// <summary>ウィンドウの左端の位置を取得または設定します。</summary>
        public int WindowLeft { get; set; }

        /// <summary>ウィンドウの上端の位置を取得または設定します。</summary>
        public int WindowTop { get; set; }

        /// <summary>ウィンドウの幅を取得または設定します。</summary>
        public int WindowWidth { get; set; }

        /// <summary>
        /// 設定ファイル（App.config）から設定を読み込みます。
        /// </summary>
        /// <returns>設定。読み込めない値は既定値。</returns>
        public static LauncherSettings Load()
        {
            var settings = new LauncherSettings();
            settings.BaseDirectory = ToAbsolutePath(GetValue(BaseDirectoryKey));
            settings.ProjPath = ToAbsolutePath(GetValue(ProjPathKey));
            settings.WindowLeft = ToInt32(GetValue(WindowLeftKey), -MaxCoordinate, settings.WindowLeft);
            settings.WindowTop = ToInt32(GetValue(WindowTopKey), -MaxCoordinate, settings.WindowTop);
            settings.WindowWidth = ToInt32(GetValue(WindowWidthKey), MinWindowWidth, settings.WindowWidth);
            return settings;
        }

        private static string GetValue(string key)
        {
            try
            {
                return ConfigurationManager.AppSettings[key] ?? string.Empty;
            }
            catch (ConfigurationErrorsException)
            {
                // 設定ファイルが壊れている場合は未設定として扱い、起動時に設定方法を案内する
                return string.Empty;
            }
        }

        private static string ToAbsolutePath(string value)
        {
            string path = Environment.ExpandEnvironmentVariables(value).Trim();
            try
            {
                return Path.IsPathRooted(path) ? path : null;
            }
            catch (ArgumentException)
            {
                // パスに使えない文字を含む場合
                return null;
            }
        }

        private static int ToInt32(string value, int min, int defaultValue)
        {
            int number;
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out number) && number >= min && number <= MaxCoordinate
                ? number
                : defaultValue;
        }
    }

    /// <summary>
    /// プロジェクトのフォルダにあるファイル 1 つ分の表示内容です。
    /// </summary>
    public class LauncherItem
    {
        private const string SeparatorMark = "★";

        /// <summary>
        /// ファイルを調べて、表示内容を決めます。
        /// </summary>
        /// <param name="path">ファイルまたはショートカットのパス。</param>
        public LauncherItem(string path)
        {
            FilePath = path;
            BackColor = Color.Empty;

            string fileName = Path.GetFileName(path);
            if (fileName.Contains(SeparatorMark))
            {
                IsSeparator = true;
                Text = fileName.Replace(SeparatorMark, "").Replace(" - コピー", "");
                return;
            }

            Text = Path.GetFileNameWithoutExtension(path).Replace(" - ショートカット", "");
            SetTarget(ShortcutUtility.GetTargetPath(path) ?? path);
        }

        /// <summary>押したときに開くファイルのパスを取得します。</summary>
        public string FilePath { get; private set; }

        /// <summary>ボタンではなく、区切りの見出しとして表示するかどうかを取得します。</summary>
        public bool IsSeparator { get; private set; }

        /// <summary>表示する文字列を取得します。</summary>
        public string Text { get; private set; }

        /// <summary>ボタンの背景色（変更しない場合は Color.Empty）を取得します。</summary>
        public Color BackColor { get; private set; }

        /// <summary>アイコンを取得するパス（アイコンを表示しない場合は null）を取得します。</summary>
        public string IconPath { get; private set; }

        /// <summary>リンク先やファイルがあり、開けるかどうかを取得します。</summary>
        public bool Exists { get; private set; }

        private void SetTarget(string target)
        {
            string extension = GetExtension(target);
            bool isWebPage = StartsWith(target, "http://") || StartsWith(target, "https://");
            bool isDirectory = Directory.Exists(target);
            Exists = isWebPage || isDirectory || File.Exists(target);

            if (IsAny(extension, ".xls", ".xlsm", ".xlsx"))
            {
                SetKind(Color.LightGreen, target);
            }
            else if (IsAny(extension, ".exe", ".bat"))
            {
                SetKind(Color.LightPink, target);
            }
            else if (isDirectory)
            {
                SetKind(Color.PapayaWhip, target);
            }
            else if (isWebPage)
            {
                // 個別のアイコンを外部から取得しないよう、拡張子 .url に関連付けられたアイコンにする
                SetKind(Color.LightCyan, "web.url");
            }
            else if (IsAny(extension, ".oft", ".msg"))
            {
                SetKind(Color.LightBlue, target);
            }
            else
            {
                Text += extension;
            }
        }

        private void SetKind(Color backColor, string iconPath)
        {
            BackColor = backColor;
            IconPath = iconPath;
        }

        private static string GetExtension(string target)
        {
            try
            {
                return Path.GetExtension(target);
            }
            catch (ArgumentException)
            {
                // URL に、パスに使えない文字が含まれる場合
                return string.Empty;
            }
        }

        private static bool StartsWith(string value, string prefix)
        {
            return value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsAny(string extension, params string[] candidates)
        {
            return Array.Exists(candidates, candidate => string.Equals(candidate, extension, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>
    /// ファイルやフォルダを、関連付けられたアプリで開きます。
    /// </summary>
    public class FileOpener : ProcessUtility
    {
        /// <summary>
        /// インスタンスは作成しません。
        /// </summary>
        protected FileOpener()
        {
        }

        /// <summary>
        /// ファイル・ショートカット・フォルダを開きます。
        /// </summary>
        /// <param name="path">開くパス。</param>
        public static void Open(string path)
        {
            StartProcess(new ProcessStartInfo(path));
        }
    }

    /// <summary>
    /// プロジェクトの一覧と、プロジェクトごとのファイルの一覧を表示するウィンドウです。
    /// </summary>
    [DesignerCategory("Code")]
    public class MainForm : Form
    {
        private const int ButtonHeight = 22;
        private const int ButtonLeft = 10;
        private const int SeparatorHeight = 14;
        private const int HeaderTop = 10;
        private const int HeaderHeight = 52;
        private const int HeaderGap = 10;
        private const int HomeButtonWidth = 50;
        private const int BottomMargin = 11;

        // ウィンドウの幅から、枠と左右の余白を除いてボタンの幅にするための値
        private const int HorizontalMargin = 35;
        private const int IconSize = ButtonHeight - 4;
        private const int ErrorCancelled = 1223;

        private readonly LauncherSettings settings;
        private readonly Font buttonFont = new Font("BIZ UDゴシック", 8f);
        private readonly Font boldFont;
        private readonly Panel header = new Panel();
        private readonly Panel body = new Panel();
        private readonly Button settingButton;
        private readonly Button projButton;
        private readonly Button homeButton;

        // 画面内に収めるために動かす前の位置。ボタンが減ったときに元の位置へ戻すために使う
        private Point preferredLocation;
        private Point placedLocation;

        /// <summary>
        /// ウィンドウを作成します。
        /// </summary>
        /// <param name="settings">アプリの設定。</param>
        public MainForm(LauncherSettings settings)
        {
            this.settings = settings;
            boldFont = new Font(Font, FontStyle.Bold);
            preferredLocation = new Point(settings.WindowLeft, settings.WindowTop);

            Text = "ProjectLauncher";
            StartPosition = FormStartPosition.Manual;
            Location = preferredLocation;
            Width = settings.WindowWidth;

            settingButton = CreateButton("SettingButton", "Setting", OpenBaseDirectory);
            projButton = CreateButton("ProjButton", "Proj", () => Open(settings.ProjPath));
            projButton.Enabled = settings.ProjPath != null;
            homeButton = CreateButton("HomeButton", "HOME", ShowProjects);
            homeButton.BackColor = Color.LightYellow;
            homeButton.TextAlign = ContentAlignment.MiddleCenter;
            header.Name = "Header";
            header.Dock = DockStyle.Top;
            header.Height = HeaderHeight;
            header.TabIndex = 0;
            header.Controls.AddRange(new Control[] { settingButton, projButton, homeButton });

            body.Name = "Body";
            body.Dock = DockStyle.Fill;
            body.AutoScroll = true;
            body.TabIndex = 1;

            // 後から追加したものが先に配置されるので、上部に固定するヘッダーを後に追加する
            Controls.Add(body);
            Controls.Add(header);
        }

        /// <summary>
        /// 初期画面（プロジェクトの一覧）を表示します。
        /// </summary>
        /// <param name="e">イベントのデータ。</param>
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            ShowProjects();
        }

        /// <summary>
        /// 利用者がウィンドウを動かした場合に、その位置を覚えます。
        /// </summary>
        /// <param name="e">イベントのデータ。</param>
        protected override void OnResizeEnd(EventArgs e)
        {
            base.OnResizeEnd(e);
            if (Location != placedLocation)
            {
                preferredLocation = Location;
                placedLocation = Location;
            }
        }

        /// <summary>
        /// フォントを解放します。
        /// </summary>
        /// <param name="disposing">Dispose から呼ばれた場合は true。</param>
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                buttonFont.Dispose();
                boldFont.Dispose();
            }
        }

        private void ShowProjects()
        {
            var controls = new List<Control>();
            foreach (string directory in GetProjectDirectories())
            {
                string path = directory;
                controls.Add(CreateButton("ItemButton", Path.GetFileName(path), () => ShowFiles(path)));
            }

            ShowControls(controls);
        }

        private string[] GetProjectDirectories()
        {
            if (settings.BaseDirectory == null)
            {
                ShowNotConfigured();
                return new string[0];
            }

            try
            {
                if (!Directory.Exists(settings.BaseDirectory))
                {
                    Directory.CreateDirectory(settings.BaseDirectory);
                }

                return Directory.GetDirectories(settings.BaseDirectory);
            }
            catch (Exception ex)
            {
                if (!IsExpected(ex))
                {
                    throw;
                }

                ShowMessage("ベースフォルダを作成できないか、読み取れません。\n設定ファイルの " + LauncherSettings.BaseDirectoryKey + " と、フォルダのアクセス権を確認してください。");
                return new string[0];
            }
        }

        private void ShowFiles(string directory)
        {
            string[] files;
            try
            {
                files = Directory.GetFiles(directory);
            }
            catch (Exception ex)
            {
                if (!IsExpected(ex))
                {
                    throw;
                }

                ShowMessage("プロジェクトのフォルダを読み取れません。\nフォルダが移動または削除されていないか、アクセス権があるかを確認してください。");
                return;
            }

            var controls = new List<Control>();
            var title = new Label { Name = "TitleLabel", Text = Path.GetFileName(directory), Font = boldFont, UseMnemonic = false };
            controls.Add(title);
            foreach (string file in files)
            {
                var item = new LauncherItem(file);
                controls.Add(item.IsSeparator ? CreateSeparator(item) : (Control)CreateItemButton(item));
            }

            ShowControls(controls);
        }

        private Label CreateSeparator(LauncherItem item)
        {
            return new Label
            {
                Name = "SeparatorLabel",
                Text = item.Text,
                Height = SeparatorHeight,
                Font = boldFont,
                TextAlign = ContentAlignment.MiddleCenter,
                UseMnemonic = false
            };
        }

        private Button CreateItemButton(LauncherItem item)
        {
            Button button = CreateButton("ItemButton", item.Text, () => Open(item.FilePath));
            button.Enabled = item.Exists;
            if (item.BackColor != Color.Empty)
            {
                button.BackColor = item.BackColor;
            }

            Image image = item.IconPath == null ? null : CreateIconImage(item.IconPath);
            if (image != null)
            {
                button.Image = image;
                button.ImageAlign = ContentAlignment.MiddleLeft;
                button.TextImageRelation = TextImageRelation.ImageBeforeText;
                button.Disposed += delegate { image.Dispose(); };
            }
            else
            {
                // アイコンがあるボタンと文字の位置を揃える
                button.Padding = new Padding(IconSize, 0, 0, 0);
            }

            return button;
        }

        private Button CreateButton(string name, string text, Action click)
        {
            var button = new Button
            {
                Name = name,
                Text = text,
                Height = ButtonHeight,
                FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = buttonFont,

                // 名前に含まれる & をそのまま表示する
                UseMnemonic = false
            };
            button.Click += delegate { click(); };
            return button;
        }

        private static Image CreateIconImage(string path)
        {
            using (Icon icon = FileIconUtility.GetIcon(path, FileIconSize.Large))
            {
                if (icon == null)
                {
                    return null;
                }

                var image = new Bitmap(IconSize, IconSize);
                using (Bitmap source = icon.ToBitmap())
                using (Graphics graphics = Graphics.FromImage(image))
                {
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.DrawImage(source, new Rectangle(0, 0, IconSize, IconSize));
                }

                return image;
            }
        }

        /// <summary>
        /// ヘッダーの下の表示を入れ替え、ボタンの数に合わせてウィンドウの高さを変えます。
        /// </summary>
        private void ShowControls(List<Control> controls)
        {
            int contentHeight = 0;
            controls.ForEach(control => contentHeight += control.Height);

            int buttonWidth = Width - HorizontalMargin;
            Rectangle bounds = GetWindowBounds(contentHeight);
            LayoutHeader(buttonWidth);

            // 画面に収まらない場合に表示される縦のスクロール バーの分だけ、ボタンの幅を狭くする
            int width = bounds.Height < GetWindowHeight(contentHeight) ? buttonWidth - SystemInformation.VerticalScrollBarWidth : buttonWidth;
            int top = 0;
            foreach (Control control in controls)
            {
                control.SetBounds(ButtonLeft, top, width, control.Height);
                top += control.Height;
            }

            var oldControls = new List<Control>();
            foreach (Control control in body.Controls)
            {
                oldControls.Add(control);
            }

            body.SuspendLayout();
            body.Controls.Clear();
            body.AutoScrollPosition = Point.Empty;
            if (WindowState == FormWindowState.Normal)
            {
                Bounds = bounds;
                placedLocation = Location;
            }

            body.Controls.AddRange(controls.ToArray());
            body.ResumeLayout();
            oldControls.ForEach(control => control.Dispose());
        }

        private void LayoutHeader(int buttonWidth)
        {
            settingButton.SetBounds(ButtonLeft, HeaderTop, buttonWidth / 3, ButtonHeight);
            projButton.SetBounds(settingButton.Right + HeaderGap, HeaderTop, buttonWidth / 3, ButtonHeight);
            homeButton.SetBounds(projButton.Right + HeaderGap, HeaderTop, HomeButtonWidth, ButtonHeight);
        }

        private int GetWindowHeight(int contentHeight)
        {
            return SizeFromClientSize(new Size(0, HeaderHeight + contentHeight + BottomMargin)).Height;
        }

        private Rectangle GetWindowBounds(int contentHeight)
        {
            // 高さで別のモニターに移らないよう、ヘッダーがあるモニターに収める
            ScreenInfo screen = ScreenUtility.GetScreen(new Rectangle(preferredLocation, new Size(Width, HeaderHeight)));
            var bounds = new Rectangle(preferredLocation, new Size(Width, GetWindowHeight(contentHeight)));
            return screen == null ? bounds : ScreenUtility.FitToArea(bounds, screen.WorkingArea);
        }

        private void OpenBaseDirectory()
        {
            if (settings.BaseDirectory == null)
            {
                ShowNotConfigured();
                return;
            }

            Open(settings.BaseDirectory);
        }

        private void Open(string path)
        {
            try
            {
                FileOpener.Open(path);
            }
            catch (Exception ex)
            {
                if (!IsExpected(ex))
                {
                    throw;
                }

                // 管理者としての実行の確認などを利用者が取り消した場合は、失敗として扱わない
                var win32Error = ex as Win32Exception;
                if (win32Error == null || win32Error.NativeErrorCode != ErrorCancelled)
                {
                    ShowMessage("開けませんでした。\nファイルやフォルダ、リンク先があるか、開くアプリが関連付けられているかを確認してください。");
                }
            }
        }

        private void ShowNotConfigured()
        {
            ShowMessage("ベースフォルダが設定されていません。\nProjectLauncher.exe.config の " + LauncherSettings.BaseDirectoryKey + " に、プロジェクトのフォルダを置くフォルダの絶対パスを設定してから、起動し直してください。");
        }

        private void ShowMessage(string message)
        {
            // 起動時に、ウィンドウが表示される前にメッセージだけが表示されないようにする
            BeginInvoke(new Action(() => MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning)));
        }

        private static bool IsExpected(Exception ex)
        {
            return ex is IOException
                || ex is UnauthorizedAccessException
                || ex is SecurityException
                || ex is ArgumentException
                || ex is NotSupportedException
                || ex is Win32Exception;
        }
    }
}
