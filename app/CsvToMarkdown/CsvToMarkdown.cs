using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using CommonUtil;

[assembly: AssemblyTitle("CsvToMarkdown")]
[assembly: AssemblyProduct("CsvToMarkdown")]
[assembly: ComVisible(false)]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace CsvToMarkdown
{
    /// <summary>
    /// CSV ファイルを Markdown の表に変換するコンソール アプリケーションです。
    /// </summary>
    public class Program
    {
        /// <summary>
        /// アプリケーションの入口です。
        /// </summary>
        /// <param name="args">入力ファイルと出力ファイル（省略可）のパス。</param>
        /// <returns>成功した場合は 0、変換に失敗した場合は 1、引数が正しくない場合は 2。</returns>
        public static int Main(string[] args)
        {
            if (args.Length < 1 || args.Length > 2 || args[0].Length == 0 || args[args.Length - 1].Length == 0)
            {
                Console.Error.WriteLine("使い方: CsvToMarkdown.exe <入力.csv> [出力.md]");
                return 2;
            }

            try
            {
                Run(args[0], args.Length == 2 ? args[1] : null);
                return 0;
            }
            catch (DecoderFallbackException)
            {
                Console.Error.WriteLine("エラー: 入力ファイルを UTF-8 として読み込めません。");
            }
            catch (Exception ex)
            {
                if (!IsExpected(ex))
                {
                    throw;
                }

                Console.Error.WriteLine("エラー: " + ex.Message);
            }

            return 1;
        }

        private static void Run(string inputPath, string outputPath)
        {
            if (outputPath != null && string.Equals(Path.GetFullPath(inputPath), Path.GetFullPath(outputPath), StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException("入力ファイルと同じファイルには出力できません。");
            }

            // 別の文字コードのファイルを文字化けしたまま変換しないよう、不正なバイト列は例外にする
            string csv = FileUtility.ReadAllTextShared(inputPath, new UTF8Encoding(false, true));
            string markdown = ToMarkdown(ReadRows(csv));
            if (outputPath == null)
            {
                Console.Out.Write(markdown);
            }
            else
            {
                FileUtility.WriteAllTextAtomic(outputPath, markdown, new UTF8Encoding(false));
            }
        }

        private static bool IsExpected(Exception ex)
        {
            return ex is IOException
                || ex is UnauthorizedAccessException
                || ex is FormatException
                || ex is ArgumentException
                || ex is NotSupportedException;
        }

        private static List<string[]> ReadRows(string csv)
        {
            var rows = new List<string[]>();
            string[] lines = StringUtility.SplitLines(csv);
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].Length == 0)
                {
                    continue;
                }

                try
                {
                    rows.Add(CsvUtility.ParseLine(lines[i]));
                }
                catch (FormatException ex)
                {
                    throw new FormatException((i + 1) + " 行目: " + ex.Message, ex);
                }
            }

            if (rows.Count == 0)
            {
                throw new FormatException("入力ファイルにデータがありません。");
            }

            return rows;
        }

        private static string ToMarkdown(List<string[]> rows)
        {
            int columnCount = 0;
            foreach (string[] row in rows)
            {
                columnCount = Math.Max(columnCount, row.Length);
            }

            var builder = new StringBuilder();
            AppendRow(builder, rows[0], columnCount);
            builder.Append('|');
            for (int i = 0; i < columnCount; i++)
            {
                builder.Append(" --- |");
            }

            builder.AppendLine();
            for (int i = 1; i < rows.Count; i++)
            {
                AppendRow(builder, rows[i], columnCount);
            }

            return builder.ToString();
        }

        private static void AppendRow(StringBuilder builder, string[] row, int columnCount)
        {
            builder.Append('|');
            for (int i = 0; i < columnCount; i++)
            {
                // 項目が足りない行は空のセルで補う
                string cell = i < row.Length ? row[i] : string.Empty;
                builder.Append(' ').Append(cell.Replace("\\", "\\\\").Replace("|", "\\|")).Append(" |");
            }

            builder.AppendLine();
        }
    }
}
