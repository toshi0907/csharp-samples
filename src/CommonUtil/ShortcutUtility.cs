// バージョン: 1.0.0（変更点は doc/src/ShortcutUtility/index.html の「更新履歴」を参照）

using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace CommonUtil
{
    /// <summary>
    /// ショートカット（.lnk）とインターネット ショートカット（.url）のリンク先を取得するメソッドを提供します。
    /// </summary>
    public class ShortcutUtility
    {
        private const int MaxTargetLength = 32768;

        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected ShortcutUtility()
        {
        }

        /// <summary>
        /// パスの拡張子が、ショートカット（.lnk・.url）のものかどうかを判定します。
        /// </summary>
        /// <param name="path">ファイルのパスまたは名前。</param>
        /// <returns>ショートカットの拡張子の場合は true。</returns>
        public static bool IsShortcut(string path)
        {
            return path != null
                && (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".url", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// ショートカットのリンク先のパスまたは URL を取得します。
        /// </summary>
        /// <param name="shortcutPath">ショートカットのパス。</param>
        /// <returns>リンク先（パスで表せない場合は空文字列）。ショートカットではない場合や、読み取れない場合は null。</returns>
        public static string GetTargetPath(string shortcutPath)
        {
            ThrowIfNullOrEmpty(shortcutPath, "shortcutPath");
            if (!IsShortcut(shortcutPath) || !File.Exists(shortcutPath))
            {
                return null;
            }

            string fullPath = Path.GetFullPath(shortcutPath);
            try
            {
                return fullPath.EndsWith(".url", StringComparison.OrdinalIgnoreCase) ? ReadUrlTarget(fullPath) : ReadLinkTarget(fullPath);
            }
            catch (COMException)
            {
                return null;
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
            catch (ArgumentException)
            {
                // 内容が正しくない場合のエラー（E_INVALIDARG）
                return null;
            }
        }

        /// <summary>
        /// ショートカット（.lnk）のリンク先のパスを読み取ります。
        /// </summary>
        /// <param name="fullPath">ショートカットの絶対パス。</param>
        /// <returns>リンク先のパス。パスで表せない場合は空文字列。</returns>
        protected static string ReadLinkTarget(string fullPath)
        {
            object link = LoadShortcut(NativeMethods.ShellLinkClsid, fullPath);
            try
            {
                var path = new StringBuilder(MaxTargetLength);
                ((NativeMethods.IShellLinkW)link).GetPath(path, path.Capacity, IntPtr.Zero, 0);
                return path.ToString();
            }
            finally
            {
                ReleaseComObject(link);
            }
        }

        /// <summary>
        /// インターネット ショートカット（.url）の URL を読み取ります。
        /// </summary>
        /// <param name="fullPath">ショートカットの絶対パス。</param>
        /// <returns>URL。含まれていない場合は空文字列。</returns>
        protected static string ReadUrlTarget(string fullPath)
        {
            object link = LoadShortcut(NativeMethods.InternetShortcutClsid, fullPath);
            try
            {
                string url;
                ((NativeMethods.IUniformResourceLocatorW)link).GetURL(out url);
                return url ?? string.Empty;
            }
            finally
            {
                ReleaseComObject(link);
            }
        }

        private static object LoadShortcut(Guid clsid, string fullPath)
        {
            object link = Activator.CreateInstance(Type.GetTypeFromCLSID(clsid));
            try
            {
                // 0 は STGM_READ（読み取り専用）
                ((IPersistFile)link).Load(fullPath, 0);
                return link;
            }
            catch
            {
                ReleaseComObject(link);
                throw;
            }
        }

        /// <summary>
        /// COM オブジェクトを解放します。
        /// </summary>
        /// <param name="comObject">解放するオブジェクト。</param>
        protected static void ReleaseComObject(object comObject)
        {
            if (comObject != null && Marshal.IsComObject(comObject))
            {
                Marshal.ReleaseComObject(comObject);
            }
        }

        private static void ThrowIfNull(object value, string paramName)
        {
            if (value == null)
            {
                throw new ArgumentNullException(paramName);
            }
        }

        private static void ThrowIfNullOrEmpty(string value, string paramName)
        {
            ThrowIfNull(value, paramName);
            if (value.Length == 0)
            {
                throw new ArgumentException("空文字列は指定できません。", paramName);
            }
        }

        /// <summary>
        /// Windows のシェルの COM インターフェイスの宣言です（使うメソッドまでを、定義の順に並べる）。
        /// </summary>
        private class NativeMethods
        {
            public static readonly Guid ShellLinkClsid = new Guid("00021401-0000-0000-C000-000000000046");
            public static readonly Guid InternetShortcutClsid = new Guid("FBF23B40-E3F0-101B-8488-00AA003E56F8");

            [ComImport]
            [Guid("000214F9-0000-0000-C000-000000000046")]
            [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            public interface IShellLinkW
            {
                void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);
            }

            [ComImport]
            [Guid("CABB0DA0-DA57-11CF-9974-0020AFD79762")]
            [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            public interface IUniformResourceLocatorW
            {
                void SetURL([MarshalAs(UnmanagedType.LPWStr)] string pcszURL, uint dwInFlags);

                void GetURL([MarshalAs(UnmanagedType.LPWStr)] out string ppszURL);
            }
        }
    }
}
