// バージョン: 2.1.1（変更点は doc/src/StringUtility/index.html の「更新履歴」を参照）

using System;
using System.Text;

namespace CommonUtil
{
    /// <summary>
    /// 全角・半角の変換の対象にする文字の種類を表します。
    /// </summary>
    [Flags]
    public enum CharacterWidthTargets
    {
        /// <summary>
        /// 何も変換しません。
        /// </summary>
        None = 0,

        /// <summary>
        /// 英字と数字です。
        /// </summary>
        Alphanumeric = 1,

        /// <summary>
        /// 記号（句読点・かぎ括弧・中点を含む）です。
        /// </summary>
        Symbol = 2,

        /// <summary>
        /// 空白です。
        /// </summary>
        Space = 4,

        /// <summary>
        /// カタカナ（長音記号・濁点・半濁点を含む）です。
        /// </summary>
        Katakana = 8,

        /// <summary>
        /// すべての種類です。
        /// </summary>
        All = Alphanumeric | Symbol | Space | Katakana
    }

    /// <summary>
    /// 文字列を扱うメソッドを提供します。
    /// </summary>
    public class StringUtility
    {
        private const char HalfVoicedMark = '\uFF9E';
        private const char HalfSemiVoicedMark = '\uFF9F';

        // 全角と半角のコードの差が一定でない記号（同じ位置の文字が対応する）
        private const string HalfSymbols = "\uFF61\uFF62\uFF63\uFF64\uFF65\u00A2\u00A3\u00AC\u00AF\u00A6\u00A5\u20A9";
        private const string FullSymbols = "\u3002\u300C\u300D\u3001\u30FB\uFFE0\uFFE1\uFFE2\uFFE3\uFFE4\uFFE5\uFFE6";

        // 半角カタカナ U+FF66～U+FF9F に対応する全角の文字（コード順）
        private const char FirstHalfKatakana = '\uFF66';
        private const string FullKatakana = "ヲァィゥェォャュョッーアイウエオカキクケコサシスセソタチツテトナニヌネノハヒフヘホマミムメモヤユヨラリルレロワン゛゜";

        // 濁点・半濁点付きの文字と、付いていない文字（同じ位置の文字が対応する）
        private const string VoicedKatakana = "ガギグゲゴザジズゼゾダヂヅデドバビブベボヴヷヺ";
        private const string VoicedBaseKatakana = "カキクケコサシスセソタチツテトハヒフヘホウワヲ";
        private const string SemiVoicedKatakana = "パピプペポ";
        private const string SemiVoicedBaseKatakana = "ハヒフヘホ";

        private static readonly string[] LineSeparators = { "\r\n", "\r", "\n" };

        // ¹²³ の付いた名前も Windows では予約名として扱われる
        private static readonly string[] ReservedFileNames =
        {
            "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "COM\u00B9", "COM\u00B2", "COM\u00B3",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9", "LPT\u00B9", "LPT\u00B2", "LPT\u00B3"
        };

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
            ThrowIfOutOfRange(length, 0, int.MaxValue, "length");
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
            ThrowIfOutOfRange(length, 0, int.MaxValue, "length");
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
            ThrowIfNull(ellipsis, "ellipsis");
            ThrowIfOutOfRange(maxLength, ellipsis.Length, int.MaxValue, "maxLength");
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

        /// <summary>
        /// 全角の英数字・記号・空白・カタカナを半角に変換します。
        /// </summary>
        /// <param name="value">対象の文字列。</param>
        /// <returns>半角に変換した文字列。</returns>
        public static string ToHalfWidth(string value)
        {
            return ToHalfWidth(value, CharacterWidthTargets.All);
        }

        /// <summary>
        /// 指定した種類の全角の文字を半角に変換します。
        /// </summary>
        /// <param name="value">対象の文字列。</param>
        /// <param name="targets">変換する文字の種類。</param>
        /// <returns>半角に変換した文字列。</returns>
        public static string ToHalfWidth(string value, CharacterWidthTargets targets)
        {
            ThrowIfOutOfRange((int)targets, 0, (int)CharacterWidthTargets.All, "targets");
            if (string.IsNullOrEmpty(value))
            {
                return value;
            }

            StringBuilder builder = new StringBuilder(value.Length);
            foreach (char c in value)
            {
                AppendHalfWidth(builder, c, targets);
            }

            return builder.ToString();
        }

