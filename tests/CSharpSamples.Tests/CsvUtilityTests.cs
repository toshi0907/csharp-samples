using System;
using NUnit.Framework;

namespace CSharpSamples.Tests
{
    [TestFixture]
    public class CsvUtilityTests
    {
        [Test]
        public void ParseLine_SimpleFields()
        {
            CollectionAssert.AreEqual(new[] { "a", "b", "c" }, CsvUtility.ParseLine("a,b,c"));
        }

        [Test]
        public void ParseLine_QuotedFieldsWithCommaAndQuote()
        {
            CollectionAssert.AreEqual(
                new[] { "a,b", "say \"hi\"", "" },
                CsvUtility.ParseLine("\"a,b\",\"say \"\"hi\"\"\",\"\""));
        }

        [Test]
        public void ParseLine_EmptyFields()
        {
            CollectionAssert.AreEqual(new[] { "", "", "" }, CsvUtility.ParseLine(",,"));
        }

        [Test]
        public void ParseLine_EmptyLine_ReturnsOneEmptyField()
        {
            CollectionAssert.AreEqual(new[] { "" }, CsvUtility.ParseLine(""));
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
            CollectionAssert.AreEqual(fields, CsvUtility.ParseLine(CsvUtility.FormatLine(fields)));
        }
    }
}
