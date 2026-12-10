using System;
using System.Collections.Generic;
using System.Text;

namespace CSharpSamples
{
    /// <summary>
    /// CSV（RFC 4180 形式）の 1 行を分割、組み立てするメソッドを提供します。
    /// </summary>
    public class CsvUtility
    {
        private static readonly char[] CharsToQuote = { ',', '"', '\r', '\n' };

        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。このクラスは静的メソッドだけを持つため、インスタンスは作りません。
        /// </summary>
        protected CsvUtility()
        {
        }

        /// <summary>
        /// CSV の 1 行を項目に分割します。ダブルクォートで囲まれた項目と、その中の "" に対応します。
        /// 項目の中の改行（複数行にまたがる項目）には対応しません。
        /// </summary>
        /// <param name="line">CSV の 1 行。</param>
        /// <returns>項目の配列。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="line"/> が null の場合。</exception>
        /// <exception cref="FormatException">ダブルクォートが閉じられていない場合。</exception>
        public static string[] ParseLine(string line)
        {
            Guard.NotNull(line, "line");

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
        /// 項目をつないで CSV の 1 行を作ります。カンマ、ダブルクォート、改行を含む項目はダブルクォートで囲みます。
        /// </summary>
        /// <param name="fields">項目。null の項目は空文字列として扱います。</param>
        /// <returns>CSV の 1 行（改行は含みません）。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="fields"/> が null の場合。</exception>
        public static string FormatLine(IEnumerable<string> fields)
        {
            Guard.NotNull(fields, "fields");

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
        /// <param name="field">項目。null の場合は空文字列を返します。</param>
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
    }
}
