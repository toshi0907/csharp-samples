using System;
using System.ComponentModel;
using System.Configuration;
using System.Reflection;
using System.Runtime.InteropServices;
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
    /// ClipOpenPanel を表示するウィンドウです。
    /// </summary>
    [DesignerCategory("Code")]
    public class MainForm : Form
    {
        private const string CopyDirectoryKey = "CopyDirectory";

        /// <summary>
        /// ウィンドウを作成します。
        /// </summary>
        public MainForm()
        {
            var panel = new ClipOpenPanel { CopyDirectory = GetCopyDirectory() };

            Text = "ClipOpen";
            ClientSize = panel.Size;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            panel.Dock = DockStyle.Fill;
            Controls.Add(panel);
        }

        private static string GetCopyDirectory()
        {
            try
            {
                string setting = ConfigurationManager.AppSettings[CopyDirectoryKey];
                return Environment.ExpandEnvironmentVariables(setting ?? string.Empty).Trim();
            }
            catch (ConfigurationErrorsException)
            {
                // 未設定として扱い、FILE ボタンを押したときに ClipOpenPanel がメッセージを表示する
                return string.Empty;
            }
        }
    }
}
