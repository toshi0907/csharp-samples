using System;
using NUnit.Framework;

namespace CSharpSamples.Tests
{
    [TestFixture]
    public class GuardTests
    {
        [Test]
        public void NotNull_Null_ThrowsWithParamName()
        {
            var ex = Assert.Throws<ArgumentNullException>(() => Guard.NotNull(null, "value"));
            Assert.AreEqual("value", ex.ParamName);
        }

        [Test]
        public void NotNull_NotNull_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => Guard.NotNull(new object(), "value"));
        }

        [Test]
        public void NotNullOrEmpty_Empty_ThrowsArgumentException()
        {
            var ex = Assert.Throws<ArgumentException>(() => Guard.NotNullOrEmpty("", "value"));
            Assert.AreEqual("value", ex.ParamName);
        }

        [Test]
        public void NotNullOrEmpty_Null_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => Guard.NotNullOrEmpty(null, "value"));
        }

        [Test]
        public void NotNullOrWhiteSpace_WhiteSpace_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => Guard.NotNullOrWhiteSpace(" \t", "value"));
        }

        [Test]
        public void NotNullOrWhiteSpace_Text_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => Guard.NotNullOrWhiteSpace(" a ", "value"));
        }

        [TestCase(0)]
        [TestCase(5)]
        [TestCase(10)]
        public void InRange_InsideRange_DoesNotThrow(int value)
        {
            Assert.DoesNotThrow(() => Guard.InRange(value, 0, 10, "value"));
        }

        [TestCase(-1)]
        [TestCase(11)]
        public void InRange_OutsideRange_Throws(int value)
        {
            var ex = Assert.Throws<ArgumentOutOfRangeException>(() => Guard.InRange(value, 0, 10, "value"));
            Assert.AreEqual("value", ex.ParamName);
        }
    }
}
