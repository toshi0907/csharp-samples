using System;

namespace CSharpSamples
{
    /// <summary>
    /// 文字列を扱うメソッドを提供します。
    /// </summary>
    public class StringUtility
    {
        private static readonly string[] LineSeparators = { "\r\n", "\r", "\n" };

        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected StringUtility()
        {
        }

        /// <summary>
        /// 文字列の先頭から指定した文字数を取り出します。
        /// </summary>
        /// <param name="value">対象の文字列。</param>
        /// <param name="length">取り出す文字数。</param>
        /// <returns>先頭から <paramref name="length"/> 文字までの文字列。</returns>
        public static string Left(string value, int length)
        {
            Guard.InRange(length, 0, int.MaxValue, "length");
            if (value == null || value.Length <= length)
            {
                return value;
            }

            return value.Substring(0, length);
        }

        /// <summary>
        /// 文字列の末尾から指定した文字数を取り出します。
        /// </summary>
        /// <param name="value">対象の文字列。</param>
        /// <param name="length">取り出す文字数。</param>
        /// <returns>末尾から <paramref name="length"/> 文字までの文字列。</returns>
        public static string Right(string value, int length)
        {
            Guard.InRange(length, 0, int.MaxValue, "length");
            if (value == null || value.Length <= length)
            {
                return value;
            }

            return value.Substring(value.Length - length);
        }

        /// <summary>
        /// 文字列が指定した文字数を超える場合に切り詰め、末尾に省略記号を付けます。
        /// </summary>
        /// <param name="value">対象の文字列。</param>
        /// <param name="maxLength">結果の最大文字数。</param>
        /// <param name="ellipsis">末尾に付ける省略記号。</param>
        /// <returns>切り詰めた文字列。</returns>
        public static string Truncate(string value, int maxLength, string ellipsis)
        {
            Guard.NotNull(ellipsis, "ellipsis");
            Guard.InRange(maxLength, ellipsis.Length, int.MaxValue, "maxLength");
            if (value == null || value.Length <= maxLength)
            {
                return value;
            }

            return value.Substring(0, maxLength - ellipsis.Length) + ellipsis;
        }

        /// <summary>
        /// 文字列が指定した文字数を超える場合に切り詰め、末尾に「…」を付けます。
        /// </summary>
        /// <param name="value">対象の文字列。</param>
        /// <param name="maxLength">結果の最大文字数（1 以上）。</param>
        /// <returns>切り詰めた文字列。</returns>
        public static string Truncate(string value, int maxLength)
        {
            return Truncate(value, maxLength, "…");
        }

        /// <summary>
        /// 文字列を行に分割します。
        /// </summary>
        /// <param name="value">対象の文字列。</param>
        /// <returns>各行の配列。</returns>
        public static string[] SplitLines(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return new string[0];
            }

            return value.Split(LineSeparators, StringSplitOptions.None);
        }

        /// <summary>
        /// 文字列が null または空文字列の場合に、代わりの値を返します。
        /// </summary>
        /// <param name="value">対象の文字列。</param>
        /// <param name="defaultValue">代わりの値。</param>
        /// <returns><paramref name="value"/> が null または空文字列なら <paramref name="defaultValue"/>、それ以外は <paramref name="value"/>。</returns>
        public static string DefaultIfEmpty(string value, string defaultValue)
        {
            return string.IsNullOrEmpty(value) ? defaultValue : value;
        }
    }
}
