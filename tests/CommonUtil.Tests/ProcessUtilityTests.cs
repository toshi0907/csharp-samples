using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace CommonUtil.Tests
{
    /// <summary>
    /// 画面が開かない範囲（パスの解決、コピー、起動情報、何もしない場合、起動の失敗）を確認する。
    /// </summary>
    public class ProcessUtilityTests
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
        public void FindDirectory_ReturnsDirectoryOrParentOfFile()
        {
            string file = CreateFile("a.txt", "a");
            Assert.AreEqual(workDirectory, DerivedProcessUtility.CallFindDirectory(workDirectory));
            Assert.AreEqual(workDirectory, DerivedProcessUtility.CallFindDirectory(file));
        }

        [Test]
        public void FindDirectory_FileNameOnly_ReturnsCurrentDirectory()
        {
            CreateFile("a.txt", "a");
            string original = Directory.GetCurrentDirectory();
            Directory.SetCurrentDirectory(workDirectory);
            try
            {
                Assert.AreEqual(Directory.GetCurrentDirectory(), DerivedProcessUtility.CallFindDirectory("a.txt"));
            }
            finally
            {
                Directory.SetCurrentDirectory(original);
            }
        }

        [Test]
        public void FindDirectory_NotFound_ReturnsNull()
        {
            Assert.AreEqual(null, DerivedProcessUtility.CallFindDirectory(null));
            Assert.AreEqual(null, DerivedProcessUtility.CallFindDirectory(string.Empty));
            Assert.AreEqual(null, DerivedProcessUtility.CallFindDirectory(Path.Combine(workDirectory, "missing")));
        }

        [Test]
        public void CopyToDirectory_CopiesAndOverwrites()
        {
            string source = CreateFile("a.txt", "new");
            string copyDirectory = Path.Combine(workDirectory, "copy");
            Directory.CreateDirectory(copyDirectory);
            string expected = Path.Combine(copyDirectory, "a.txt");
            File.WriteAllText(expected, "old");

            Assert.AreEqual(expected, DerivedProcessUtility.CallCopyToDirectory(source, copyDirectory));
            Assert.AreEqual("new", File.ReadAllText(expected));
            Assert.AreEqual("new", File.ReadAllText(source));
        }

        [TestCase(FileAttributes.ReadOnly)]
        [TestCase(FileAttributes.Hidden)]
        [TestCase(FileAttributes.System)]
        public void CopyToDirectory_ReadOnlyOrHiddenOrSystemFile_CanBeCopiedAgain(FileAttributes attribute)
        {
            string source = CreateFile("a.txt", "a");
            string copyDirectory = Path.Combine(workDirectory, "copy");
            Directory.CreateDirectory(copyDirectory);
            File.SetAttributes(source, attribute);
            try
            {
                DerivedProcessUtility.CallCopyToDirectory(source, copyDirectory);
                string copied = DerivedProcessUtility.CallCopyToDirectory(source, copyDirectory);
                Assert.AreEqual(0, (int)(File.GetAttributes(copied) & attribute));
            }
            finally
            {
                // 読み取り専用のままでは TearDown でフォルダを削除できない
                File.SetAttributes(source, FileAttributes.Normal);
            }
        }

        [Test]
        public void CopyToDirectory_FileNotFound_ReturnsNull()
        {
            Assert.AreEqual(null, DerivedProcessUtility.CallCopyToDirectory(null, workDirectory));
            Assert.AreEqual(null, DerivedProcessUtility.CallCopyToDirectory(string.Empty, workDirectory));
            Assert.AreEqual(null, DerivedProcessUtility.CallCopyToDirectory(Path.Combine(workDirectory, "missing.txt"), workDirectory));
        }

        [Test]
        public void OpenFileWithCopy_InvalidCopyDirectory_Throws()
        {
            string source = CreateFile("a.txt", "a");
            Assert.Throws<ArgumentNullException>(() => ProcessUtility.OpenFileWithCopy(source, null));
            Assert.Throws<ArgumentException>(() => ProcessUtility.OpenFileWithCopy(source, string.Empty));
            Assert.Throws<DirectoryNotFoundException>(() => ProcessUtility.OpenFileWithCopy(source, Path.Combine(workDirectory, "missing")));
        }

        [Test]
        public void OpenMethods_NothingToOpen_DoNothing()
        {
            string missing = Path.Combine(workDirectory, "missing");
            foreach (string path in new[] { null, string.Empty, missing })
            {
                ProcessUtility.OpenDirByExplorer(path);
                ProcessUtility.OpenFileWithCopy(path, workDirectory);
            }

            foreach (string url in new[] { null, string.Empty, "example.com", "/index.html", "http://example.com/a b" })
            {
                ProcessUtility.OpenWebUrl(url);
            }

            Assert.IsEmpty(Directory.GetFileSystemEntries(workDirectory));
        }

        [TestCase(@"C:\My Work\a.code-workspace", "--no-sandbox \"C:\\My Work\\a.code-workspace\"")]
        [TestCase(@"C:\My Work\", "--no-sandbox \"C:\\My Work\\\\\"")]
        public void CreateVsCodeStartInfo_QuotesWorkspaceFile(string workspaceFile, string expected)
        {
            ProcessStartInfo startInfo = DerivedProcessUtility.CallCreateVsCodeStartInfo(workspaceFile, @"C:\VSCode\Code.exe");
            Assert.AreEqual(@"C:\VSCode\Code.exe", startInfo.FileName);
            Assert.AreEqual(expected, startInfo.Arguments);
            Assert.IsFalse(startInfo.UseShellExecute);
        }

        [Test]
        public void OpenInVsCode_InvalidArguments_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => ProcessUtility.OpenInVsCode(null, "Code.exe"));
            Assert.Throws<ArgumentException>(() => ProcessUtility.OpenInVsCode(string.Empty, "Code.exe"));
            Assert.Throws<ArgumentException>(() => ProcessUtility.OpenInVsCode("\"a.code-workspace\"", "Code.exe"));
            Assert.Throws<ArgumentException>(() => ProcessUtility.OpenInVsCode("-a.code-workspace", "Code.exe"));
            Assert.Throws<ArgumentNullException>(() => ProcessUtility.OpenInVsCode("a.code-workspace", null));
            Assert.Throws<ArgumentException>(() => ProcessUtility.OpenInVsCode("a.code-workspace", string.Empty));
        }

        [Test]
        public void OpenInVsCode_ExeNotFound_ThrowsWin32Exception()
        {
            Assert.Throws<Win32Exception>(() => ProcessUtility.OpenInVsCode("a.code-workspace", Path.Combine(workDirectory, "missing.exe")));
        }

        [Test]
        public void StartProcess_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => DerivedProcessUtility.CallStartProcess(null));
        }

        [Test]
        public void CanBeInheritedButNotInstantiated()
        {
            // static class は継承できないため、protected コンストラクターを持つ通常のクラスにしている
            Assert.IsInheritable(typeof(ProcessUtility));
            Assert.IsFalse(typeof(ProcessUtility).IsAbstract);
            Assert.AreEqual(0, typeof(ProcessUtility).GetConstructors().Length);
        }

        private string CreateFile(string name, string contents)
        {
            string path = Path.Combine(workDirectory, name);
            File.WriteAllText(path, contents);
            return path;
        }

        /// <summary>継承できることを確認するための派生クラス。</summary>
        private sealed class DerivedProcessUtility : ProcessUtility
        {
            public static string CallFindDirectory(string path)
            {
                return FindDirectory(path);
            }

            public static string CallCopyToDirectory(string path, string copyDirPath)
            {
                return CopyToDirectory(path, copyDirPath);
            }

            public static ProcessStartInfo CallCreateVsCodeStartInfo(string workspaceFile, string vsCodeExePath)
            {
                return CreateVsCodeStartInfo(workspaceFile, vsCodeExePath);
            }

            public static void CallStartProcess(ProcessStartInfo startInfo)
            {
                StartProcess(startInfo);
            }
        }
    }
}
