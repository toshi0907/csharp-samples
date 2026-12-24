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
        private const string ReadErrorMessage = "クリップボードを読み取れませんでした。";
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
            if (!ClipboardUtility.TryGetFileDropList(out paths))
            {
                return ReadErrorMessage;
            }

            // 複数ある場合は先頭の 1 つだけを開く
            if (paths.Count > 0)
            {
                return OpenPath(paths[0]);
            }

            string text;
            return ClipboardUtility.TryGetText(out text) ? OpenText(GetFirstLine(text)) : ReadErrorMessage;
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
            // IsUrl は二重引用符を取り除いて判定するので、そのままでも URL として解析できることを確認する
            Uri uri;
            if (PathTypeUtility.IsUrl(text, Uri.UriSchemeHttp, Uri.UriSchemeHttps) && Uri.TryCreate(text, UriKind.Absolute, out uri))
            {
                FileOpener.OpenUrl(uri);
                return null;
            }

            if (text.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || !IsAbsolutePath(text))
            {
                return "クリップボードに、開けるファイル・フォルダ・URL がありません。";
            }

            return OpenPath(text);
        }

        /// <summary>
        /// カレント ディレクトリやカレント ドライブによって指すものが変わらないパスかどうかを判定します。
        /// </summary>
        private static bool IsAbsolutePath(string path)
        {
            // Path.IsPathRooted は "C:file" や "\\file" でも true になるので使わない
            return path.Length >= 3
                && ((path[1] == ':' && IsSeparator(path[2])) || (IsSeparator(path[0]) && IsSeparator(path[1])));
        }

        private static bool IsSeparator(char value)
        {
            return value == Path.DirectorySeparatorChar || value == Path.AltDirectorySeparatorChar;
        }

        private static string OpenPath(string path)
        {
            if (Directory.Exists(path))
            {
                ProcessUtility.OpenDirByExplorer(path);
                return null;
            }

            return File.Exists(path) ? OpenFile(path) : CreateNotFoundMessage(path);
        }

        private static string CreateNotFoundMessage(string path)
        {
            return "ファイルまたはフォルダが見つかりません。\n" + StringUtility.Truncate(path, MaxPathLengthInMessage);
        }

        private static string OpenFile(string path)
        {
            string setting = ConfigurationManager.AppSettings[CopyDirectoryKey];
            string copyDirectory = Environment.ExpandEnvironmentVariables(setting ?? string.Empty).Trim();
            if (!IsAbsolutePath(copyDirectory))
            {
                return "ClipOpen.exe.config の " + CopyDirectoryKey + " に、コピー先のフォルダを絶対パスで指定してください。";
            }

            string copiedPath = Path.GetFullPath(Path.Combine(copyDirectory, Path.GetFileName(path)));
            if (string.Equals(Path.GetFullPath(path), copiedPath, StringComparison.OrdinalIgnoreCase))
            {
                return "コピー先のフォルダにあるファイルは、コピーして開けません。\n" + StringUtility.Truncate(path, MaxPathLengthInMessage);
            }

            Directory.CreateDirectory(copyDirectory);
            return FileOpener.TryOpenCopy(path, copyDirectory) ? null : CreateNotFoundMessage(path);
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
