using System;
using System.IO;
using System.Text;

namespace CommonUtil.Tests
{
    public class FileUtilityTests
    {
        private string workDirectory;

        [SetUp]
        public void SetUp()
        {
            workDirectory = Path.Combine(Path.GetTempPath(), "CommonUtil.Tests." + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(workDirectory))
            {
                Directory.Delete(workDirectory, true);
            }
        }

        [Test]
        public void EnsureDirectory_CreatesParentDirectory()
        {
            string path = Path.Combine(workDirectory, "a", "b.txt");
            FileUtility.EnsureDirectory(path);
            Assert.IsTrue(Directory.Exists(Path.Combine(workDirectory, "a")));
        }

        [Test]
        public void WriteAllTextAtomic_NewFile_CreatesDirectoryAndFile()
        {
            string path = Path.Combine(workDirectory, "sub", "new.txt");
            FileUtility.WriteAllTextAtomic(path, "こんにちは", Encoding.UTF8);
            Assert.AreEqual("こんにちは", File.ReadAllText(path, Encoding.UTF8));
        }

        [Test]
        public void WriteAllTextAtomic_ExistingFile_ReplacesContentsAndLeavesNoTempFile()
        {
            string path = Path.Combine(workDirectory, "existing.txt");
            Directory.CreateDirectory(workDirectory);
            File.WriteAllText(path, "old");

            FileUtility.WriteAllTextAtomic(path, "new", Encoding.UTF8);

            Assert.AreEqual("new", File.ReadAllText(path));
            Assert.AreEqual(1, Directory.GetFiles(workDirectory).Length);
        }

