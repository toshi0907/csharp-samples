using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using CommonUtil;

[assembly: AssemblyTitle("ScreenViewer")]
[assembly: AssemblyProduct("ScreenViewer")]
[assembly: ComVisible(false)]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace ScreenViewer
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
    /// モニターの情報を一覧表示するウィンドウです。
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")]
    public class MainForm : Form
    {
        private static readonly string[] Headers = { "番号", "デバイス名", "プライマリ", "範囲", "作業領域", "色数 (bit)", "リフレッシュレート (Hz)" };
        private static readonly int[] ColumnWidths = { 50, 130, 80, 170, 170, 80, 150 };

        private readonly ListView screenList;
        private readonly Label statusLabel;

        /// <summary>
        /// ウィンドウを作成します。
        /// </summary>
        public MainForm()
        {
            screenList = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true
            };
            for (int i = 0; i < Headers.Length; i++)
            {
                screenList.Columns.Add(Headers[i], ColumnWidths[i]);
            }

            var refreshButton = new Button { Text = "更新", AutoSize = true };
            refreshButton.Click += (sender, e) => RefreshScreens();
            var copyButton = new Button { Text = "CSV でコピー", AutoSize = true };
            copyButton.Click += (sender, e) => CopyScreens();
            statusLabel = new Label { AutoSize = true, Anchor = AnchorStyles.Left };

            var buttonPanel = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(4) };
            buttonPanel.Controls.AddRange(new Control[] { refreshButton, copyButton, statusLabel });

            Text = "モニター情報";
            ClientSize = new Size(860, 240);
            StartPosition = FormStartPosition.CenterScreen;

            // Dock は後に追加したものから配置されるので、Fill のコントロールを先に追加する
            Controls.Add(screenList);
            Controls.Add(buttonPanel);
        }

        /// <summary>
        /// 最初の表示の前に、モニターの一覧を読み込みます。
        /// </summary>
        /// <param name="e">イベントのデータ。</param>
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            RefreshScreens();
        }

        private static string[] ToFields(ScreenInfo screen)
        {
            return new[]
            {
                screen.Index.ToString(CultureInfo.InvariantCulture),
                screen.DeviceName,
                screen.IsPrimary ? "はい" : "いいえ",
                FormatRectangle(screen.Bounds),
                FormatRectangle(screen.WorkingArea),
                screen.BitsPerPixel.ToString(CultureInfo.InvariantCulture),
                screen.RefreshRate.ToString(CultureInfo.InvariantCulture)
            };
        }

        private static string FormatRectangle(Rectangle value)
        {
            return string.Format(CultureInfo.InvariantCulture, "({0}, {1}) {2}x{3}", value.X, value.Y, value.Width, value.Height);
        }

        private void RefreshScreens()
        {
            IList<ScreenInfo> screens = ScreenUtility.GetScreens();
            screenList.BeginUpdate();
            screenList.Items.Clear();
            foreach (ScreenInfo screen in screens)
            {
                screenList.Items.Add(new ListViewItem(ToFields(screen)));
            }

            screenList.EndUpdate();
            statusLabel.Text = "モニター: " + screens.Count + " 台";
        }

        private void CopyScreens()
        {
            var csv = new StringBuilder();
            csv.AppendLine(CsvUtility.FormatLine(Headers));
            foreach (ListViewItem item in screenList.Items)
            {
                var fields = new List<string>();
                foreach (ListViewItem.ListViewSubItem subItem in item.SubItems)
                {
                    fields.Add(subItem.Text);
                }

                csv.AppendLine(CsvUtility.FormatLine(fields));
            }

            statusLabel.Text = ClipboardUtility.TrySetText(csv.ToString())
                ? "クリップボードにコピーしました。"
                : "クリップボードにコピーできませんでした。";
        }
    }
}
