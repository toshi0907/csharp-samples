// バージョン: 2.0.1（変更点は doc/src/PathTypeUtility/index.html の「更新履歴」を参照）

using System;
using System.IO;

namespace CommonUtil
{
    /// <summary>
    /// 文字列が URL・ファイル・フォルダのどれに当たるかを判定するメソッドを提供します。
    /// </summary>
    public class PathTypeUtility
    {
        /// <summary>
        /// 引数なしの <see cref="IsUrl(string)"/> で URL とみなすスキームです。
        /// </summary>
        private static readonly string[] DefaultUrlSchemes = new[] { "http", "https", "ftp" };

        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected PathTypeUtility()
        {
        }

        /// <summary>
        /// 文字列が URL・ファイル・フォルダのどれに当たるかを判定します。
        /// </summary>
        /// <param name="value">判定する文字列。</param>
        /// <returns>判定した種類。</returns>
        public static PathType GetPathType(string value)
        {
            if (IsUrl(value))
            {
                return PathType.Url;
            }

            if (IsDirectory(value))
            {
                return PathType.Directory;
            }

            if (IsFile(value))
            {
                return PathType.File;
            }

            return PathType.None;
        }

        /// <summary>
        /// 文字列が http・https・ftp の URL かどうかを判定します。
        /// </summary>
        /// <param name="value">判定する文字列。</param>
        /// <returns>URL の場合は true。</returns>
        public static bool IsUrl(string value)
        {
            return IsUrl(value, DefaultUrlSchemes);
        }

        /// <summary>
        /// 文字列が、指定したスキームのどれかを持つ URL かどうかを判定します。
        /// </summary>
        /// <param name="value">判定する文字列。</param>
        /// <param name="schemes">URL とみなすスキーム（例: "http"、"https"）。</param>
        /// <returns>URL の場合は true。</returns>
        public static bool IsUrl(string value, params string[] schemes)
        {
            ThrowIfNull(schemes, "schemes");

            string text = Normalize(value);
            if (text.Length == 0)
            {
                return false;
            }

            Uri uri;
            if (!Uri.TryCreate(text, UriKind.Absolute, out uri))
            {
                return false;
            }

            if (uri.IsFile || uri.IsUnc || string.IsNullOrEmpty(uri.Host))
            {
                return false;
            }

            foreach (string scheme in schemes)
            {
                if (string.Equals(uri.Scheme, scheme, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 文字列が、存在するファイルのパスかどうかを判定します。
        /// </summary>
        /// <param name="value">判定する文字列。</param>
        /// <returns>ファイルが存在する場合は true。</returns>
        public static bool IsFile(string value)
        {
            string text = Normalize(value);
            return text.Length != 0 && File.Exists(text);
        }

        /// <summary>
        /// 文字列が、存在するフォルダのパスかどうかを判定します。
        /// </summary>
        /// <param name="value">判定する文字列。</param>
        /// <returns>フォルダが存在する場合は true。</returns>
        public static bool IsDirectory(string value)
        {
            string text = Normalize(value);
            return text.Length != 0 && Directory.Exists(text);
        }

        /// <summary>
        /// 判定の前に、前後の空白と、前後を囲む二重引用符を取り除きます。
        /// </summary>
        /// <param name="value">判定する文字列。</param>
        /// <returns>取り除いた後の文字列。</returns>
        protected static string Normalize(string value)
        {
            if (value == null)
            {
                return string.Empty;
            }

            string text = value.Trim();
            if (text.Length >= 2 && text[0] == '"' && text[text.Length - 1] == '"')
            {
                text = text.Substring(1, text.Length - 2).Trim();
            }

            return text;
        }

        /// <summary>
        /// 値が null の場合に <see cref="ArgumentNullException"/> を投げます。
        /// </summary>
        private static void ThrowIfNull(object value, string paramName)
        {
            if (value == null)
            {
                throw new ArgumentNullException(paramName);
            }
        }
    }

    /// <summary>
    /// <see cref="PathTypeUtility.GetPathType(string)"/> で判定した文字列の種類を表します。
    /// </summary>
    public enum PathType
    {
        /// <summary>
        /// URL・ファイル・フォルダのどれにも当たらないことを表します（存在しないパスや空文字列など）。
        /// </summary>
        None = 0,

        /// <summary>
        /// URL（http、https、ftp）であることを表します。
        /// </summary>
        Url = 1,

        /// <summary>
        /// 存在するファイルであることを表します。
        /// </summary>
        File = 2,

        /// <summary>
        /// 存在するフォルダであることを表します。
        /// </summary>
        Directory = 3,
    }
}
