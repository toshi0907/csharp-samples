using System;
using System.Collections.Generic;
using System.Linq;

namespace CommonUtil.Tests
{
    public class CsvUtilityTests
    {
        [Test]
        public void ParseLine_SimpleFields()
        {
            Assert.SequenceEqual(new[] { "a", "b", "c" }, CsvUtility.ParseLine("a,b,c"));
        }

        [Test]
        public void ParseLine_QuotedFieldsWithCommaAndQuote()
        {
            Assert.SequenceEqual(
                new[] { "a,b", "say \"hi\"", "" },
                CsvUtility.ParseLine("\"a,b\",\"say \"\"hi\"\"\",\"\""));
        }

        [Test]
        public void ParseLine_EmptyFields()
        {
            Assert.SequenceEqual(new[] { "", "", "" }, CsvUtility.ParseLine(",,"));
        }

        [Test]
        public void ParseLine_EmptyLine_ReturnsOneEmptyField()
        {
            Assert.SequenceEqual(new[] { "" }, CsvUtility.ParseLine(""));
        }

        [Test]
        public void ParseLine_UnclosedQuote_Throws()
        {
            Assert.Throws<FormatException>(() => CsvUtility.ParseLine("\"abc"));
        }

        [Test]
        public void ParseLines_SkipsEmptyLinesAndKeepsLineNumbers()
        {
            CsvLine[] lines = CsvUtility.ParseLines("id,name\r\n\r\n1,\"a,b\"\n \r2\n").ToArray();
            Assert.SequenceEqual(new[] { 1, 3, 4, 5 }, lines.Select(line => line.LineNumber));
            Assert.SequenceEqual(new[] { "id", "name" }, lines[0].Fields);
            Assert.SequenceEqual(new[] { "1", "a,b" }, lines[1].Fields);
            Assert.SequenceEqual(new[] { " " }, lines[2].Fields);
            Assert.SequenceEqual(new[] { "2" }, lines[3].Fields);
        }

        [Test]
        public void ParseLines_SkipWhiteSpaceLines()
        {
            IEnumerable<CsvLine> lines = CsvUtility.ParseLines(" \n1\n\t\u3000\n\n2", true);
            Assert.SequenceEqual(new[] { 2, 5 }, lines.Select(line => line.LineNumber));
        }

        [Test]
        public void ParseLines_NoData_ReturnsEmpty()
        {
            Assert.IsEmpty(CsvUtility.ParseLines(string.Empty));
            Assert.IsEmpty(CsvUtility.ParseLines("\r\n\n"));
        }

        [Test]
        public void ParseLines_UnclosedQuote_ThrowsWithLineNumberAfterReturningPrecedingLines()
        {
            using (IEnumerator<CsvLine> lines = CsvUtility.ParseLines("a\n\n\"secret\nb").GetEnumerator())
            {
                Assert.IsTrue(lines.MoveNext());
                var ex = Assert.Throws<FormatException>(() => lines.MoveNext());
                Assert.AreEqual("3 行目: ダブルクォートが閉じられていません。", ex.Message);
            }
        }

        [Test]
        public void ParseLines_Null_ThrowsWithoutEnumeration()
        {
            Assert.Throws<ArgumentNullException>(() => CsvUtility.ParseLines(null));
            Assert.Throws<ArgumentNullException>(() => CsvUtility.ParseLines(null, true));
        }

        [Test]
        public void CsvLine_CanBeInherited()
        {
            Assert.IsInheritable(typeof(CsvLine));
            CsvLine line = new DerivedCsvLine(2, new[] { " a " });
            Assert.AreEqual(2, line.LineNumber);
            Assert.SequenceEqual(new[] { "a" }, line.Fields);
        }

        [Test]
        public void CsvLine_InvalidArguments_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new CsvLine(0, new string[0]));
            Assert.Throws<ArgumentNullException>(() => new CsvLine(1, null));
        }

        [Test]
        public void FormatLine_QuotesOnlyWhenNeeded()
        {
            Assert.AreEqual(
                "a,\"b,c\",\"d\"\"e\",,\"f\ng\"",
                CsvUtility.FormatLine(new[] { "a", "b,c", "d\"e", null, "f\ng" }));
        }

        [Test]
        public void FormatLine_ThenParseLine_RoundTrips()
        {
            var fields = new[] { "1", "東京, 日本", "\"引用\"", "" };
            Assert.SequenceEqual(fields, CsvUtility.ParseLine(CsvUtility.FormatLine(fields)));
        }

        [Test]
        public void CanBeInheritedButNotInstantiated()
        {
            // static class は継承できないため、protected コンストラクターを持つ通常のクラスにしている
            Assert.IsInheritable(typeof(CsvUtility));
            Assert.IsFalse(typeof(CsvUtility).IsAbstract);
            Assert.AreEqual(0, typeof(CsvUtility).GetConstructors().Length);
        }

        [Test]
        public void DerivedClass_CanCallBaseMethods()
        {
            Assert.AreEqual("a,\"b,c\"", DerivedCsvUtility.Normalize("a,\"b,c\""));
        }

        /// <summary>継承できることを確認するための派生クラス。</summary>
        private sealed class DerivedCsvLine : CsvLine
        {
            public DerivedCsvLine(int lineNumber, string[] fields)
                : base(lineNumber, fields)
            {
            }

            public override string[] Fields
            {
                get { return base.Fields.Select(field => field.Trim()).ToArray(); }
            }
        }

        /// <summary>継承できることを確認するための派生クラス。</summary>
        private sealed class DerivedCsvUtility : CsvUtility
        {
            public static string Normalize(string line)
            {
                return FormatLine(ParseLine(line));
            }
        }
    }
}
