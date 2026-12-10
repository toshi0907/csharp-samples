using System;

namespace CSharpSamples.Tests
{
    // Outlook が必要な操作は CI で実行できないため、Outlook を起動せずに確認できる部分をテストする
    public class OutlookClientTests
    {
        [Test]
        public void BuildSubjectFilter_Contains_UsesLike()
        {
            Assert.AreEqual(
                "@SQL=\"urn:schemas:httpmail:subject\" LIKE '%請求書%'",
                OutlookClient.BuildSubjectFilter("請求書", false));
        }

        [Test]
        public void BuildSubjectFilter_Exact_UsesEquals()
        {
            Assert.AreEqual(
                "@SQL=\"urn:schemas:httpmail:subject\" = 'Re: 定例'",
                OutlookClient.BuildSubjectFilter("Re: 定例", true));
        }

        [Test]
        public void BuildSubjectFilter_SingleQuote_IsEscaped()
        {
            Assert.AreEqual(
                "@SQL=\"urn:schemas:httpmail:subject\" LIKE '%it''s%'",
                OutlookClient.BuildSubjectFilter("it's", false));
        }

        [Test]
        public void BuildSubjectFilter_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => OutlookClient.BuildSubjectFilter(null, false));
        }

        [Test]
        public void BuildSubjectFilter_Empty_Throws()
        {
            Assert.Throws<ArgumentException>(() => OutlookClient.BuildSubjectFilter("", false));
        }

        [TestCase("【至急】請求書の送付", "請求書", false, true)]
        [TestCase("RE: Invoice", "invoice", false, true)]
        [TestCase("見積書", "請求書", false, false)]
        [TestCase("請求書", "請求書", true, true)]
        [TestCase("INVOICE", "invoice", true, true)]
        [TestCase("RE: 請求書", "請求書", true, false)]
        [TestCase("100%達成", "%", false, true)]
        [TestCase("100達成", "%", false, false)]
        public void SubjectMatches_ReturnsExpected(string subject, string keyword, bool exactMatch, bool expected)
        {
            Assert.AreEqual(expected, OutlookClient.SubjectMatches(subject, keyword, exactMatch));
        }

        [Test]
        public void SubjectMatches_NullSubject_IsNotMatched()
        {
            Assert.IsFalse(OutlookClient.SubjectMatches(null, "a", false));
        }

        [Test]
        public void SubjectMatches_NullKeyword_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => OutlookClient.SubjectMatches("a", null, false));
        }

        [Test]
        public void SplitFolderPath_FullPath_SplitsNames()
        {
            Assert.SequenceEqual(
                new[] { "user@example.com", "受信トレイ", "案件" },
                OutlookClient.SplitFolderPath(@"\\user@example.com\受信トレイ\案件"));
        }

        [Test]
        public void SplitFolderPath_RelativePath_SplitsNames()
        {
            Assert.SequenceEqual(new[] { "案件", "2024" }, OutlookClient.SplitFolderPath(@"案件\2024\"));
        }

        [Test]
        public void SplitFolderPath_Empty_ReturnsEmpty()
        {
            Assert.IsEmpty(OutlookClient.SplitFolderPath(""));
        }

        [Test]
        public void SplitFolderPath_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => OutlookClient.SplitFolderPath(null));
        }
    }
}
