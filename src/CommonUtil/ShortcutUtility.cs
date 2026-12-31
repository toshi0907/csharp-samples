// バージョン: 1.0.0（変更点は doc/src/ShortcutUtility/index.html の「更新履歴」を参照）

using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace CommonUtil
{
    /// <summary>
    /// ショートカット（.lnk）とインターネット ショートカット（.url）のリンク先を取得するメソッドを提供します。
    /// </summary>
    public class ShortcutUtility
    {
        /// <summary>
        /// ショートカットの読み取りに使う COM オブジェクトの ProgID です。
        /// </summary>
        protected const string ShellProgId = "WScript.Shell";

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

            try
            {
                return ReadTargetPath(Path.GetFullPath(shortcutPath));
            }
            catch (TargetInvocationException)
            {
                // COM のメソッドの中で失敗した場合（ショートカットを読み取れないなど）
                return null;
            }
            catch (COMException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>
        /// COM オブジェクトを使って、ショートカットのリンク先を読み取ります。
        /// </summary>
        /// <param name="fullPath">ショートカットの絶対パス。</param>
        /// <returns>リンク先。COM オブジェクトを使えない場合は null。</returns>
        protected static string ReadTargetPath(string fullPath)
        {
            Type type = Type.GetTypeFromProgID(ShellProgId);
            if (type == null)
            {
                return null;
            }

            object shell = null;
            object shortcut = null;
            try
            {
                shell = Activator.CreateInstance(type);

                // CreateShortcut は、既にあるショートカットの場合はその内容を読み込む（保存しない限りファイルは変わらない）
                shortcut = InvokeMember(shell, "CreateShortcut", BindingFlags.InvokeMethod, fullPath);
                return (string)InvokeMember(shortcut, "TargetPath", BindingFlags.GetProperty);
            }
            finally
            {
                ReleaseComObject(shortcut);
                ReleaseComObject(shell);
            }
        }

        /// <summary>
        /// COM オブジェクトのメソッドまたはプロパティを、名前を指定して呼び出します。
        /// </summary>
        /// <param name="target">COM オブジェクト。</param>
        /// <param name="name">メソッドまたはプロパティの名前。</param>
        /// <param name="flags">呼び出しの種類。</param>
        /// <param name="args">引数。</param>
        /// <returns>戻り値。</returns>
        protected static object InvokeMember(object target, string name, BindingFlags flags, params object[] args)
        {
            ThrowIfNull(target, "target");
            return target.GetType().InvokeMember(name, flags, null, target, args, CultureInfo.InvariantCulture);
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
    }
}
