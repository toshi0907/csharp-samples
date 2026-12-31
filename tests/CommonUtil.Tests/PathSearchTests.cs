using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace CommonUtil.Tests
{
    /// <summary>
    /// 検索処理を確認する（読み取れないフォルダとジャンクションは scripts/Test-PathFinder.ps1 で確認する）。
    /// </summary>
    public class PathSearchTests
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
            Directory.Delete(workDirectory, true);
        }

        [Test]
        public void Run_ReturnsMatchesSortedByDirectoryAndName()
        {
            CreateFile(@"b\REPORT.txt");
            CreateFile(@"a\report2.txt");
            CreateFile(@"a\report1.txt");
            CreateFile(@"a\other.txt");
            CreateFile(@"my report\x.txt");

            var search = new PathSearch(new[] { workDirectory }, "report");
            List<PathEntry> found = search.Run();

            Assert.SequenceEqual(
                new[] { "my report", @"a\report1.txt", @"a\report2.txt", @"b\REPORT.txt" },
                ToRelative(found));
            Assert.SequenceEqual(new[] { true, false, false, false }, found.Select(entry => entry.IsDirectory));
            Assert.AreEqual(8L, search.ScannedCount);
            Assert.AreEqual(0, search.FailedCount);
            Assert.AreEqual(0, search.GetRootErrors().Count);
            Assert.IsFalse(search.IsCancelled);
        }

        [Test]
        public void Run_OverlappingFolders_ReturnsEachEntryOnce()
        {
            CreateFile(@"a\sub\x.txt");
            var folders = new[] { workDirectory, "\"" + Path.Combine(workDirectory, "a") + "\"", workDirectory + @"\A\", workDirectory.Replace('\\', '/'), null, " " };
            Assert.AreEqual(1, new PathSearch(folders, "x.txt").Run().Count);
        }

        [Test]
        public void Run_MissingFolder_ReportsRootErrorAndContinues()
        {
            CreateFile("x.txt");
            string missing = Path.Combine(workDirectory, "missing");
            var search = new PathSearch(new[] { missing, workDirectory }, "x.txt");
            Assert.AreEqual(1, search.Run().Count);
            Assert.AreEqual(1, search.GetRootErrors().Count);
            Assert.IsTrue(search.GetRootErrors()[0].StartsWith(missing + ": ", StringComparison.Ordinal));
            Assert.AreEqual(0, search.FailedCount);
        }

        [Test]
        public void Run_PathLongerThan260_IsFound()
        {
            string path = @"\\?\" + workDirectory;
            var created = new Stack<string>();
            try
            {
                for (int i = 0; i < 6; i++)
                {
                    path += "\\" + new string('d', 60);
                    Assert.IsTrue(CreateDirectory(path, IntPtr.Zero));
                    created.Push(path);
                }

                path += "\\longtarget";
                Assert.IsTrue(CreateDirectory(path, IntPtr.Zero));
                created.Push(path);

                List<PathEntry> found = new PathSearch(new[] { workDirectory }, "longtarget").Run();
                Assert.AreEqual(1, found.Count);
                Assert.AreEqual(path.Substring(4), found[0].FullPath);
            }
            finally
            {
                // TearDown の Directory.Delete は長いパスを削除できない
                foreach (string directory in created)
                {
                    RemoveDirectory(directory);
                }
            }
        }

        [Test]
        public void Run_Twice_Throws()
        {
            var search = new PathSearch(new[] { workDirectory }, "a");
            search.Run();
            Assert.Throws<InvalidOperationException>(() => search.Run());
        }

        [Test]
        public void Cancel_BeforeRun_ReturnsNothing()
        {
            CreateFile("x.txt");
            var search = new PathSearch(new[] { workDirectory }, "*");
            search.Cancel();
            Assert.AreEqual(0, search.Run().Count);
            Assert.IsTrue(search.IsCancelled);
        }

        [Test]
        public void CopyNewResults_AddsOnlyNewResults()
        {
            CreateFile("a1.txt");
            CreateFile("a2.txt");
            var search = new PathSearch(new[] { workDirectory }, "a");
            var copied = new List<PathEntry>();
            search.CopyNewResults(copied);
            Assert.AreEqual(0, copied.Count);
            search.Run();
            search.CopyNewResults(copied);
            search.CopyNewResults(copied);
            Assert.AreEqual(2, copied.Count);
            Assert.Throws<ArgumentNullException>(() => search.CopyNewResults(null));
        }

        [Test]
        public void Constructor_InvalidFolder_ThrowsWithoutPathInMessage()
        {
            foreach (string path in new[] { @"secret\folder", @"\secret", "C:secret" })
            {
                var ex = Assert.Throws<PathSearchFolderException>(() => new PathSearch(new[] { " \"" + path + "\" " }, "a"));
                Assert.AreEqual("フォルダは絶対パスで指定してください。", ex.Message);
                Assert.AreEqual(path, ex.FolderPath);
                Assert.IsFalse(ex.ToString().Contains("secret"));
            }
        }

        [Test]
        public void Constructor_InvalidArguments_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new PathSearch(null, "a"));
            Assert.AreEqual("フォルダを指定してください。", Assert.Throws<ArgumentException>(() => new PathSearch(new[] { null, " " }, " ")).Message);
            foreach (string text in new[] { null, string.Empty, " \u3000" })
            {
                Assert.AreEqual("検索文字列を入力してください。", Assert.Throws<ArgumentException>(() => new PathSearch(new[] { workDirectory }, text)).Message);
            }
        }

        [TestCase(@"C:", @"C:\")]
        [TestCase(@"C:\", @"C:\")]
        [TestCase(@"C:/a/b/", @"C:\a\b")]
        [TestCase(@"C:\a\..\b\", @"C:\b")]
        [TestCase(@"\\server\share\", @"\\server\share")]
        public void NormalizeRoot_ReturnsAbsolutePath(string folderPath, string expected)
        {
            Assert.AreEqual(expected, DerivedPathSearch.CallNormalizeRoot(folderPath));
        }

        [TestCase("report", "My REPORT.txt", true)]
        [TestCase("report 2024", "2024report.txt", true)]
        [TestCase("report\u30002024", "report.txt", false)]
        [TestCase("*.xls", "a.XLS", true)]
        [TestCase("*.xls", "a.xlsx", false)]
        [TestCase("a?c*", "abc", true)]
        [TestCase("a?c", "ac", false)]
        [TestCase("*a*b", "xaab", true)]
        [TestCase("rep*.??? o", "REPORT.txt", true)]
        public void NameMatcher_IsMatch(string searchText, string name, bool expected)
        {
            Assert.AreEqual(expected, new NameMatcher(searchText).IsMatch(name));
        }

        [Test]
        public void NameMatcher_InvalidArguments_Throws()
        {
            Assert.Throws<ArgumentException>(() => new NameMatcher(null));
            Assert.Throws<ArgumentNullException>(() => new NameMatcher("a").IsMatch(null));
        }

        [Test]
        public void PathEntry_FullPathAndCompare()
        {
            var root = new PathEntry(@"C:\", "b.txt", false);
            var child = new PathEntry(@"C:\dir", "a.txt", false);
            Assert.AreEqual(@"C:\b.txt", root.FullPath);
            Assert.AreEqual(@"C:\dir\a.txt", child.FullPath);
            Assert.IsTrue(PathEntry.Compare(root, child) < 0);
            Assert.AreEqual(0, PathEntry.Compare(root, new PathEntry(@"c:\", "B.TXT", false)));
            Assert.Throws<ArgumentNullException>(() => PathEntry.Compare(null, root));
            Assert.Throws<ArgumentNullException>(() => PathEntry.Combine(null, "a"));
            Assert.Throws<ArgumentNullException>(() => new PathEntry(null, "a", false));
            Assert.Throws<ArgumentException>(() => new PathEntry(@"C:\", string.Empty, false));
        }

        [Test]
        public void CanBeInherited()
        {
            Assert.IsInheritable(typeof(PathSearch));
            Assert.IsInheritable(typeof(PathEntry));
            Assert.IsInheritable(typeof(NameMatcher));
            Assert.IsInheritable(typeof(PathSearchFolderException));

            CreateFile(@"report\report.txt");
            Assert.SequenceEqual(new[] { @"report\report.txt" }, ToRelative(new DerivedPathSearch(workDirectory, "report").Run()));
        }

        [Test]
        public void IsMatch_Throws_RethrownByRun()
        {
            CreateFile("x.txt");
            var search = new DerivedPathSearch(workDirectory, "x") { Error = new NotSupportedException() };
            Assert.Throws<NotSupportedException>(() => search.Run());
        }

        private void CreateFile(string relativePath)
        {
            string path = Path.Combine(workDirectory, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "test");
        }

        private IEnumerable<string> ToRelative(IEnumerable<PathEntry> entries)
        {
            return entries.Select(entry => entry.FullPath.Substring(workDirectory.Length + 1)).ToArray();
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CreateDirectory(string path, IntPtr securityAttributes);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RemoveDirectory(string path);

        /// <summary>ファイルだけを結果に含める派生クラス。</summary>
        private sealed class DerivedPathSearch : PathSearch
        {
            public DerivedPathSearch(string folderPath, string searchText)
                : base(new[] { folderPath }, searchText)
            {
            }

            public Exception Error { get; set; }

            public static string CallNormalizeRoot(string folderPath)
            {
                return NormalizeRoot(folderPath);
            }

            protected override bool IsMatch(string directoryPath, string name, bool isDirectory)
            {
                if (Error != null)
                {
                    throw Error;
                }

                return !isDirectory && Matcher.IsMatch(name);
            }
        }
    }
}
