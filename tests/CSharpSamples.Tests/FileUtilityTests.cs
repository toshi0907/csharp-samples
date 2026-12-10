using System;
using System.IO;
using System.Text;

namespace CSharpSamples.Tests
{
    public class FileUtilityTests
    {
        private string workDirectory;

        [SetUp]
        public void SetUp()
        {
            workDirectory = Path.Combine(Path.GetTempPath(), "CSharpSamples.Tests." + Guid.NewGuid().ToString("N"));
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
