using System;
using System.Collections.Generic;
using System.IO;

namespace CommonUtil.Tests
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
            string directory = Path.Combine(Path.GetTempPath(), "CommonUtil.Tests." + Guid.NewGuid().ToString("N"));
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

        [Test]
        public void FormatSubjectWithTime_ReturnsTimeAndSubject()
        {
            Assert.AreEqual(
                "2026/12/10 09:05:03 : 請求書",
                OutlookClient.FormatSubjectWithTime(new DateTime(2026, 12, 10, 9, 5, 3), "請求書"));
        }

        [Test]
        public void FormatSubjectWithTime_NullSubject_UsesEmpty()
        {
            Assert.AreEqual("2026/01/02 03:04:05 : ", OutlookClient.FormatSubjectWithTime(new DateTime(2026, 1, 2, 3, 4, 5), null));
        }

        [Test]
        public void SelectLatest_ReturnsNewestAndFirstOnTie()
        {
            var older = CreateInfo("古い", new DateTime(2026, 12, 1));
            var newest1 = CreateInfo("新しい1", new DateTime(2026, 12, 10));
            var newest2 = CreateInfo("新しい2", new DateTime(2026, 12, 10));
            using (var outlook = new DerivedOutlookClient(new object(), new object()))
            {
                Assert.AreEqual(newest1, outlook.PickLatest(new[] { older, null, newest1, newest2 }));
                Assert.AreEqual(null, outlook.PickLatest(new OutlookMailInfo[0]));
                Assert.Throws<ArgumentNullException>(() => outlook.PickLatest(null));
            }
        }

        [Test]
        public void FindLatestBySubject_InvalidArguments_Throws()
        {
            using (var outlook = new DerivedOutlookClient(new object(), new object()))
            {
                Assert.Throws<ArgumentNullException>(() => outlook.FindLatestBySubject(null));
                Assert.Throws<ArgumentException>(() => outlook.FindLatestBySubject(""));
                Assert.Throws<ArgumentNullException>(() => outlook.FindLatestBySubject("a", new string[] { null }));
                Assert.Throws<ArgumentException>(() => outlook.FindLatestBySubject("a", new[] { "" }));
            }
        }

        [Test]
        public void DisplayMail_InvalidArguments_Throws()
        {
            using (var outlook = new DerivedOutlookClient(new object(), new object()))
            {
                Assert.Throws<ArgumentNullException>(() => outlook.DisplayMail(null));
                Assert.Throws<ArgumentNullException>(() => outlook.DisplayMail(new OutlookMailInfo()));

                var noEntryId = new OutlookMailInfo();
                noEntryId.EntryId = string.Empty;
                Assert.Throws<ArgumentException>(() => outlook.DisplayMail(noEntryId));
            }
        }

        [Test]
        public void FindLatestBySubject_Default_SearchesInboxSentAndArchiveWithSubFolders()
        {
            var store = new FakeStore();
            store.Inbox.AddMail("請求書 1", new DateTime(2026, 12, 1));
            store.Inbox.AddMail("見積書", new DateTime(2026, 12, 20));
            store.Inbox.AddSubFolder("案件").AddMail("請求書 2", new DateTime(2026, 12, 5));
            store.SentItems.AddMail("RE: 請求書", new DateTime(2026, 12, 3));
            store.Root.AddSubFolder("アーカイブ").AddSubFolder("2026").AddMail("請求書 3", new DateTime(2026, 12, 8));
            store.Root.AddSubFolder("その他").AddMail("請求書 4", new DateTime(2026, 12, 30));

            using (var outlook = new DerivedOutlookClient(new object(), store.Session))
            {
                OutlookMailInfo latest = outlook.FindLatestBySubject("請求書");
                Assert.AreEqual("請求書 3", latest.Subject);
                Assert.AreEqual(@"\\user@example.com\アーカイブ\2026", latest.FolderPath);
            }
        }

        [Test]
        public void FindLatestBySubject_FolderPaths_SearchesOnlyGivenFolders()
        {
            var store = new FakeStore();
            store.Inbox.AddMail("請求書 1", new DateTime(2026, 12, 9));
            store.SentItems.AddMail("RE: 請求書", new DateTime(2026, 12, 3));
            store.Inbox.AddSubFolder("案件").AddMail("請求書 2", new DateTime(2026, 12, 5));

            using (var outlook = new DerivedOutlookClient(new object(), store.Session))
            {
                Assert.AreEqual("RE: 請求書", outlook.FindLatestBySubject("請求書", new[] { @"\\user@example.com\送信済みアイテム" }).Subject);
                Assert.AreEqual("請求書 2", outlook.FindLatestBySubject("請求書", new[] { "案件" }).Subject);
                Assert.AreEqual(null, outlook.FindLatestBySubject("請求書", new string[0]));
                Assert.Throws<ArgumentException>(() => outlook.FindLatestBySubject("請求書", new[] { "無いフォルダ" }));
            }
        }

        [Test]
        public void OpenLatestBySubject_DisplaysLatestMail()
        {
            var store = new FakeStore();
            store.Inbox.AddMail("請求書 1", new DateTime(2026, 12, 1));
            FakeMail latest = store.Inbox.AddMail("請求書 2", new DateTime(2026, 12, 2));

            using (var outlook = new DerivedOutlookClient(new object(), store.Session))
            {
                OutlookMailInfo shown = outlook.OpenLatestBySubject("請求書");
                Assert.AreEqual("請求書 2", shown.Subject);
                Assert.AreEqual(1, latest.DisplayCount);

                Assert.AreEqual(null, outlook.OpenLatestBySubject("見つからない件名"));
                Assert.AreEqual(1, latest.DisplayCount);
            }
        }

        [Test]
        public void GetInboxItemSubjects_ReturnsInboxMailsOnlyNewestFirst()
        {
            var store = new FakeStore();
            store.Inbox.AddMail("古い", new DateTime(2026, 12, 1, 8, 0, 0));
            store.Inbox.AddMail("新しい", new DateTime(2026, 12, 2, 9, 30, 15));
            store.Inbox.AddItem(new FakeMail("会議", new DateTime(2026, 12, 3), 53));
            store.Inbox.AddSubFolder("案件").AddMail("サブフォルダ", new DateTime(2026, 12, 4));

            using (var outlook = new DerivedOutlookClient(new object(), store.Session))
            {
                Assert.SequenceEqual(
                    new[] { "2026/12/02 09:30:15 : 新しい", "2026/12/01 08:00:00 : 古い" },
                    outlook.GetInboxItemSubjects());
            }
        }

        [Test]
        public void GetItemSubjects_IncludeSubFolders_ReturnsSubFolderMails()
        {
            var store = new FakeStore();
            store.Inbox.AddMail("受信トレイ", new DateTime(2026, 12, 1));
            FakeFolder project = store.Inbox.AddSubFolder("案件");
            project.AddMail("案件", new DateTime(2026, 12, 3));
            project.AddSubFolder("2026").AddMail("案件 2026", new DateTime(2026, 12, 2));

            using (var outlook = new DerivedOutlookClient(new object(), store.Session))
            {
                Assert.SequenceEqual(
                    new[] { "2026/12/03 00:00:00 : 案件", "2026/12/02 00:00:00 : 案件 2026", "2026/12/01 00:00:00 : 受信トレイ" },
                    outlook.GetItemSubjects(null, true));
                Assert.SequenceEqual(
                    new[] { "2026/12/03 00:00:00 : 案件" },
                    outlook.GetItemSubjects("案件", false));
            }
        }

        [Test]
        public void GetRootFolderNames_ReturnsChildrenOfMailboxRoot()
        {
            var store = new FakeStore();
            store.Root.AddSubFolder("アーカイブ");

            using (var outlook = new DerivedOutlookClient(new object(), store.Session))
            {
                Assert.SequenceEqual(new[] { "受信トレイ", "送信済みアイテム", "アーカイブ" }, outlook.GetRootFolderNames());
            }
        }

        [Test]
        public void NewMembers_AfterDispose_Throw()
        {
            var outlook = new DerivedOutlookClient(new object(), new object());
            outlook.Dispose();

            Assert.Throws<ObjectDisposedException>(() => outlook.FindLatestBySubject("a"));
            Assert.Throws<ObjectDisposedException>(() => outlook.OpenLatestBySubject("a"));
            Assert.Throws<ObjectDisposedException>(() => outlook.DisplayMail(CreateInfo("a", DateTime.Now)));
            Assert.Throws<ObjectDisposedException>(() => outlook.GetInboxItemSubjects());
            Assert.Throws<ObjectDisposedException>(() => outlook.GetRootFolderNames());
        }

        private static OutlookMailInfo CreateInfo(string subject, DateTime receivedTime)
        {
            var info = new OutlookMailInfo();
            info.EntryId = subject;
            info.Subject = subject;
            info.ReceivedTime = receivedTime;
            return info;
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

            public OutlookMailInfo PickLatest(IEnumerable<OutlookMailInfo> mails)
            {
                return SelectLatest(mails);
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
                if (item is FakeMailItem)
                {
                    info.Importance = (string)GetProperty(item, "Importance");
                }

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

        /// <summary>メールボックス（受信トレイと送信済みアイテムを持つルート フォルダ）と NameSpace の代わり。</summary>
        private sealed class FakeStore
        {
            public FakeStore()
            {
                Root = new FakeFolder("user@example.com", null);
                Inbox = Root.AddSubFolder("受信トレイ");
                SentItems = Root.AddSubFolder("送信済みアイテム");
                Session = new FakeSession(this);
            }

            public FakeFolder Root { get; private set; }

            public FakeFolder Inbox { get; private set; }

            public FakeFolder SentItems { get; private set; }

            public FakeSession Session { get; private set; }
        }

        /// <summary>MAPI の NameSpace の代わりに使うオブジェクト。</summary>
        private sealed class FakeSession
        {
            private readonly FakeStore store;

            public FakeSession(FakeStore store)
            {
                this.store = store;
            }

            public FakeFolders Folders
            {
                get { return new FakeFolders(new List<FakeFolder> { store.Root }); }
            }

            public FakeFolder GetDefaultFolder(int folderType)
            {
                if (folderType == 6)
                {
                    return store.Inbox;
                }

                if (folderType == 5)
                {
                    return store.SentItems;
                }

                throw new ArgumentOutOfRangeException("folderType");
            }

            public FakeMail GetItemFromID(string entryId, string storeId)
            {
                FakeMail mail = store.Root.FindMail(entryId);
                if (mail == null)
                {
                    throw new ArgumentException("メールが見つかりません。", "entryId");
                }

                return mail;
            }
        }

        /// <summary>Folder の代わりに使うオブジェクト。</summary>
        private sealed class FakeFolder
        {
            private readonly List<FakeMail> mails = new List<FakeMail>();
            private readonly List<FakeFolder> children = new List<FakeFolder>();

            public FakeFolder(string name, FakeFolder parent)
            {
                Name = name;
                Parent = parent;
            }

            public string Name { get; private set; }

            public FakeFolder Parent { get; private set; }

            public int DefaultItemType
            {
                get { return 0; }
            }

            public string FolderPath
            {
                get { return Parent == null ? @"\\" + Name : Parent.FolderPath + @"\" + Name; }
            }

            public string StoreID
            {
                get { return "store"; }
            }

            public FakeItems Items
            {
                get { return new FakeItems(mails); }
            }

            public FakeFolders Folders
            {
                get { return new FakeFolders(children); }
            }

            public FakeFolder AddSubFolder(string name)
            {
                var folder = new FakeFolder(name, this);
                children.Add(folder);
                return folder;
            }

            public FakeMail AddMail(string subject, DateTime receivedTime)
            {
                return AddItem(new FakeMail(subject, receivedTime, 43));
            }

            public FakeMail AddItem(FakeMail mail)
            {
                mails.Add(mail);
                return mail;
            }

            public FakeMail FindMail(string entryId)
            {
                foreach (FakeMail mail in mails)
                {
                    if (mail.EntryID == entryId)
                    {
                        return mail;
                    }
                }

                foreach (FakeFolder child in children)
                {
                    FakeMail found = child.FindMail(entryId);
                    if (found != null)
                    {
                        return found;
                    }
                }

                return null;
            }
        }

        /// <summary>Folders の代わりに使うオブジェクト。</summary>
        private sealed class FakeFolders
        {
            private readonly List<FakeFolder> folders;

            public FakeFolders(List<FakeFolder> folders)
            {
                this.folders = folders;
            }

            public int Count
            {
                get { return folders.Count; }
            }

            public FakeFolder Item(int index)
            {
                return folders[index - 1];
            }
        }

        /// <summary>Items の代わりに使うオブジェクト（Restrict は絞り込まず、件名の確認は OutlookClient に任せる）。</summary>
        private sealed class FakeItems
        {
            private readonly List<FakeMail> mails;

            public FakeItems(List<FakeMail> mails)
            {
                this.mails = new List<FakeMail>(mails);
            }

            public int Count
            {
                get { return mails.Count; }
            }

            public FakeMail Item(int index)
            {
                return mails[index - 1];
            }

            public FakeItems Restrict(string filter)
            {
                return new FakeItems(mails);
            }

            public void Sort(string property, bool descending)
            {
                mails.Sort((x, y) => descending ? y.ReceivedTime.CompareTo(x.ReceivedTime) : x.ReceivedTime.CompareTo(y.ReceivedTime));
            }
        }

        /// <summary>MailItem などのアイテムの代わりに使うオブジェクト。</summary>
        private sealed class FakeMail
        {
            public FakeMail(string subject, DateTime receivedTime, int itemClass)
            {
                Subject = subject;
                ReceivedTime = receivedTime;
                Class = itemClass;
                EntryID = Guid.NewGuid().ToString("N");
                Attachments = new FakeAttachments();
            }

            public string Subject { get; private set; }

            public DateTime ReceivedTime { get; private set; }

            public int Class { get; private set; }

            public string EntryID { get; private set; }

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

            public string Body
            {
                get { return "本文"; }
            }

            public FakeAttachments Attachments { get; private set; }

            public int DisplayCount { get; private set; }

            public void Display()
            {
                DisplayCount++;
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