        /// <summary>
        /// 半角の英数字・記号・空白・カタカナを全角に変換します。
        /// </summary>
        /// <param name="value">対象の文字列。</param>
        /// <returns>全角に変換した文字列。</returns>
        public static string ToFullWidth(string value)
        {
            return ToFullWidth(value, CharacterWidthTargets.All);
        }

        /// <summary>
        /// 指定した種類の半角の文字を全角に変換します。
        /// </summary>
        /// <param name="value">対象の文字列。</param>
        /// <param name="targets">変換する文字の種類。</param>
        /// <returns>全角に変換した文字列。</returns>
        public static string ToFullWidth(string value, CharacterWidthTargets targets)
        {
            ThrowIfOutOfRange((int)targets, 0, (int)CharacterWidthTargets.All, "targets");
            if (string.IsNullOrEmpty(value))
            {
                return value;
            }

            StringBuilder builder = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char combined;
                if ((targets & CharacterWidthTargets.Katakana) != 0
                    && i + 1 < value.Length
                    && TryCombineHalfKatakana(value[i], value[i + 1], out combined))
                {
                    builder.Append(combined);
                    i++;
                }
                else
                {
                    builder.Append(ToFullWidthChar(value[i], targets));
                }
            }

            return builder.ToString();
        }

        /// <summary>
        /// ファイル名に使えない文字を「_」に置換します。
        /// </summary>
        /// <param name="fileName">対象のファイル名（フォルダのパスは含めない）。</param>
        /// <returns>ファイル名に使える文字列。</returns>
        public static string ReplaceInvalidFileNameChars(string fileName)
        {
            return ReplaceInvalidFileNameChars(fileName, '_');
        }

        /// <summary>
        /// ファイル名に使えない文字を指定した文字に置換します。
        /// </summary>
        /// <param name="fileName">対象のファイル名（フォルダのパスは含めない）。</param>
        /// <param name="replacement">置換後の文字。</param>
        /// <returns>ファイル名に使える文字列。</returns>
        public static string ReplaceInvalidFileNameChars(string fileName, char replacement)
        {
            if (IsInvalidFileNameChar(replacement) || IsInvalidFileNameEnd(replacement))
            {
                throw new ArgumentException("ファイル名に使えない文字、ピリオド、空白は指定できません。", "replacement");
            }

            if (string.IsNullOrEmpty(fileName))
            {
                return fileName;
            }

            StringBuilder builder = new StringBuilder(fileName);
            for (int i = 0; i < builder.Length; i++)
            {
                if (IsInvalidFileNameChar(builder[i]))
                {
                    builder[i] = replacement;
                }
            }

            for (int i = builder.Length - 1; i >= 0 && IsInvalidFileNameEnd(builder[i]); i--)
            {
                builder[i] = replacement;
            }

            // 置換した結果が予約名になることもあるため、最後に確認する
            string result = builder.ToString();
            return IsReservedFileName(result) ? replacement + result : result;
        }

        /// <summary>
        /// 1 文字を半角に変換して追加します。
        /// </summary>
        /// <param name="builder">追加先。</param>
        /// <param name="c">対象の文字。</param>
        /// <param name="targets">変換する文字の種類。</param>
        protected static void AppendHalfWidth(StringBuilder builder, char c, CharacterWidthTargets targets)
        {
            ThrowIfNull(builder, "builder");
            if ((targets & CharacterWidthTargets.Katakana) != 0)
            {
                int voiced = VoicedKatakana.IndexOf(c);
                int semiVoiced = SemiVoicedKatakana.IndexOf(c);
                char baseChar = voiced >= 0 ? VoicedBaseKatakana[voiced]
                    : semiVoiced >= 0 ? SemiVoicedBaseKatakana[semiVoiced]
                    : c;
                int index = FullKatakana.IndexOf(baseChar);
                if (index >= 0)
                {
                    builder.Append((char)(FirstHalfKatakana + index));
                    if (voiced >= 0)
                    {
                        builder.Append(HalfVoicedMark);
                    }
                    else if (semiVoiced >= 0)
                    {
                        builder.Append(HalfSemiVoicedMark);
                    }

                    return;
                }
            }

            char half = c;
            int symbol = FullSymbols.IndexOf(c);
            if (symbol >= 0)
            {
                half = HalfSymbols[symbol];
            }
            else if (c == '\u3000')
            {
                half = ' ';
            }
            else if (c >= '\uFF01' && c <= '\uFF5E')
            {
                half = (char)(c - '\uFF01' + '!');
            }

            builder.Append((GetHalfWidthCharType(half) & targets) != 0 ? half : c);
        }

