using System;
using System.IO;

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

        [Test]
        public void CanBeInherited()
        {
            Assert.IsInheritable(typeof(OutlookClient));
        }

        [Test]
        public void ProtectedConstructor_NullArguments_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new DerivedOutlookClient(null, new object()));
            Assert.Throws<ArgumentNullException>(() => new DerivedOutlookClient(new object(), null));
        }

        [Test]
        public void DerivedClass_CanUseProtectedMembers()
        {
            var application = new object();
            var session = new object();
            using (var outlook = new DerivedOutlookClient(application, session))
            {
                Assert.AreEqual(application, outlook.GetApplication());
                Assert.AreEqual(session, outlook.GetSession());
            }
        }

        [Test]
        public void ToMailInfo_OverriddenCreateMailInfo_ReturnsDerivedInfoWithBaseValues()
        {
            var item = new FakeMailItem();
            using (var outlook = new DerivedOutlookClient(new object(), new object()))
            {
                OutlookMailInfo info = outlook.ConvertToMailInfo(item, "件名", @"\\user@example.com\受信トレイ", "store");

                var derived = info as DerivedMailInfo;
                Assert.IsTrue(derived != null, "派生クラスのメールの情報になっていません。");
                Assert.AreEqual("entry", derived.EntryId);
                Assert.AreEqual("store", derived.StoreId);
                Assert.AreEqual(@"\\user@example.com\受信トレイ", derived.FolderPath);
                Assert.AreEqual("件名", derived.Subject);
                Assert.AreEqual("差出人", derived.SenderName);
                Assert.AreEqual("sender@example.com", derived.SenderEmailAddress);
                Assert.AreEqual("宛先", derived.To);
                Assert.AreEqual(string.Empty, derived.Cc);
                Assert.AreEqual(new DateTime(2026, 12, 10, 9, 0, 0), derived.ReceivedTime);
                Assert.AreEqual("本文", derived.Body);
                Assert.AreEqual(2, derived.AttachmentCount);
                Assert.AreEqual("高", derived.Importance);
            }
        }

        [TestCase("a.txt", "a.txt")]
        [TestCase("a/b.txt", "a_b.txt")]
        [TestCase("", "attachment")]
        [TestCase(null, "attachment")]
        public void ToSafeFileName_ReplacesInvalidCharacters(string fileName, string expected)
        {
            using (var outlook = new DerivedOutlookClient(new object(), new object()))
            {
                Assert.AreEqual(expected, outlook.MakeSafeFileName(fileName));
            }
        }

        [Test]
        public void MakeUniquePath_ExistingFile_AppendsNumber()
        {
            string directory = Path.Combine(Path.GetTempPath(), "CSharpSamples.Tests." + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, "a.txt");
                using (var outlook = new DerivedOutlookClient(new object(), new object()))
                {
                    Assert.AreEqual(path, outlook.GetUniquePath(path));

                    File.WriteAllText(path, "1");
                    Assert.AreEqual(Path.Combine(directory, "a (2).txt"), outlook.GetUniquePath(path));

                    File.WriteAllText(Path.Combine(directory, "a (2).txt"), "2");
                    Assert.AreEqual(Path.Combine(directory, "a (3).txt"), outlook.GetUniquePath(path));
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        [Test]
        public void Dispose_CallsOverrideAndMarksDisposed()
        {
            var outlook = new DerivedOutlookClient(new object(), new object());

            outlook.Dispose();

            Assert.AreEqual(1, outlook.DisposeCount);
            Assert.IsTrue(outlook.IsDisposedForTest);
            Assert.Throws<ObjectDisposedException>(() => outlook.GetSession());
            Assert.Throws<ObjectDisposedException>(() => outlook.SearchBySubject("a"));
            Assert.DoesNotThrow(() => outlook.Dispose());
        }

        /// <summary>継承できることを確認するための派生クラス。</summary>
        private sealed class DerivedOutlookClient : OutlookClient
        {
            public DerivedOutlookClient(object application, object session)
                : base(application, session)
            {
            }

            public int DisposeCount { get; private set; }

            public bool IsDisposedForTest
            {
                get { return IsDisposed; }
            }

            public object GetApplication()
            {
                return Application;
            }

            public object GetSession()
            {
                return Session;
            }

            public OutlookMailInfo ConvertToMailInfo(object item, string subject, string folderPath, string storeId)
            {
                return ToMailInfo(item, subject, folderPath, storeId);
            }

            public string MakeSafeFileName(string fileName)
            {
                return ToSafeFileName(fileName);
            }

            public string GetUniquePath(string path)
            {
                return MakeUniquePath(path);
            }

            protected override OutlookMailInfo CreateMailInfo()
            {
                return new DerivedMailInfo();
            }

            protected override OutlookMailInfo ToMailInfo(object item, string subject, string folderPath, string storeId)
            {
                var info = (DerivedMailInfo)base.ToMailInfo(item, subject, folderPath, storeId);
                info.Importance = (string)GetProperty(item, "Importance");
                return info;
            }

            protected override void Dispose(bool disposing)
            {
                DisposeCount++;
                base.Dispose(disposing);
            }
        }

        /// <summary>項目を追加したメールの情報。</summary>
        private sealed class DerivedMailInfo : OutlookMailInfo
        {
            public string Importance { get; set; }
        }

        /// <summary>MailItem の代わりに使うオブジェクト。</summary>
        private sealed class FakeMailItem
        {
            public FakeMailItem()
            {
                Attachments = new FakeAttachments();
            }

            public string EntryID
            {
                get { return "entry"; }
            }

            public string SenderName
            {
                get { return "差出人"; }
            }

            public string SenderEmailAddress
            {
                get { return "sender@example.com"; }
            }

            public string SenderEmailType
            {
                get { return "SMTP"; }
            }

            public string To
            {
                get { return "宛先"; }
            }

            public string CC
            {
                get { return null; }
            }

            public DateTime ReceivedTime
            {
                get { return new DateTime(2026, 12, 10, 9, 0, 0); }
            }

            public string Body
            {
                get { return "本文"; }
            }

            public string Importance
            {
                get { return "高"; }
            }

            public FakeAttachments Attachments { get; private set; }
        }

        /// <summary>Attachments の代わりに使うオブジェクト。</summary>
        private sealed class FakeAttachments
        {
            public int Count
            {
                get { return 2; }
            }
        }
    }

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
