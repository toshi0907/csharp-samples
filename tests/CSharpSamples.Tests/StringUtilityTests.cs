using System;
using NUnit.Framework;

namespace CSharpSamples.Tests
{
    [TestFixture]
    public class StringUtilityTests
    {
        [TestCase("abcdef", 3, "abc")]
        [TestCase("ab", 3, "ab")]
        [TestCase("abc", 0, "")]
        [TestCase(null, 3, null)]
        public void Left_ReturnsLeadingCharacters(string value, int length, string expected)
        {
            Assert.AreEqual(expected, StringUtility.Left(value, length));
        }

        [TestCase("abcdef", 3, "def")]
        [TestCase("ab", 3, "ab")]
        [TestCase(null, 3, null)]
        public void Right_ReturnsTrailingCharacters(string value, int length, string expected)
        {
            Assert.AreEqual(expected, StringUtility.Right(value, length));
        }

        [Test]
        public void Left_NegativeLength_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => StringUtility.Left("abc", -1));
        }

        [TestCase("abcdef", 4, "abc…")]
        [TestCase("abcd", 4, "abcd")]
        [TestCase(null, 4, null)]
        public void Truncate_DefaultEllipsis(string value, int maxLength, string expected)
        {
            Assert.AreEqual(expected, StringUtility.Truncate(value, maxLength));
        }

        [Test]
        public void Truncate_CustomEllipsis_FitsWithinMaxLength()
        {
            Assert.AreEqual("ab...", StringUtility.Truncate("abcdefg", 5, "..."));
        }

        [Test]
        public void Truncate_MaxLengthShorterThanEllipsis_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => StringUtility.Truncate("abcdefg", 2, "..."));
        }

        [Test]
        public void SplitLines_MixedNewLines()
        {
            CollectionAssert.AreEqual(
                new[] { "a", "b", "c", "" },
                StringUtility.SplitLines("a\r\nb\rc\n"));
        }

        [TestCase(null)]
        [TestCase("")]
        public void SplitLines_Empty_ReturnsEmptyArray(string value)
        {
            Assert.IsEmpty(StringUtility.SplitLines(value));
        }

        [TestCase(null, "x")]
        [TestCase("", "x")]
        [TestCase("a", "a")]
        public void DefaultIfEmpty(string value, string expected)
        {
            Assert.AreEqual(expected, StringUtility.DefaultIfEmpty(value, "x"));
        }
    }
}