        /// <summary>
        /// 1 文字を全角に変換します。
        /// </summary>
        /// <param name="c">対象の文字。</param>
        /// <param name="targets">変換する文字の種類。</param>
        /// <returns>全角の文字。変換の対象でない場合は <paramref name="c"/>。</returns>
        protected static char ToFullWidthChar(char c, CharacterWidthTargets targets)
        {
            CharacterWidthTargets type = GetHalfWidthCharType(c);
            if ((type & targets) == 0)
            {
                return c;
            }

            if (type == CharacterWidthTargets.Space)
            {
                return '\u3000';
            }

            if (type == CharacterWidthTargets.Katakana)
            {
                return FullKatakana[c - FirstHalfKatakana];
            }

            int symbol = HalfSymbols.IndexOf(c);
            return symbol >= 0 ? FullSymbols[symbol] : (char)(c - '!' + '\uFF01');
        }

        /// <summary>
        /// 半角カタカナと半角の濁点・半濁点を全角の 1 文字にまとめます。
        /// </summary>
        /// <param name="c">半角カタカナ。</param>
        /// <param name="mark">半角の濁点または半濁点。</param>
        /// <param name="combined">まとめた全角の文字。</param>
        /// <returns>まとめられた場合は true。</returns>
        protected static bool TryCombineHalfKatakana(char c, char mark, out char combined)
        {
            combined = '\0';
            if (GetHalfWidthCharType(c) != CharacterWidthTargets.Katakana
                || (mark != HalfVoicedMark && mark != HalfSemiVoicedMark))
            {
                return false;
            }

            char full = FullKatakana[c - FirstHalfKatakana];
            bool isVoiced = mark == HalfVoicedMark;
            int index = (isVoiced ? VoicedBaseKatakana : SemiVoicedBaseKatakana).IndexOf(full);
            if (index < 0)
            {
                return false;
            }

            combined = (isVoiced ? VoicedKatakana : SemiVoicedKatakana)[index];
            return true;
        }

        /// <summary>
        /// 半角の文字の種類を取得します。
        /// </summary>
        /// <param name="c">対象の文字。</param>
        /// <returns>文字の種類。全角に変換できる半角の文字でない場合は <see cref="CharacterWidthTargets.None"/>。</returns>
        protected static CharacterWidthTargets GetHalfWidthCharType(char c)
        {
            if (c == ' ')
            {
                return CharacterWidthTargets.Space;
            }

            if ((c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z'))
            {
                return CharacterWidthTargets.Alphanumeric;
            }

            if ((c >= '!' && c <= '~') || HalfSymbols.IndexOf(c) >= 0)
            {
                return CharacterWidthTargets.Symbol;
            }

            return c >= FirstHalfKatakana && c <= HalfSemiVoicedMark
                ? CharacterWidthTargets.Katakana
                : CharacterWidthTargets.None;
        }

        /// <summary>
        /// ファイル名に使えない文字かどうかを判定します。
        /// </summary>
        /// <param name="c">対象の文字。</param>
        /// <returns>使えない文字の場合は true。</returns>
        protected static bool IsInvalidFileNameChar(char c)
        {
            return c < ' ' || "\\/:*?\"<>|".IndexOf(c) >= 0;
        }

        /// <summary>
        /// Windows の予約名（拡張子付きを含む）かどうかを判定します。
        /// </summary>
        /// <param name="fileName">対象のファイル名。</param>
        /// <returns>予約名の場合は true。</returns>
        protected static bool IsReservedFileName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
            {
                return false;
            }

            // 「NUL.txt」や「NUL .txt」も予約名として扱われる
            string name = fileName.Split('.')[0].TrimEnd(' ');
            return Array.Exists(ReservedFileNames, r => string.Equals(r, name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// ファイル名の末尾に使えない文字（ピリオドと空白）かどうかを判定します。
        /// </summary>
        /// <param name="c">対象の文字。</param>
        /// <returns>末尾に使えない文字の場合は true。</returns>
        protected static bool IsInvalidFileNameEnd(char c)
        {
            return c == '.' || c == ' ';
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

        /// <summary>
        /// 値が範囲（両端を含む）の外の場合に <see cref="ArgumentOutOfRangeException"/> を投げます。
        /// </summary>
        private static void ThrowIfOutOfRange(int value, int min, int max, string paramName)
        {
            if (value < min || value > max)
            {
                throw new ArgumentOutOfRangeException(
                    paramName,
                    value,
                    string.Format("{0} 以上 {1} 以下の値を指定してください。", min, max));
            }
        }
    }
}
