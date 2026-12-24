using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Configuration;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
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
    /// クリップボードのファイル・フォルダ・URL を開くアプリケーションです。
    /// </summary>
    public class Program
    {
        private const string CopyDirectoryKey = "CopyDirectory";
        private const int MaxPathLengthInMessage = 300;

        /// <summary>
        /// クリップボードの内容を 1 回だけ開いて終了します。
        /// </summary>
        /// <returns>開いた場合は 0、開けなかった場合は 1。</returns>
        [STAThread]
        public static int Main()
        {
            string error;
            try
            {
                error = OpenClipboard();
            }
            catch (Exception ex)
            {
                if (!IsExpected(ex))
                {
                    throw;
                }

                error = ex.Message;
            }

            if (error == null)
            {
                return 0;
            }

            Application.EnableVisualStyles();
            MessageBox.Show(error, "ClipOpen", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 1;
        }

        /// <summary>
        /// クリップボードの内容を開き、開けなかった場合は理由を返します（開いた場合は null）。
        /// </summary>
        private static string OpenClipboard()
        {
            IList<string> paths;
            string text;
            if (!ClipboardUtility.TryGetFileDropList(out paths) || !ClipboardUtility.TryGetText(out text))
            {
                return "クリップボードを読み取れませんでした。";
            }

            // 複数ある場合は先頭の 1 つだけを開く
            return paths.Count > 0 ? OpenPath(paths[0]) : OpenText(GetFirstLine(text));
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

        private static string OpenText(string text)
        {
            if (PathTypeUtility.IsUrl(text, Uri.UriSchemeHttp, Uri.UriSchemeHttps))
            {
                OpenUrl(text);
                return null;
            }

            // 相対パスはカレント ディレクトリによって指すものが変わるので、パスとして扱わない
            if (text.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || !Path.IsPathRooted(text))
            {
                return "クリップボードに、開けるファイル・フォルダ・URL がありません。";
            }

            return OpenPath(text);
        }

        private static string OpenPath(string path)
        {
            if (Directory.Exists(path))
            {
                ProcessUtility.OpenDirByExplorer(path);
                return null;
            }

            if (!File.Exists(path))
            {
                return "ファイルまたはフォルダが見つかりません。\n" + StringUtility.Truncate(path, MaxPathLengthInMessage);
            }

            return OpenFile(path);
        }

        private static string OpenFile(string path)
        {
            string setting = ConfigurationManager.AppSettings[CopyDirectoryKey];
            string copyDirectory = Environment.ExpandEnvironmentVariables(setting ?? string.Empty).Trim();
            if (!Path.IsPathRooted(copyDirectory))
            {
                return "ClipOpen.exe.config の " + CopyDirectoryKey + " に、コピー先のフォルダを絶対パスで指定してください。";
            }

            string copiedPath = Path.GetFullPath(Path.Combine(copyDirectory, Path.GetFileName(path)));
            if (string.Equals(Path.GetFullPath(path), copiedPath, StringComparison.OrdinalIgnoreCase))
            {
                return "コピー先のフォルダにあるファイルは、コピーして開けません。\n" + StringUtility.Truncate(path, MaxPathLengthInMessage);
            }

            Directory.CreateDirectory(copyDirectory);
            ProcessUtility.OpenFileWithCopy(path, copyDirectory);
            return null;
        }

        private static void OpenUrl(string url)
        {
            // ProcessUtility.OpenWebUrl は、エスケープされていない文字を含む URL では何もしない。
            // ブラウザーのアドレス バーと同じように開けるよう、エスケープした URL を渡す
            using (Process.Start(new Uri(url).AbsoluteUri))
            {
            }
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
}
