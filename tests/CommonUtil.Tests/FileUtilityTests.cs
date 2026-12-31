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
        }
    }
}
