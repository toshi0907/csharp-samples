using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace CommonUtil.Tests
{
    public class ShortcutUtilityTests
    {
        private string workDirectory;

        [SetUp]
        public void SetUp()
        {
            workDirectory = Path.Combine(Path.GetTempPath(), "CommonUtil.Tests." + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(workDirectory);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(workDirectory))
            {
                Directory.Delete(workDirectory, true);
            }
        }

        [TestCase("a.lnk", true)]
        [TestCase("C:\\dir\\A.LNK", true)]
        [TestCase("a.url", true)]
        [TestCase("a.Url", true)]
        [TestCase("a.txt", false)]
        [TestCase("a.lnk.txt", false)]
        [TestCase("lnk", false)]
        [TestCase("a<b>|.lnk", true)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void IsShortcut_ChecksExtension(string path, bool expected)
        {
            Assert.AreEqual(expected, ShortcutUtility.IsShortcut(path));
        }

        [Test]
        public void GetTargetPath_FileShortcut_ReturnsTarget()
        {
            string target = Path.Combine(workDirectory, "target file.txt");
            File.WriteAllText(target, "test");
            string shortcut = CreateShortcut("file.lnk", target);
            Assert.AreEqual(target, ShortcutUtility.GetTargetPath(shortcut), "リンク先が異なります。");
        }

        [Test]
        public void GetTargetPath_NonAsciiNames_ReturnsTarget()
        {
            // システムの文字コードで表せない文字があっても読み取れることを確認する
            string target = Path.Combine(workDirectory, "資料★é한\U0001F600.txt");
            File.WriteAllText(target, "test");
            Assert.AreEqual(target, ShortcutUtility.GetTargetPath(CreateShortcut("資料★é한 - ショートカット.lnk", target)));

            string url = Path.Combine(workDirectory, "サイト★é한.url");
            File.WriteAllText(url, "[InternetShortcut]\r\nURL=https://example.com/\r\n");
            Assert.AreEqual("https://example.com/", ShortcutUtility.GetTargetPath(url));
        }

        [Test]
        public void GetTargetPath_DirectoryShortcut_ReturnsTarget()
        {
            string target = Path.Combine(workDirectory, "folder");
            Directory.CreateDirectory(target);
            Assert.AreEqual(target, ShortcutUtility.GetTargetPath(CreateShortcut("FOLDER.LNK", target)));
        }

        [Test]
        public void GetTargetPath_MissingTarget_ReturnsPath()
        {
            string target = Path.Combine(workDirectory, "missing.xlsx");
            Assert.AreEqual(target, ShortcutUtility.GetTargetPath(CreateShortcut("missing.lnk", target)));
        }

        [Test]
        public void GetTargetPath_InternetShortcut_ReturnsUrl()
        {
            string shortcut = Path.Combine(workDirectory, "web.url");
            File.WriteAllText(shortcut, "[InternetShortcut]\r\nURL=https://example.com/path?q=1\r\n");
            Assert.AreEqual("https://example.com/path?q=1", ShortcutUtility.GetTargetPath(shortcut));
        }

        [Test]
        public void GetTargetPath_RelativePath_UsesCurrentDirectory()
        {
            string target = Path.Combine(workDirectory, "target.txt");
            CreateShortcut("relative.lnk", target);
            string original = Environment.CurrentDirectory;
            try
            {
                Environment.CurrentDirectory = workDirectory;
                Assert.AreEqual(target, ShortcutUtility.GetTargetPath("relative.lnk"));
            }
            finally
            {
                Environment.CurrentDirectory = original;
            }
        }

        [Test]
        public void GetTargetPath_DoesNotChangeShortcut()
        {
            string shortcut = CreateShortcut("keep.lnk", Path.Combine(workDirectory, "target.txt"));
            byte[] before = File.ReadAllBytes(shortcut);
            ShortcutUtility.GetTargetPath(shortcut);
            Assert.SequenceEqual(before, File.ReadAllBytes(shortcut));
        }

        [Test]
        public void GetTargetPath_BrokenShortcut_ReturnsNoTarget()
        {
            string shortcut = Path.Combine(workDirectory, "broken.lnk");
            File.WriteAllText(shortcut, "not a shortcut");
            Assert.IsTrue(string.IsNullOrEmpty(ShortcutUtility.GetTargetPath(shortcut)));
        }

        [Test]
        public void GetTargetPath_NotShortcutOrMissing_ReturnsNull()
        {
            string file = Path.Combine(workDirectory, "file.txt");
            File.WriteAllText(file, "test");
            Assert.AreEqual(null, ShortcutUtility.GetTargetPath(file));
            Assert.AreEqual(null, ShortcutUtility.GetTargetPath(Path.Combine(workDirectory, "missing.lnk")));
            Assert.AreEqual(null, ShortcutUtility.GetTargetPath("a<b>|.lnk"));
        }

        [Test]
        public void GetTargetPath_NullOrEmpty_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => ShortcutUtility.GetTargetPath(null));
            Assert.Throws<ArgumentException>(() => ShortcutUtility.GetTargetPath(string.Empty));
        }

        [Test]
        public void CanBeInheritedButNotInstantiated()
        {
            Assert.IsInheritable(typeof(ShortcutUtility));
            Assert.IsFalse(typeof(ShortcutUtility).IsAbstract);
            Assert.AreEqual(0, typeof(ShortcutUtility).GetConstructors().Length);
        }

        [Test]
        public void DerivedClass_CanCallProtectedMethods()
        {
            string target = Path.Combine(workDirectory, "target.txt");
            Assert.AreEqual(target, DerivedShortcutUtility.CallReadLinkTarget(CreateShortcut("derived.lnk", target)));

            string url = Path.Combine(workDirectory, "derived.url");
            File.WriteAllText(url, "[InternetShortcut]\r\nURL=https://example.com/\r\n");
            Assert.AreEqual("https://example.com/", DerivedShortcutUtility.CallReadUrlTarget(url));
        }

        private string CreateShortcut(string name, string target)
        {
            string path = Path.Combine(workDirectory, name);
            DerivedShortcutUtility.Create(path, target);
            return path;
        }

        /// <summary>継承できることを確認するための派生クラス（テスト用のショートカットの作成にも使う）。</summary>
        private sealed class DerivedShortcutUtility : ShortcutUtility
        {
            public static string CallReadLinkTarget(string path)
            {
                return ReadLinkTarget(path);
            }

            public static string CallReadUrlTarget(string path)
            {
                return ReadUrlTarget(path);
            }

            public static void Create(string path, string target)
            {
                object link = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046")));
                try
                {
                    ((IShellLinkW)link).SetPath(target);
                    ((IPersistFile)link).Save(path, true);
                }
                finally
                {
                    ReleaseComObject(link);
                }
            }
        }

        /// <summary>ショートカットを作るための COM インターフェイス（SetPath より前のメソッドは、順番を合わせるための宣言）。</summary>
        [ComImport]
        [Guid("000214F9-0000-0000-C000-000000000046")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellLinkW
        {
            void GetPath();

            void GetIDList();

            void SetIDList();

            void GetDescription();

            void SetDescription();

            void GetWorkingDirectory();

            void SetWorkingDirectory();

            void GetArguments();

            void SetArguments();

            void GetHotkey();

            void SetHotkey();

            void GetShowCmd();

            void SetShowCmd();

            void GetIconLocation();

            void SetIconLocation();

            void SetRelativePath();

            void Resolve();

            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
        }
    }
}
