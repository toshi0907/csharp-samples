// バージョン: 2.1.0（変更点は doc/src/CsvUtility/index.html の「更新履歴」を参照）

using System;
using System.Collections.Generic;
using System.Text;

namespace CommonUtil
{
    /// <summary>
    /// CSV（RFC 4180 形式）を行ごとに分割、組み立てするメソッドを提供します。
    /// </summary>
    public class CsvUtility
    {
        private static readonly char[] CharsToQuote = { ',', '"', '\r', '\n' };
        private static readonly string[] LineSeparators = { "\r\n", "\n", "\r" };

        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected CsvUtility()
        {
        }

        /// <summary>
        /// CSV の 1 行を項目に分割します。
        /// </summary>
        /// <param name="line">CSV の 1 行。</param>
        /// <returns>項目の配列。</returns>
        public static string[] ParseLine(string line)
        {
            ThrowIfNull(line, "line");

            var fields = new List<string>();
            var field = new StringBuilder();
            bool inQuotes = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (inQuotes)
                {
                    if (c != '"')
                    {
                        field.Append(c);
                    }
                    else if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else if (c == ',')
                {
                    fields.Add(field.ToString());
                    field.Clear();
                }
                else if (c == '"' && field.Length == 0)
                {
                    inQuotes = true;
                }
                else
                {
                    field.Append(c);
                }
            }

            if (inQuotes)
            {
                throw new FormatException("ダブルクォートが閉じられていません。");
            }

            fields.Add(field.ToString());
            return fields.ToArray();
        }

        /// <summary>
        /// CSV のテキスト全体を、空の行を読み飛ばしながら 1 行ずつ項目に分割します。
        /// </summary>
        /// <param name="text">CSV のテキスト。</param>
        /// <returns>行番号と項目の一覧（列挙したときに分割する）。</returns>
        public static IEnumerable<CsvLine> ParseLines(string text)
        {
            return ParseLines(text, false);
        }

        /// <summary>
        /// 空白だけの行も読み飛ばすかどうかを指定して、CSV のテキスト全体を 1 行ずつ項目に分割します。
        /// </summary>
        /// <param name="text">CSV のテキスト。</param>
        /// <param name="skipWhiteSpaceLines">空の行に加えて、空白だけの行も読み飛ばす場合は true。</param>
        /// <returns>行番号と項目の一覧（列挙したときに分割する）。</returns>
        public static IEnumerable<CsvLine> ParseLines(string text, bool skipWhiteSpaceLines)
        {
            // 引数の誤りを列挙したときではなく呼び出したときに知らせるため、列挙の処理は分ける
            ThrowIfNull(text, "text");
            return EnumerateLines(text, skipWhiteSpaceLines);
        }

        /// <summary>
        /// 項目をつないで CSV の 1 行を作ります。
        /// </summary>
        /// <param name="fields">項目。</param>
        /// <returns>CSV の 1 行（改行は含みません）。</returns>
        public static string FormatLine(IEnumerable<string> fields)
        {
            ThrowIfNull(fields, "fields");

            var line = new StringBuilder();
            bool first = true;
            foreach (string field in fields)
            {
                if (!first)
                {
                    line.Append(',');
                }

                line.Append(Escape(field));
                first = false;
            }

            return line.ToString();
        }

        /// <summary>
        /// 必要な場合に項目をダブルクォートで囲み、中のダブルクォートを "" にします。
        /// </summary>
        /// <param name="field">項目。</param>
        /// <returns>CSV に書き込める形の項目。</returns>
        public static string Escape(string field)
        {
            if (string.IsNullOrEmpty(field))
            {
                return string.Empty;
            }

            if (field.IndexOfAny(CharsToQuote) < 0)
            {
                return field;
            }

            return "\"" + field.Replace("\"", "\"\"") + "\"";
        }

        /// <summary>
        /// 列挙に合わせて 1 行ずつ分割します。
        /// </summary>
        private static IEnumerable<CsvLine> EnumerateLines(string text, bool skipWhiteSpaceLines)
        {
            string[] lines = text.Split(LineSeparators, StringSplitOptions.None);
            for (int i = 0; i < lines.Length; i++)
            {
                if (skipWhiteSpaceLines ? string.IsNullOrWhiteSpace(lines[i]) : lines[i].Length == 0)
                {
                    continue;
                }

                string[] fields;
                try
                {
                    fields = ParseLine(lines[i]);
                }
                catch (FormatException ex)
                {
                    throw new FormatException((i + 1) + " 行目: " + ex.Message, ex);
                }

                yield return new CsvLine(i + 1, fields);
            }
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
    /// CSV のテキストの 1 行分の行番号と項目を表します。
    /// </summary>
    public class CsvLine
    {
        private readonly int lineNumber;
        private readonly string[] fields;

        /// <summary>
        /// 行番号と項目を指定して作成します。
        /// </summary>
        /// <param name="lineNumber">1 から始まる行番号。</param>
        /// <param name="fields">項目。</param>
        public CsvLine(int lineNumber, string[] fields)
        {
            ThrowIfOutOfRange(lineNumber, 1, int.MaxValue, "lineNumber");
            ThrowIfNull(fields, "fields");
            this.lineNumber = lineNumber;
            this.fields = fields;
        }

        /// <summary>
        /// 1 から始まる行番号（読み飛ばした行も数える）を取得します。
        /// </summary>
        public virtual int LineNumber
        {
            get { return lineNumber; }
        }

        /// <summary>
        /// 項目の配列を取得します。
        /// </summary>
        public virtual string[] Fields
        {
            get { return fields; }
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
        /// 整数が範囲外の場合に <see cref="ArgumentOutOfRangeException"/> を投げます。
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
