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
    }
}
