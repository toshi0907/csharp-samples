using System;

namespace CSharpSamples.Tests
{
    public class OutlookMailInfoTests
    {
        [Test]
        public void ToString_ReturnsReceivedTimeAndSubject()
        {
            var mail = new OutlookMailInfo();
            mail.Subject = "請求書";
            mail.ReceivedTime = new DateTime(2026, 12, 10, 9, 5, 0);
            Assert.AreEqual("2026/12/10 09:05 請求書", mail.ToString());
        }

        [Test]
        public void CanBeInherited()
        {
            Assert.IsInheritable(typeof(OutlookMailInfo));
        }

        [Test]
        public void DerivedClass_CanOverrideProperties()
        {
            OutlookMailInfo mail = new TrimmedSubjectMailInfo();
            mail.Subject = "  請求書  ";
            mail.ReceivedTime = new DateTime(2026, 12, 10, 9, 5, 0);
            Assert.AreEqual("請求書", mail.Subject);
            Assert.AreEqual("2026/12/10 09:05 請求書", mail.ToString());
        }

        /// <summary>件名の前後の空白を取り除く派生クラス。</summary>
        private sealed class TrimmedSubjectMailInfo : OutlookMailInfo
        {
            public override string Subject
            {
                get { return base.Subject; }
                set { base.Subject = value == null ? null : value.Trim(); }
            }
        }
    }
}
