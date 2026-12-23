using System;
using System.IO;
using System.Threading.Tasks;

namespace CommonUtil.Tests
{
    public class ConsoleUtilityTests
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
        public void SetLogRedirect_WritesToFileWithAutoFlush()
        {
            string path = Path.Combine(workDirectory, "log.txt");
            File.WriteAllText(path, "前回の内容");

            RunWithRedirect(() => ConsoleUtility.SetLogRedirect(path), () =>
            {
                Console.WriteLine("こんにちは");

                // 閉じる前でも、自動フラッシュされた内容を読める
                Assert.AreEqual("こんにちは" + Environment.NewLine, ReadShared(path));
            });

            Assert.AreEqual("こんにちは" + Environment.NewLine, File.ReadAllText(path));
        }

        [Test]
        public void SetLogRedirect_AppendFalse_Overwrites()
        {
            string path = Path.Combine(workDirectory, "overwrite.txt");
            File.WriteAllText(path, "前回の内容");
            RunWithRedirect(() => ConsoleUtility.SetLogRedirect(path, false), () => Console.Write("今回"));

            Assert.AreEqual("今回", File.ReadAllText(path));
        }

        [Test]
        public void SetLogRedirect_AppendTrue_KeepsExistingContent()
        {
            // ファイルが無い場合は作り、ある場合は末尾に追記する
            string path = Path.Combine(workDirectory, "append.txt");
            RunWithRedirect(() => ConsoleUtility.SetLogRedirect(path, true), () => Console.Write("1回目"));
            RunWithRedirect(() => ConsoleUtility.SetLogRedirect(path, true), () => Console.Write("2回目"));

            Assert.AreEqual("1回目2回目", File.ReadAllText(path));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SetLogRedirect_WritesUtf8WithoutBom(bool append)
        {
            string path = Path.Combine(workDirectory, "bom.txt");
            RunWithRedirect(() => ConsoleUtility.SetLogRedirect(path, append), () => Console.Write("あ"));

            Assert.SequenceEqual(new byte[] { 0xE3, 0x81, 0x82 }, File.ReadAllBytes(path));
        }

        [Test]
        public void SetLogRedirect_ParallelWrites_KeepsAllLines()
        {
            string path = Path.Combine(workDirectory, "parallel.txt");
            RunWithRedirect(() => ConsoleUtility.SetLogRedirect(path), () => Parallel.For(0, 500, i => Console.WriteLine("0123456789")));

            string[] lines = File.ReadAllLines(path);
            Assert.AreEqual(500, lines.Length);
            foreach (string line in lines)
            {
                Assert.AreEqual("0123456789", line);
            }
        }

        [Test]
        public void SetLogRedirect_InvalidSurrogate_KeepsWriting()
        {
            string path = Path.Combine(workDirectory, "surrogate.txt");
            RunWithRedirect(() => ConsoleUtility.SetLogRedirect(path), () =>
            {
                Console.Write("a\uD83D");
                Console.Write("b");
            });

            Assert.AreEqual("a\uFFFDb", File.ReadAllText(path));
        }

        [Test]
        public void SetLogRedirect_InvalidPath_ThrowsAndKeepsOutput()
        {
            TextWriter original = Console.Out;
            Assert.Throws<ArgumentNullException>(() => ConsoleUtility.SetLogRedirect(null));
            Assert.Throws<ArgumentException>(() => ConsoleUtility.SetLogRedirect(string.Empty));
            Assert.Throws<DirectoryNotFoundException>(() => ConsoleUtility.SetLogRedirect(Path.Combine(workDirectory, "missing", "log.txt")));
            Assert.IsTrue(object.ReferenceEquals(original, Console.Out));
        }

        [Test]
        public void CanBeInheritedButNotInstantiated()
        {
            // static class は継承できないため、protected コンストラクターを持つ通常のクラスにしている
            Assert.IsInheritable(typeof(ConsoleUtility));
            Assert.IsFalse(typeof(ConsoleUtility).IsAbstract);
            Assert.AreEqual(0, typeof(ConsoleUtility).GetConstructors().Length);
        }

        [Test]
        public void DerivedClass_CanAddMethods()
        {
            RunWithRedirect(() => DerivedConsoleUtility.SetLogRedirectIn(workDirectory), () => Console.Write("abc"));
            Assert.AreEqual("abc", File.ReadAllText(Path.Combine(workDirectory, "derived.log")));
        }

        /// <summary>標準出力を切り替えて処理を実行し、ファイルを閉じて元の出力先に戻す。</summary>
        private static void RunWithRedirect(Action redirect, Action action)
        {
            TextWriter original = Console.Out;
            redirect();
            try
            {
                action();
            }
            finally
            {
                TextWriter log = Console.Out;
                Console.SetOut(original);
                log.Close();
            }
        }

        private static string ReadShared(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(stream))
            {
                return reader.ReadToEnd();
            }
        }

        /// <summary>継承できることを確認するための派生クラス。</summary>
        private sealed class DerivedConsoleUtility : ConsoleUtility
        {
            public static void SetLogRedirectIn(string directory)
            {
                SetLogRedirect(Path.Combine(directory, "derived.log"));
            }
        }
    }
}
