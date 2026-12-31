using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace CommonUtil.Tests
{
    public class ClipOpenPanelTests
    {
        private string root;
        private string file;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "ClipOpenPanelTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);

            // TEMP が短い形式（8.3 形式）の場合に、開くパスと比較できるようにする
            root = Path.GetFullPath(root);
            file = Path.Combine(root, "dummy file.txt");
            File.WriteAllText(file, "dummy");
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(root, true);
        }

        [Test]
        public void CanBeInherited()
        {
            Assert.IsInheritable(typeof(ClipOpenPanel));
            Assert.IsInheritable(typeof(ClipOpenTarget));
        }

        [Test]
        public void CopyDirectory_Null_BecomesEmpty()
        {
            using (var panel = new ClipOpenPanel())
            {
                Assert.AreEqual(string.Empty, panel.CopyDirectory);
                panel.CopyDirectory = root;
                Assert.AreEqual(root, panel.CopyDirectory);
                panel.CopyDirectory = null;
                Assert.AreEqual(string.Empty, panel.CopyDirectory);
            }
        }

        [TestCase(null, "")]
        [TestCase("", "")]
        [TestCase(" \r\n\"\"\n  abc  \r\ndef", "abc")]
        [TestCase("\r\n\"C:\\a b.txt\"\r\nC:\\c.txt", "C:\\a b.txt")]
        [TestCase("\"\"x\"\"", "\"x\"")]
        [TestCase("\"", "\"")]
        public void GetFirstLine_ReturnsFirstNonEmptyLine(string text, string expected)
        {
            Assert.AreEqual(expected, TestPanel.FirstLine(text));
        }

        [TestCase(null, false)]
        [TestCase("", false)]
        [TestCase("C:", false)]
        [TestCase("C:file.txt", false)]
        [TestCase("\\file.txt", false)]
        [TestCase("file.txt", false)]
        [TestCase("C:\\", true)]
        [TestCase("C:/file.txt", true)]
        [TestCase("\\\\server\\share", true)]
        public void IsAbsolutePath_ReturnsExpected(string path, bool expected)
        {
            Assert.AreEqual(expected, ClipOpenTarget.IsAbsolutePath(path));
        }

        [TestCase("http://example.com/a b", "http://example.com/a%20b")]
        [TestCase("HTTPS://example.com/", "https://example.com/")]
        public void Target_Load_WebUrl(string content, string expected)
        {
            var target = new ClipOpenTarget();
            target.Load(content, false);

            Assert.AreEqual(expected, target.Url.AbsoluteUri);
            Assert.AreEqual(null, target.FolderPath);
            Assert.AreEqual(null, target.FilePath);
        }

        [TestCase("")]
        [TestCase("hello <world>")]
        [TestCase("ftp://example.com/")]
        [TestCase("file:///C:/")]
        [TestCase("javascript:alert(1)")]
        [TestCase("\"https://example.com/\"")]
        [TestCase("C:\\missing_dummy_folder\\missing.txt")]
        public void Target_Load_NothingToOpen(string content)
        {
            var target = new ClipOpenTarget();
            target.Load(content, false);

            Assert.AreEqual(null, target.Url);
            Assert.AreEqual(null, target.FolderPath);
            Assert.AreEqual(null, target.FilePath);
        }

        [Test]
        public void Target_Load_UrlInFileDrop_IsNotUrl()
        {
            var target = new ClipOpenTarget();
            target.Load("http://example.com/", true);

            Assert.AreEqual(null, target.Url);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Target_Load_FileAndFolder_ReplacesPreviousResult(bool isFileDrop)
        {
            var target = new ClipOpenTarget();
            target.Load(file, isFileDrop);
            Assert.AreEqual(file, target.FilePath);
            Assert.AreEqual(root, target.FolderPath);

            target.Load(root, isFileDrop);
            Assert.AreEqual(null, target.FilePath);
            Assert.AreEqual(root, target.FolderPath);

            Assert.Throws<ArgumentNullException>(() => target.Load(null, isFileDrop));
        }

        [Test]
        public void OpenFile_CopiesAndOpensCopy()
        {
            string copyDirectory = Path.Combine(root, "copy");
            string copied = Path.Combine(copyDirectory, "dummy file.txt");
            using (var panel = new TestPanel { CopyDirectory = copyDirectory })
            {
                File.SetAttributes(file, FileAttributes.ReadOnly);
                try
                {
                    // 2 回目は前のコピーを上書きする
                    Assert.AreEqual(null, panel.CallOpenFile(file));
                    Assert.AreEqual(null, panel.CallOpenFile(file));
                }
                finally
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                }

                Assert.AreEqual("dummy", File.ReadAllText(copied));
                Assert.AreEqual((FileAttributes)0, File.GetAttributes(copied) & FileAttributes.ReadOnly);
                Assert.SequenceEqual(new[] { copied, copied }, panel.Started);

                // コピー先にあるファイルそのものは開けない
                Assert.IsTrue(panel.CallOpenFile(copied).Contains(copied));
                Assert.AreEqual(2, panel.Started.Count);
            }
        }

        [Test]
        public void OpenFile_InvalidSettingOrMissingFile_ReturnsReason()
        {
            using (var panel = new TestPanel())
            {
                Assert.IsTrue(panel.CallOpenFile(file).Contains("CopyDirectory"));
                panel.CopyDirectory = "relative";
                Assert.IsTrue(panel.CallOpenFile(file).Contains("CopyDirectory"));

                panel.CopyDirectory = Path.Combine(root, "copy");
                string missing = Path.Combine(root, "missing.txt");
                Assert.IsTrue(panel.CallOpenFile(missing).Contains(missing));
                Assert.IsFalse(Directory.Exists(panel.CopyDirectory));
                Assert.IsEmpty(panel.Started);
            }
        }

        [Test]
        public void OpenFolderAndUrl_StartsProcess()
        {
            using (var panel = new TestPanel())
            {
                Assert.AreEqual(null, panel.CallOpenFolder(root));
                Assert.AreEqual(null, panel.CallOpenUrl(new Uri("http://example.com/a b")));
                Assert.AreEqual(2, panel.Started.Count);
                Assert.IsTrue(panel.Started[0].EndsWith("EXPLORER.EXE|\"" + root + "\"", StringComparison.Ordinal));
                Assert.AreEqual("http://example.com/a%20b", panel.Started[1]);

                Assert.IsTrue(panel.CallOpenFolder(Path.Combine(root, "missing")).Contains("missing"));
                Assert.AreEqual(2, panel.Started.Count);
            }
        }

        [Test]
        public void Open_ShowsReasonAndExpectedException()
        {
            using (var panel = new TestPanel())
            {
                panel.CallOpen(() => null);
                panel.CallOpen(() => "reason");
                panel.CallOpen(() => { throw new Win32Exception(5, "denied"); });

                Assert.SequenceEqual(new[] { "reason", "denied" }, panel.Errors);
                Assert.Throws<InvalidOperationException>(() => panel.CallOpen(() => { throw new InvalidOperationException(); }));
                Assert.Throws<ArgumentNullException>(() => panel.CallOpen(null));
            }
        }

        [Test]
        public void Monitor_UpdatesButtonsAndContent()
        {
            using (var form = new Form { ShowInTaskbar = false })
            using (var panel = new TestPanel { Dock = DockStyle.Fill, Content = file })
            {
                form.Controls.Add(panel);
                form.Show();
                Assert.IsTrue(WaitUntil(() => panel.VisibleButtons == "FOLDER,FILE"), panel.VisibleButtons);
                Assert.AreEqual("dummy file.txt", panel.ContentText);

                panel.Content = root;
                Assert.IsTrue(WaitUntil(() => panel.VisibleButtons == "FOLDER"), panel.VisibleButtons);
                Assert.AreEqual(Path.GetFileName(root), panel.ContentText);

                panel.Content = "http://example.com/";
                Assert.IsTrue(WaitUntil(() => panel.VisibleButtons == "WEB"), panel.VisibleButtons);
                Assert.AreEqual("http://example.com/", panel.ContentText);

                // 派生クラスで追加したボタンと判定
                panel.Content = "#123";
                Assert.IsTrue(WaitUntil(() => panel.VisibleButtons == "ISSUE"), panel.VisibleButtons);
                Assert.AreEqual("#123", panel.ContentText);

                // 派生クラスの ConvertContent が null を返す場合は、空として扱う
                panel.Content = "null";
                Assert.IsTrue(WaitUntil(() => panel.VisibleButtons == string.Empty), panel.VisibleButtons);
                Assert.AreEqual(string.Empty, panel.ContentText);
            }
        }

        [Test]
        public void Monitor_StopsWhileHidden()
        {
            using (var form = new Form { ShowInTaskbar = false })
            using (var panel = new TestPanel { Content = "none" })
            {
                form.Controls.Add(panel);
                form.Show();
                Assert.IsTrue(WaitUntil(() => panel.ReadCount > 0));

                panel.Visible = false;
                int count = panel.ReadCount;
                WaitUntil(() => false, 1500);
                Assert.AreEqual(count, panel.ReadCount);

                panel.Visible = true;
                Assert.IsTrue(WaitUntil(() => panel.ReadCount > count));
            }
        }

        [Test]
        public void Monitor_LoadCompletedWhileHidden_KeepsContent()
        {
            using (var gate = new ManualResetEventSlim(true))
            using (var form = new Form { ShowInTaskbar = false })
            using (var panel = new TestPanel { Content = "#123", LoadGate = gate })
            {
                form.Controls.Add(panel);
                form.Show();
                Assert.IsTrue(WaitUntil(() => panel.ContentText == "#123"));

                // 判定の途中で非表示にし、非表示の間に判定を終わらせる
                gate.Reset();
                int count = panel.ReadCount;
                bool started = WaitUntil(() => panel.ReadCount > count);
                panel.Visible = false;
                gate.Set();
                Assert.IsTrue(started);
                WaitUntil(() => false, 500);

                panel.Visible = true;
                Assert.AreEqual("ISSUE", panel.VisibleButtons);
                Assert.AreEqual("#123", panel.ContentText);
            }
        }

        private static bool WaitUntil(Func<bool> condition, int milliseconds = 10000)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            while (stopwatch.ElapsedMilliseconds < milliseconds)
            {
                Application.DoEvents();
                if (condition())
                {
                    return true;
                }

                Thread.Sleep(10);
            }

            return false;
        }

        // 実際のクリップボードやアプリを使わないように、読み取りと起動を差し替える
        private class TestPanel : ClipOpenPanel
        {
            private readonly Button issueButton;

            public TestPanel()
            {
                Content = string.Empty;
                Started = new List<string>();
                Errors = new List<string>();
                issueButton = AddButton("ISSUE", delegate { });
            }

            public string Content { get; set; }

            public ManualResetEventSlim LoadGate { get; set; }

            public int ReadCount { get; private set; }

            public List<string> Started { get; private set; }

            public List<string> Errors { get; private set; }

            public string VisibleButtons
            {
                get
                {
                    var names = new List<string>();
                    foreach (Button button in new[] { WebButton, FolderButton, FileButton, issueButton })
                    {
                        if (button.Visible)
                        {
                            names.Add(button.Text);
                        }
                    }

                    return string.Join(",", names);
                }
            }

            public string ContentText
            {
                get
                {
                    foreach (Control control in Controls)
                    {
                        if (control is Label)
                        {
                            return control.Text;
                        }
                    }

                    return null;
                }
            }

            public static string FirstLine(string text)
            {
                return GetFirstLine(text);
            }

            public string CallOpenFile(string path)
            {
                return OpenFile(path);
            }

            public string CallOpenFolder(string path)
            {
                return OpenFolder(path);
            }

            public string CallOpenUrl(Uri url)
            {
                return OpenUrl(url);
            }

            public void CallOpen(Func<string> open)
            {
                Open(open);
            }

            protected override ClipOpenTarget CreateTarget()
            {
                return new TestTarget(LoadGate);
            }

            protected override void ShowTarget(ClipOpenTarget value)
            {
                base.ShowTarget(value);
                issueButton.Visible = ((TestTarget)value).IsIssue;
            }

            protected override bool TryReadClipboard(out string value, out bool fromFileDrop)
            {
                ReadCount++;
                value = Content;
                fromFileDrop = false;
                return true;
            }

            protected override string ConvertContent(string value, bool fromFileDrop)
            {
                return value == "null" ? null : value;
            }

            protected override void StartProcess(ProcessStartInfo startInfo)
            {
                Started.Add(startInfo.Arguments.Length == 0 ? startInfo.FileName : startInfo.FileName + "|" + startInfo.Arguments);
            }

            protected override void ShowError(string message)
            {
                Errors.Add(message);
            }
        }

        private class TestTarget : ClipOpenTarget
        {
            private readonly ManualResetEventSlim loadGate;

            public TestTarget(ManualResetEventSlim loadGate)
            {
                this.loadGate = loadGate;
            }

            public bool IsIssue { get; private set; }

            public override void Load(string content, bool isFileDrop)
            {
                if (loadGate != null)
                {
                    loadGate.Wait();
                }

                base.Load(content, isFileDrop);
                IsIssue = content.StartsWith("#", StringComparison.Ordinal);
            }
        }
    }
}
