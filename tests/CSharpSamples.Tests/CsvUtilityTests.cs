using System;

namespace CSharpSamples.Tests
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
        private sealed class DerivedCsvUtility : CsvUtility
        {
            public static string Normalize(string line)
            {
                return FormatLine(ParseLine(line));
            }
        }
    }
}
