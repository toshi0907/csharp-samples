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
    }
}
