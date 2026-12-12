using System;
using System.IO;

namespace CSharpSamples
{
    /// <summary>
    /// 文字列が URL・ファイル・フォルダのどれに当たるかを判定するメソッドを提供します。
    /// </summary>
    /// <remarks>
    /// <para>ファイルとフォルダは、実際に存在するかどうかで判定します。存在しないパスはファイルともフォルダとも判定しません。</para>
    /// <para>相対パスはカレント ディレクトリを基準に、UNC パス（<c>\\server\share\...</c>）はそのまま判定します。</para>
    /// <para>前後の空白と、前後を囲む二重引用符（エクスプローラーの「パスのコピー」で付くもの）は取り除いてから判定します。</para>
    /// <para>null・空文字列・パスとして使えない文字を含む文字列では例外を投げず、該当しない（false、<see cref="PathType.None"/>）として扱います。</para>
    /// </remarks>
    public class PathTypeUtility
    {
        /// <summary>
        /// 引数なしの <see cref="IsUrl(string)"/> で URL とみなすスキームです。
        /// </summary>
        private static readonly string[] DefaultUrlSchemes = new[] { "http", "https", "ftp" };

        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。このクラスは静的メソッドだけを持つため、インスタンスは作りません。
        /// </summary>
        protected PathTypeUtility()
        {
        }

        /// <summary>
        /// 文字列が URL・ファイル・フォルダのどれに当たるかを判定します。
        /// URL、フォルダ、ファイルの順に判定し、最初に当てはまったものを返します。
        /// </summary>
        /// <param name="value">判定する文字列。</param>
        /// <returns>判定した種類。どれにも当たらない場合は <see cref="PathType.None"/>。</returns>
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
        /// スキームとホスト名を持つ絶対 URL だけを URL とみなします（相対 URL や <c>file://</c> は URL とみなしません）。
        /// </summary>
        /// <param name="value">判定する文字列。</param>
        /// <returns>URL の場合は true。</returns>
        public static bool IsUrl(string value)
        {
            return IsUrl(value, DefaultUrlSchemes);
        }

        /// <summary>
        /// 文字列が、指定したスキームのどれかを持つ URL かどうかを判定します。
        /// スキームとホスト名を持つ絶対 URL だけを URL とみなします。スキームの大文字・小文字は区別しません。
        /// </summary>
        /// <param name="value">判定する文字列。</param>
        /// <param name="schemes">URL とみなすスキーム（例: "http"、"https"）。</param>
        /// <returns>URL の場合は true。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="schemes"/> が null の場合。</exception>
        public static bool IsUrl(string value, params string[] schemes)
        {
            Guard.NotNull(schemes, "schemes");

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
        /// <returns>ファイルが存在する場合は true。フォルダの場合や、存在しない場合は false。</returns>
        public static bool IsFile(string value)
        {
            string text = Normalize(value);
            return text.Length != 0 && File.Exists(text);
        }

        /// <summary>
        /// 文字列が、存在するフォルダのパスかどうかを判定します。
        /// </summary>
        /// <param name="value">判定する文字列。</param>
        /// <returns>フォルダが存在する場合は true。ファイルの場合や、存在しない場合は false。</returns>
        public static bool IsDirectory(string value)
        {
            string text = Normalize(value);
            return text.Length != 0 && Directory.Exists(text);
        }

        /// <summary>
        /// 判定の前に、前後の空白と、前後を囲む二重引用符を取り除きます。
        /// </summary>
        /// <param name="value">判定する文字列。</param>
        /// <returns>取り除いた後の文字列。<paramref name="value"/> が null の場合は空文字列。</returns>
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
    }
}
