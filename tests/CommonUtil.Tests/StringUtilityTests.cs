using System;
using System.Text;

namespace CommonUtil.Tests
{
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
            Assert.SequenceEqual(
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

        [TestCase("ＡＺａｚ０９", "AZaz09")]
        [TestCase("！～＼", "!~\\")]
        [TestCase("。「」、・￥", "｡｢｣､･\u00A5")]
        [TestCase("Ａ　Ｂ", "A B")]
        [TestCase("ガパヴヷヺアー゛゜", "ｶﾞﾊﾟｳﾞﾜﾞｦﾞｱｰﾞﾟ")]
        [TestCase("ひらがな漢字ヰヱヵヶヮヸ", "ひらがな漢字ヰヱヵヶヮヸ")]
        [TestCase("abc ｶﾞ", "abc ｶﾞ")]
        [TestCase("", "")]
        [TestCase(null, null)]
        public void ToHalfWidth_All(string value, string expected)
        {
            Assert.AreEqual(expected, StringUtility.ToHalfWidth(value));
        }

        [TestCase("AZaz09", "ＡＺａｚ０９")]
        [TestCase("!~\\", "！～＼")]
        [TestCase("｡｢｣､･\u00A5", "。「」、・￥")]
        [TestCase("A B", "Ａ　Ｂ")]
        [TestCase("ｶﾞﾊﾟｳﾞﾜﾞｦﾞｱｰ", "ガパヴヷヺアー")]
        [TestCase("ｱﾞｶﾟﾞﾞ", "ア゛カ゜゛゛")]
        [TestCase("ﾊ", "ハ")]
        [TestCase("ひらがな漢字\t\r\n\u007F", "ひらがな漢字\t\r\n\u007F")]
        [TestCase("Ａガ", "Ａガ")]
        [TestCase("", "")]
        [TestCase(null, null)]
        public void ToFullWidth_All(string value, string expected)
        {
            Assert.AreEqual(expected, StringUtility.ToFullWidth(value));
        }

        [TestCase(CharacterWidthTargets.None, "Ａ１！　ガ・")]
        [TestCase(CharacterWidthTargets.Alphanumeric, "A1！　ガ・")]
        [TestCase(CharacterWidthTargets.Symbol, "Ａ１!　ガ･")]
        [TestCase(CharacterWidthTargets.Space, "Ａ１！ ガ・")]
        [TestCase(CharacterWidthTargets.Katakana, "Ａ１！　ｶﾞ・")]
        [TestCase(CharacterWidthTargets.Alphanumeric | CharacterWidthTargets.Space, "A1！ ガ・")]
        public void ToHalfWidth_ConvertsOnlyTargets(CharacterWidthTargets targets, string expected)
        {
            Assert.AreEqual(expected, StringUtility.ToHalfWidth("Ａ１！　ガ・", targets));
        }

        [TestCase(CharacterWidthTargets.None, "A1! ｶﾞ･")]
        [TestCase(CharacterWidthTargets.Alphanumeric, "Ａ１! ｶﾞ･")]
        [TestCase(CharacterWidthTargets.Symbol, "A1！ ｶﾞ・")]
        [TestCase(CharacterWidthTargets.Space, "A1!　ｶﾞ･")]
        [TestCase(CharacterWidthTargets.Katakana, "A1! ガ･")]
        [TestCase(CharacterWidthTargets.Alphanumeric | CharacterWidthTargets.Space, "Ａ１!　ｶﾞ･")]
        public void ToFullWidth_ConvertsOnlyTargets(CharacterWidthTargets targets, string expected)
        {
            Assert.AreEqual(expected, StringUtility.ToFullWidth("A1! ｶﾞ･", targets));
        }

        [Test]
        public void Width_AllHalfWidthCharacters_RoundTrip()
        {
            StringBuilder builder = new StringBuilder();
            for (char c = ' '; c <= '~'; c++)
            {
                builder.Append(c);
            }

            for (char c = '\uFF61'; c <= '\uFF9F'; c++)
            {
                builder.Append(c);
            }

            builder.Append("\u00A2\u00A3\u00AC\u00AF\u00A6\u00A5\u20A9");
            string half = builder.ToString();
            string full = StringUtility.ToFullWidth(half);

            Assert.AreEqual(half.Length, full.Length);
            for (int i = 0; i < half.Length; i++)
            {
                Assert.AreNotEqual(half[i], full[i]);
            }

            Assert.AreEqual(half, StringUtility.ToHalfWidth(full));
        }

        [TestCase(-1)]
        [TestCase(16)]
        public void Width_UndefinedTargets_Throws(int targets)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => StringUtility.ToHalfWidth(null, (CharacterWidthTargets)targets));
            Assert.Throws<ArgumentOutOfRangeException>(() => StringUtility.ToFullWidth(null, (CharacterWidthTargets)targets));
        }

        [TestCase("a\\b/c:d*e?f\"g<h>i|j", "a_b_c_d_e_f_g_h_i_j")]
        [TestCase("a\0b\tc\r\n\u001Fd", "a_b_c___d")]
        [TestCase("報告書 2026.12.txt", "報告書 2026.12.txt")]
        [TestCase(" .a", " .a")]
        [TestCase("a.", "a_")]
        [TestCase("a. .", "a___")]
        [TestCase("..", "__")]
        [TestCase("CON", "_CON")]
        [TestCase("nul.txt", "_nul.txt")]
        [TestCase("Aux.tar.gz", "_Aux.tar.gz")]
        [TestCase("NUL .txt", "_NUL .txt")]
        [TestCase("COM1", "_COM1")]
        [TestCase("lpt9.log", "_lpt9.log")]
        [TestCase("COM\u00B9", "_COM\u00B9")]
        [TestCase("CONIN$", "_CONIN$")]
        [TestCase("CON.", "CON_")]
        [TestCase("COM0", "COM0")]
        [TestCase("CONSOLE", "CONSOLE")]
        [TestCase("a.CON", "a.CON")]
        [TestCase("", "")]
        [TestCase(null, null)]
        public void ReplaceInvalidFileNameChars_DefaultReplacement(string fileName, string expected)
        {
            Assert.AreEqual(expected, StringUtility.ReplaceInvalidFileNameChars(fileName));
        }

        [TestCase("a/b.", '-', "a-b-")]
        [TestCase("CON", '-', "-CON")]
        [TestCase("CO?", 'N', "NCON")]
        public void ReplaceInvalidFileNameChars_CustomReplacement(string fileName, char replacement, string expected)
        {
            Assert.AreEqual(expected, StringUtility.ReplaceInvalidFileNameChars(fileName, replacement));
        }

        [Test]
        public void ReplaceInvalidFileNameChars_AllInvalidChars_AreReplaced()
        {
            string invalid = new string(System.IO.Path.GetInvalidFileNameChars());
            Assert.AreEqual(new string('_', invalid.Length), StringUtility.ReplaceInvalidFileNameChars(invalid));
        }

        [TestCase('/')]
        [TestCase('\n')]
        [TestCase('.')]
        [TestCase(' ')]
        public void ReplaceInvalidFileNameChars_InvalidReplacement_Throws(char replacement)
        {
            Assert.Throws<ArgumentException>(() => StringUtility.ReplaceInvalidFileNameChars(null, replacement));
        }

        [Test]
        public void CanBeInheritedButNotInstantiated()
        {
            // static class は継承できないため、protected コンストラクターを持つ通常のクラスにしている
            Assert.IsInheritable(typeof(StringUtility));
            Assert.IsFalse(typeof(StringUtility).IsAbstract);
            Assert.AreEqual(0, typeof(StringUtility).GetConstructors().Length);
        }

        [TestCase("abcdef", 3, "abc")]
        [TestCase(null, 3, "")]
        public void DerivedClass_CanCallBaseMethods(string value, int length, string expected)
        {
            Assert.AreEqual(expected, DerivedStringUtility.LeftOrEmpty(value, length));
        }

        [Test]
        public void DerivedClass_CanUseProtectedHelpers()
        {
            Assert.AreEqual("ｶﾞ", DerivedStringUtility.HalfOf('ガ'));
            Assert.AreEqual('Ａ', DerivedStringUtility.FullOf('A'));
            Assert.AreEqual('ガ', DerivedStringUtility.Combine('ｶ', 'ﾞ'));
            Assert.AreEqual('\0', DerivedStringUtility.Combine('ｱ', 'ﾞ'));
            Assert.IsTrue(DerivedStringUtility.IsInvalidName("NUL"));
            Assert.IsTrue(DerivedStringUtility.IsInvalidName("a?"));
            Assert.IsTrue(DerivedStringUtility.IsInvalidName("a."));
            Assert.IsFalse(DerivedStringUtility.IsInvalidName("a.txt"));
        }

        /// <summary>継承できることを確認するための派生クラス。</summary>
        private sealed class DerivedStringUtility : StringUtility
        {
            public static string LeftOrEmpty(string value, int length)
            {
                return DefaultIfEmpty(Left(value, length), string.Empty);
            }

            public static string HalfOf(char c)
            {
                StringBuilder builder = new StringBuilder();
                AppendHalfWidth(builder, c, CharacterWidthTargets.All);
                return builder.ToString();
            }

            public static char FullOf(char c)
            {
                return ToFullWidthChar(c, GetHalfWidthCharType(c));
            }

            public static char Combine(char c, char mark)
            {
                char combined;
                return TryCombineHalfKatakana(c, mark, out combined) ? combined : '\0';
            }

            public static bool IsInvalidName(string fileName)
            {
                return IsReservedFileName(fileName)
                    || Array.Exists(fileName.ToCharArray(), IsInvalidFileNameChar)
                    || IsInvalidFileNameEnd(fileName[fileName.Length - 1]);
            }
        }
    }
}
