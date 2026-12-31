using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace CommonUtil.Tests
{
    /// <summary>
    /// 画面が開かない範囲（パスの解決、コピー、起動情報、何もしない場合、起動の失敗）と、コマンドの実行を確認する。
    /// </summary>
    public class ProcessUtilityTests
    {
        /// <summary>終了するはずのコマンドが止まったときに、テストを失敗させるためのタイムアウト。</summary>
        private const int LongTimeout = 60000;

        private static readonly string CmdPath = Path.Combine(Environment.SystemDirectory, "cmd.exe");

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
        public void CreateSelectFileStartInfo_SelectsFileByAbsolutePath()
        {
            string file = CreateFile("a, b.txt", "a");
            ProcessStartInfo startInfo = DerivedProcessUtility.CallCreateSelectFileStartInfo(file.Replace('\\', '/'));
            Assert.AreEqual(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "EXPLORER.EXE"), startInfo.FileName);
            Assert.AreEqual("/select,\"" + file + "\"", startInfo.Arguments);
        }

        [Test]
        public void TrySelectFileByExplorer_FileNotFound_ReturnsFalse()
        {
            // フォルダはファイルではないので開かない
            foreach (string path in new[] { null, string.Empty, Path.Combine(workDirectory, "missing.txt"), workDirectory })
            {
                Assert.AreEqual(null, DerivedProcessUtility.CallCreateSelectFileStartInfo(path));
                Assert.IsFalse(ProcessUtility.TrySelectFileByExplorer(path));
            }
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
        public void Run_ReturnsOutputErrorAndExitCode()
        {
            ProcessRunResult result = ProcessUtility.Run(CmdPath, "/c echo out&(echo err>&2)&exit 3");
            Assert.AreEqual("out\r\n", result.StandardOutput);
            Assert.AreEqual("err\r\n", result.StandardError);
            Assert.AreEqual(3, result.ExitCode);
            Assert.IsFalse(result.TimedOut);
        }

        [Test]
        public void Run_NoOutput_ReturnsEmptyStrings()
        {
            ProcessRunResult result = ProcessUtility.Run(CmdPath, "/c exit 0", LongTimeout);
            Assert.AreEqual(string.Empty, result.StandardOutput);
            Assert.AreEqual(string.Empty, result.StandardError);
            Assert.AreEqual(0, result.ExitCode);
            Assert.IsFalse(result.TimedOut);
        }

        [Test]
        public void Run_LargeOutputAndError_DoesNotDeadlock()
        {
            const int count = 5000;
            string line = new string('a', 100);
            ProcessRunResult result = ProcessUtility.Run(
                CmdPath,
                "/c for /L %i in (1,1," + count + ") do @(echo " + line + "&echo " + line + ">&2)",
                LongTimeout);
            Assert.IsFalse(result.TimedOut);
            Assert.AreEqual(0, result.ExitCode);
            Assert.AreEqual(count * (line.Length + 2), result.StandardOutput.Length);
            Assert.AreEqual(count * (line.Length + 2), result.StandardError.Length);
        }

        [TestCase("utf-8")]
        [TestCase("shift_jis")]
        public void Run_UsesWorkingDirectoryAndEncoding(string encodingName)
        {
            Encoding encoding = Encoding.GetEncoding(encodingName);
            File.WriteAllBytes(Path.Combine(workDirectory, "a.txt"), encoding.GetBytes("日本語"));

            ProcessRunResult result = ProcessUtility.Run(CmdPath, "/c type a.txt&type a.txt>&2", LongTimeout, workDirectory, encoding);
            Assert.AreEqual("日本語", result.StandardOutput);
            Assert.AreEqual("日本語", result.StandardError);
        }

        [Test]
        public void Run_DecodingFails_ThrowsInCallerThread()
        {
            File.WriteAllBytes(Path.Combine(workDirectory, "a.txt"), new byte[] { 0x93, 0xFA });
            Encoding encoding = new UTF8Encoding(false, true);
            Assert.Throws<DecoderFallbackException>(() => ProcessUtility.Run(CmdPath, "/c type a.txt", LongTimeout, workDirectory, encoding));
        }

        [Test]
        public void Run_CommandReadsInput_ReceivesEndOfInput()
        {
            string findstrPath = Path.Combine(Environment.SystemDirectory, "findstr.exe");
            ProcessRunResult result = ProcessUtility.Run(findstrPath, "a", LongTimeout);
            Assert.IsFalse(result.TimedOut);
            Assert.AreEqual(1, result.ExitCode);
        }

        [Test]
        public void Run_Timeout_KillsDescendantsAndReturnsPartialOutput()
        {
            // 子の cmd と孫の ping が動いている間は、リダイレクト先の child.txt を削除できない
            string childOutput = Path.Combine(workDirectory, "child.txt");
            var stopwatch = Stopwatch.StartNew();
            ProcessRunResult result = ProcessUtility.Run(
                CmdPath,
                "/c echo before&>child.txt cmd /c ping -n 60 127.0.0.1&echo after",
                3000,
                workDirectory,
                null);
            Assert.IsTrue(result.TimedOut);
            Assert.AreEqual(null, result.ExitCode);
            Assert.AreEqual("before\r\n", result.StandardOutput);
            Assert.IsTrue(stopwatch.ElapsedMilliseconds < 30000, "強制終了に時間がかかっています。");
            Assert.IsTrue(File.Exists(childOutput), "子プロセスが起動していません。");
            Assert.IsTrue(TryDelete(childOutput), "子プロセスが終了していません。");
        }

        [Test]
        public void Run_ChildKeepsOutputOpenAfterParentExits_TimesOutAndKillsChild()
        {
            // cmd はすぐに終了し、標準出力を引き継いだ ping だけが残る
            var stopwatch = Stopwatch.StartNew();
            ProcessRunResult result = ProcessUtility.Run(CmdPath, "/c start \"\" /b ping -n 60 127.0.0.1", 3000);
            Assert.IsTrue(result.TimedOut);
            Assert.AreEqual(null, result.ExitCode);
            Assert.IsTrue(result.StandardOutput.Contains("127.0.0.1"));

            // ping が残ると、出力が閉じるのを待つ上限（5 秒）まで戻らない
            Assert.IsTrue(stopwatch.ElapsedMilliseconds < 7500, "子プロセスが終了していません。");
        }

        [Test]
        public void Run_InvalidArguments_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => ProcessUtility.Run(null, string.Empty));
            Assert.Throws<ArgumentException>(() => ProcessUtility.Run(string.Empty, string.Empty));
            Assert.Throws<ArgumentOutOfRangeException>(() => ProcessUtility.Run(CmdPath, "/c exit 0", -2));
            Assert.Throws<ArgumentNullException>(() => DerivedProcessUtility.CallRunProcess(null, 0));
        }

        [Test]
        public void Run_ExeOrWorkingDirectoryNotFound_ThrowsWin32Exception()
        {
            string missing = Path.Combine(workDirectory, "missing");
            Assert.Throws<Win32Exception>(() => ProcessUtility.Run(missing + ".exe", null));
            Assert.Throws<Win32Exception>(() => ProcessUtility.Run(CmdPath, "/c exit 0", LongTimeout, missing, null));
        }

        [Test]
        public void CreateRunStartInfo_HidesWindow()
        {
            ProcessStartInfo startInfo = DerivedProcessUtility.CallCreateRunStartInfo("a.exe", null, null, null);
            Assert.AreEqual("a.exe", startInfo.FileName);
            Assert.AreEqual(string.Empty, startInfo.Arguments);
            Assert.AreEqual(string.Empty, startInfo.WorkingDirectory);
            Assert.IsTrue(startInfo.CreateNoWindow);
            Assert.IsFalse(startInfo.UseShellExecute);
        }

        [Test]
        public void RunProcess_CustomStartInfo_ReturnsOutput()
        {
            // リダイレクトを設定していない起動情報でも、出力を取得できる
            var startInfo = new ProcessStartInfo(CmdPath, "/c echo %COMMONUTIL_TEST%");
            startInfo.UseShellExecute = false;
            startInfo.CreateNoWindow = true;
            startInfo.EnvironmentVariables["COMMONUTIL_TEST"] = "value";
            Assert.AreEqual("value\r\n", DerivedProcessUtility.CallRunProcess(startInfo, LongTimeout).StandardOutput);
        }

        [Test]
        public void ProcessRunResult_CanBeInherited()
        {
            Assert.IsInheritable(typeof(ProcessRunResult));
            ProcessRunResult result = new DerivedProcessRunResult();
            result.StandardOutput = "a\r\n";
            Assert.AreEqual("a", result.StandardOutput);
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

        /// <summary>終了したプロセスのファイルが閉じるまで少し待ちながら、ファイルを削除する。</summary>
        private static bool TryDelete(string path)
        {
            for (int i = 0; i < 20; i++)
            {
                try
                {
                    File.Delete(path);
                    return true;
                }
                catch (IOException)
                {
                    Thread.Sleep(100);
                }
            }

            return false;
        }

        /// <summary>継承できることを確認するための派生クラス。</summary>
        private sealed class DerivedProcessRunResult : ProcessRunResult
        {
            public override string StandardOutput
            {
                get { return base.StandardOutput.TrimEnd(); }
                set { base.StandardOutput = value; }
            }
        }

        /// <summary>継承できることを確認するための派生クラス。</summary>
        private sealed class DerivedProcessUtility : ProcessUtility
        {
            public static string CallFindDirectory(string path)
            {
                return FindDirectory(path);
            }

            public static ProcessStartInfo CallCreateSelectFileStartInfo(string path)
            {
                return CreateSelectFileStartInfo(path);
            }

            public static string CallCopyToDirectory(string path, string copyDirPath)
            {
                return CopyToDirectory(path, copyDirPath);
            }

            public static ProcessStartInfo CallCreateVsCodeStartInfo(string workspaceFile, string vsCodeExePath)
            {
                return CreateVsCodeStartInfo(workspaceFile, vsCodeExePath);
            }

            public static ProcessStartInfo CallCreateRunStartInfo(string fileName, string arguments, string workingDirectory, Encoding outputEncoding)
            {
                return CreateRunStartInfo(fileName, arguments, workingDirectory, outputEncoding);
            }

            public static ProcessRunResult CallRunProcess(ProcessStartInfo startInfo, int timeoutMilliseconds)
            {
                return RunProcess(startInfo, timeoutMilliseconds);
            }

            public static void CallStartProcess(ProcessStartInfo startInfo)
            {
                StartProcess(startInfo);
            }
        }
    }
}
