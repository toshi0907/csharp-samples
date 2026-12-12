using System;
using System.IO;

namespace CSharpSamples.Tests
{
    public class PathTypeUtilityTests
    {
        private string workDirectory;
        private string filePath;

        [SetUp]
        public void SetUp()
        {
            workDirectory = Path.Combine(Path.GetTempPath(), "CSharpSamples.Tests." + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(workDirectory);
            filePath = Path.Combine(workDirectory, "file.txt");
            File.WriteAllText(filePath, "test");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(workDirectory))
            {
                Directory.Delete(workDirectory, true);
            }
        }

        [TestCase("http://example.com")]
        [TestCase("https://example.com/path?q=1#top")]
        [TestCase("HTTPS://EXAMPLE.COM")]
        [TestCase("ftp://ftp.example.com/file.zip")]
        [TestCase("http://localhost:8080/")]
        [TestCase("  https://example.com  ")]
        [TestCase("\"https://example.com\"")]
        public void IsUrl_Url_ReturnsTrue(string value)
        {
            Assert.IsTrue(PathTypeUtility.IsUrl(value));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("example.com")]
        [TestCase("www.example.com")]
        [TestCase("/relative/path")]
        [TestCase("C:\\Windows")]
        [TestCase("\\\\server\\share\\file.txt")]
        [TestCase("file:///C:/Windows/notepad.exe")]
        [TestCase("mailto:user@example.com")]
        [TestCase("http://")]
        public void IsUrl_NotUrl_ReturnsFalse(string value)
        {
            Assert.IsFalse(PathTypeUtility.IsUrl(value));
        }

        [Test]
        public void IsUrl_WithSchemes_OnlyMatchesGivenSchemes()
        {
            Assert.IsTrue(PathTypeUtility.IsUrl("https://example.com", "https"));
            Assert.IsFalse(PathTypeUtility.IsUrl("http://example.com", "https"));
            Assert.IsTrue(PathTypeUtility.IsUrl("ws://example.com/socket", "ws", "wss"));
        }

        [Test]
        public void IsUrl_NullSchemes_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => PathTypeUtility.IsUrl("https://example.com", (string[])null));
        }

        [Test]
        public void IsFile_ExistingFile_ReturnsTrue()
        {
            Assert.IsTrue(PathTypeUtility.IsFile(filePath));
            Assert.IsTrue(PathTypeUtility.IsFile("\"" + filePath + "\""));
        }

        [Test]
        public void IsFile_DirectoryOrMissing_ReturnsFalse()
        {
            Assert.IsFalse(PathTypeUtility.IsFile(workDirectory));
            Assert.IsFalse(PathTypeUtility.IsFile(Path.Combine(workDirectory, "missing.txt")));
            Assert.IsFalse(PathTypeUtility.IsFile(null));
            Assert.IsFalse(PathTypeUtility.IsFile(""));
            Assert.IsFalse(PathTypeUtility.IsFile("https://example.com"));
        }

        [Test]
        public void IsFile_InvalidPathCharacters_ReturnsFalseWithoutThrowing()
        {
            Assert.IsFalse(PathTypeUtility.IsFile("a<b>|c?.txt"));
        }

        [Test]
        public void IsDirectory_ExistingDirectory_ReturnsTrue()
        {
            Assert.IsTrue(PathTypeUtility.IsDirectory(workDirectory));
            Assert.IsTrue(PathTypeUtility.IsDirectory(workDirectory + Path.DirectorySeparatorChar));
            Assert.IsTrue(PathTypeUtility.IsDirectory("  \"" + workDirectory + "\"  "));
        }

        [Test]
        public void IsDirectory_FileOrMissing_ReturnsFalse()
        {
            Assert.IsFalse(PathTypeUtility.IsDirectory(filePath));
            Assert.IsFalse(PathTypeUtility.IsDirectory(Path.Combine(workDirectory, "missing")));
            Assert.IsFalse(PathTypeUtility.IsDirectory(null));
            Assert.IsFalse(PathTypeUtility.IsDirectory(""));
        }

        [Test]
        public void IsFileAndIsDirectory_RelativePath_UsesCurrentDirectory()
        {
            string original = Environment.CurrentDirectory;
            try
            {
                Environment.CurrentDirectory = workDirectory;
                Assert.IsTrue(PathTypeUtility.IsFile("file.txt"));
                Assert.IsTrue(PathTypeUtility.IsDirectory("."));
            }
            finally
            {
                Environment.CurrentDirectory = original;
            }
        }

        [Test]
        public void GetPathType_ReturnsKind()
        {
            Assert.AreEqual(PathType.Url, PathTypeUtility.GetPathType("https://example.com"));
            Assert.AreEqual(PathType.File, PathTypeUtility.GetPathType(filePath));
            Assert.AreEqual(PathType.Directory, PathTypeUtility.GetPathType(workDirectory));
            Assert.AreEqual(PathType.None, PathTypeUtility.GetPathType(Path.Combine(workDirectory, "missing.txt")));
            Assert.AreEqual(PathType.None, PathTypeUtility.GetPathType(null));
            Assert.AreEqual(PathType.None, PathTypeUtility.GetPathType(""));
        }

        [Test]
        public void CanBeInheritedButNotInstantiated()
        {
            // static class は継承できないため、protected コンストラクターを持つ通常のクラスにしている
            Assert.IsInheritable(typeof(PathTypeUtility));
            Assert.IsFalse(typeof(PathTypeUtility).IsAbstract);
            Assert.AreEqual(0, typeof(PathTypeUtility).GetConstructors().Length);
        }

        [Test]
        public void DerivedClass_CanCallBaseAndProtectedMethods()
        {
            Assert.AreEqual("C:\\a b", DerivedPathTypeUtility.CallNormalize("  \"C:\\a b\"  "));
            Assert.AreEqual(string.Empty, DerivedPathTypeUtility.CallNormalize(null));
            Assert.IsTrue(DerivedPathTypeUtility.IsWebSocketUrl("wss://example.com/socket"));
            Assert.IsFalse(DerivedPathTypeUtility.IsWebSocketUrl("https://example.com"));
        }

        /// <summary>継承できることを確認するための派生クラス。</summary>
        private sealed class DerivedPathTypeUtility : PathTypeUtility
        {
            public static string CallNormalize(string value)
            {
                return Normalize(value);
            }

            public static bool IsWebSocketUrl(string value)
            {
                return IsUrl(value, "ws", "wss");
            }
        }
    }
}