        [Test]
        public void ReadAllTextShared_FileOpenForWriting_CanRead()
        {
            string path = Path.Combine(workDirectory, "log.txt");
            Directory.CreateDirectory(workDirectory);
            using (var writer = new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite), Encoding.UTF8))
            {
                writer.Write("ログ");
                writer.Flush();

                Assert.AreEqual("ログ", FileUtility.ReadAllTextShared(path, Encoding.UTF8));
            }
        }

        [Test]
        public void ReadAllLinesShared_MixedNewLines_SplitsAndKeepsEmptyLines()
        {
            string path = WriteFile("mixed.txt", "a\r\nb\nc\r\r\n\nd", new UTF8Encoding(false));
            AssertLines(new[] { "a", "b", "c", "", "", "d" }, path, Encoding.UTF8);
        }

        [Test]
        public void ReadAllLinesShared_TrailingNewLine_DoesNotAddEmptyElement()
        {
            string path = WriteFile("trailing.txt", "a\r\nb\r\n", new UTF8Encoding(false));
            AssertLines(new[] { "a", "b" }, path, Encoding.UTF8);

            // 末尾に空行がある場合は、その空行だけを含める
            path = WriteFile("trailing2.txt", "a\n\n", new UTF8Encoding(false));
            AssertLines(new[] { "a", "" }, path, Encoding.UTF8);
        }

        [Test]
        public void ReadAllLinesShared_EmptyFile_ReturnsEmptyArray()
        {
            string path = WriteFile("empty.txt", "", new UTF8Encoding(false));
            Assert.AreEqual(0, FileUtility.ReadAllLinesShared(path, Encoding.UTF8).Length);
        }

        [Test]
        public void ReadAllLinesShared_UsesEncodingButPrefersBom()
        {
            Encoding shiftJis = Encoding.GetEncoding(932);
            string path = WriteFile("sjis.txt", "日本語\r\n表示", shiftJis);
            AssertLines(new[] { "日本語", "表示" }, path, shiftJis);

            path = WriteFile("bom.txt", "日本語\r\n表示", new UTF8Encoding(true));
            AssertLines(new[] { "日本語", "表示" }, path, shiftJis);
        }

        [Test]
        public void ReadAllLinesShared_FileOpenForWriting_CanRead()
        {
            string path = Path.Combine(workDirectory, "log.txt");
            Directory.CreateDirectory(workDirectory);
            using (var writer = new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite), Encoding.UTF8))
            {
                writer.Write("ログ1\r\nログ2");
                writer.Flush();

                Assert.SequenceEqual(new[] { "ログ1", "ログ2" }, FileUtility.ReadAllLinesShared(path, Encoding.UTF8));
            }
        }

        [Test]
        public void ReadAllLinesShared_InvalidArguments_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => FileUtility.ReadAllLinesShared(null, Encoding.UTF8));
            Assert.Throws<ArgumentException>(() => FileUtility.ReadAllLinesShared("", Encoding.UTF8));
            Assert.Throws<ArgumentNullException>(() => FileUtility.ReadAllLinesShared("a.txt", null));
        }

        [Test]
        public void ReadAllTextSharedUtf8OrShiftJis_ReadsBothEncodings()
        {
            const string Contents = "日本語\r\n表示,a";
            foreach (Encoding encoding in new[] { new UTF8Encoding(false), new UTF8Encoding(true), Encoding.GetEncoding(932) })
            {
                Assert.AreEqual(Contents, FileUtility.ReadAllTextSharedUtf8OrShiftJis(WriteFile("text.txt", Contents, encoding)));
            }

            Assert.AreEqual(string.Empty, FileUtility.ReadAllTextSharedUtf8OrShiftJis(WriteFile("empty.txt", string.Empty, new UTF8Encoding(false))));
        }

        [Test]
        public void ReadAllTextSharedUtf8OrShiftJis_InvalidPath_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => FileUtility.ReadAllTextSharedUtf8OrShiftJis(null));
            Assert.Throws<ArgumentException>(() => FileUtility.ReadAllTextSharedUtf8OrShiftJis(string.Empty));
            Assert.Throws<DirectoryNotFoundException>(() => FileUtility.ReadAllTextSharedUtf8OrShiftJis(Path.Combine(workDirectory, "missing.txt")));
        }

        [Test]
        public void MoveToDirectory_CreatesDirectoryAndMoves()
        {
            string path = WriteFile("memo.txt", "a", Encoding.UTF8);
            string trash = Path.Combine(workDirectory, "sub", "trash");

            string moved = FileUtility.MoveToDirectory(path, trash);

            Assert.AreEqual(Path.Combine(trash, "memo.txt"), moved);
            Assert.AreEqual("a", File.ReadAllText(moved));
            Assert.IsFalse(File.Exists(path));
        }

        [Test]
        public void MoveToDirectory_SameNameExists_AppendsTimestampWithoutOverwriting()
        {
            string trash = Path.Combine(workDirectory, "trash");
            FileUtility.MoveToDirectory(WriteFile("memo.txt", "1", Encoding.UTF8), trash);
            string second = FileUtility.MoveToDirectory(WriteFile("memo.txt", "2", Encoding.UTF8), trash);
            FileUtility.MoveToDirectory(WriteFile("memo.txt", "3", Encoding.UTF8), trash);

            Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(second), @"^memo_\d{8}_\d{9}\.txt$"));
            Assert.AreEqual("1", File.ReadAllText(Path.Combine(trash, "memo.txt")));
            Assert.AreEqual("2", File.ReadAllText(second));
            Assert.AreEqual(3, Directory.GetFiles(trash).Length);
        }

        [Test]
        public void MoveToDirectory_InvalidArguments_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => FileUtility.MoveToDirectory(null, workDirectory));
            Assert.Throws<ArgumentException>(() => FileUtility.MoveToDirectory(string.Empty, workDirectory));
            Assert.Throws<ArgumentNullException>(() => FileUtility.MoveToDirectory("a.txt", null));
            Assert.Throws<ArgumentException>(() => FileUtility.MoveToDirectory("a.txt", string.Empty));
            Assert.Throws<FileNotFoundException>(() => FileUtility.MoveToDirectory(Path.Combine(workDirectory, "missing.txt"), workDirectory));
        }

        [Test]
        public void GetUnusedPath_ReturnsSamePathOnlyWhenUnused()
        {
            string path = Path.Combine(workDirectory, "memo.txt");
            Assert.AreEqual(path, DerivedFileUtility.GetUnused(path));

            Directory.CreateDirectory(path);
            string unused = DerivedFileUtility.GetUnused(path);
            Assert.AreNotEqual(path, unused);
            Assert.IsFalse(File.Exists(unused) || Directory.Exists(unused));
        }

        [Test]
        public void CanBeInheritedButNotInstantiated()
        {
            // static class は継承できないため、protected コンストラクターを持つ通常のクラスにしている
            Assert.IsInheritable(typeof(FileUtility));
            Assert.IsFalse(typeof(FileUtility).IsAbstract);
            Assert.AreEqual(0, typeof(FileUtility).GetConstructors().Length);
        }

        [Test]
        public void DerivedClass_CanCallBaseMethods()
        {
            string path = Path.Combine(workDirectory, "derived.txt");
            DerivedFileUtility.WriteUtf8(path, "派生クラス");
            Assert.AreEqual("派生クラス", FileUtility.ReadAllTextShared(path, Encoding.UTF8));
        }

        /// <summary>作業フォルダにファイルを作り、そのパスを返す。</summary>
        private string WriteFile(string name, string contents, Encoding encoding)
        {
            string path = Path.Combine(workDirectory, name);
            Directory.CreateDirectory(workDirectory);
            File.WriteAllText(path, contents, encoding);
            return path;
        }

        /// <summary>読み込んだ行が期待どおりで、File.ReadAllLines の結果とも同じことを確認する。</summary>
        private static void AssertLines(string[] expected, string path, Encoding encoding)
        {
            string[] actual = FileUtility.ReadAllLinesShared(path, encoding);
            Assert.SequenceEqual(expected, actual);
            Assert.SequenceEqual(File.ReadAllLines(path, encoding), actual);
        }

        /// <summary>継承できることを確認するための派生クラス。</summary>
        private sealed class DerivedFileUtility : FileUtility
        {
            public static void WriteUtf8(string path, string contents)
            {
                WriteAllTextAtomic(path, contents, Encoding.UTF8);
            }

            public static string GetUnused(string path)
            {
                return GetUnusedPath(path);
            }
        }
    }
}
