using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CommonUtil.Tests
{
    public class FileIconUtilityTests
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

        [Test]
        public void GetIcon_FileAndDirectory_ReturnsUsableIcon()
        {
            string file = Path.Combine(workDirectory, "file.txt");
            File.WriteAllText(file, "test");
            AssertIcon(FileIconUtility.GetIcon(file, FileIconSize.Large), SystemInformation.IconSize);
            AssertIcon(FileIconUtility.GetIcon(file, FileIconSize.Small), SystemInformation.SmallIconSize);
            AssertIcon(FileIconUtility.GetIcon(workDirectory, FileIconSize.Large), SystemInformation.IconSize);
            AssertIcon(FileIconUtility.GetIcon(workDirectory.Replace('\\', '/'), FileIconSize.Large), SystemInformation.IconSize);
        }

        [Test]
        public void GetIcon_Missing_ReturnsIconByExtension()
        {
            AssertIcon(FileIconUtility.GetIcon(Path.Combine(workDirectory, "missing.txt"), FileIconSize.Large), SystemInformation.IconSize);
        }

        [Test]
        public void GetIcon_FileAndDirectory_AreDifferent()
        {
            string file = Path.Combine(workDirectory, "file.txt");
            File.WriteAllText(file, "test");
            using (Icon fileIcon = FileIconUtility.GetIcon(file, FileIconSize.Large))
            using (Icon directoryIcon = FileIconUtility.GetIcon(workDirectory, FileIconSize.Large))
            using (Bitmap fileImage = fileIcon.ToBitmap())
            using (Bitmap directoryImage = directoryIcon.ToBitmap())
            {
                Assert.IsFalse(IsSameImage(fileImage, directoryImage));
            }
        }

        [TestCase(".txt")]
        [TestCase("txt")]
        [TestCase(".unknown-extension")]
        public void GetIconByExtension_ReturnsUsableIcon(string extension)
        {
            AssertIcon(FileIconUtility.GetIconByExtension(extension, FileIconSize.Large), SystemInformation.IconSize);
            AssertIcon(FileIconUtility.GetIconByExtension(extension, FileIconSize.Small), SystemInformation.SmallIconSize);
        }

        [Test]
        public void NullOrEmpty_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => FileIconUtility.GetIcon(null, FileIconSize.Large));
            Assert.Throws<ArgumentException>(() => FileIconUtility.GetIcon(string.Empty, FileIconSize.Large));
            Assert.Throws<ArgumentNullException>(() => FileIconUtility.GetIconByExtension(null, FileIconSize.Large));
            Assert.Throws<ArgumentException>(() => FileIconUtility.GetIconByExtension(string.Empty, FileIconSize.Large));
        }

        [Test]
        public void CanBeInheritedButNotInstantiated()
        {
            Assert.IsInheritable(typeof(FileIconUtility));
            Assert.IsFalse(typeof(FileIconUtility).IsAbstract);
            Assert.AreEqual(0, typeof(FileIconUtility).GetConstructors().Length);
        }

        [Test]
        public void DerivedClass_CanCallProtectedMethods()
        {
            AssertIcon(DerivedFileIconUtility.GetSmallTextIcon(), SystemInformation.SmallIconSize);
        }

        /// <summary>元のハンドルを解放した後も使えることを、画像に変換して確認する。</summary>
        private static void AssertIcon(Icon icon, Size expectedSize)
        {
            Assert.IsTrue(icon != null, "アイコンを取得できません。");
            using (icon)
            using (Bitmap image = icon.ToBitmap())
            {
                Assert.AreEqual(expectedSize, image.Size);
            }
        }

        private static bool IsSameImage(Bitmap a, Bitmap b)
        {
            for (int y = 0; y < a.Height; y++)
            {
                for (int x = 0; x < a.Width; x++)
                {
                    if (a.GetPixel(x, y) != b.GetPixel(x, y))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>継承できることを確認するための派生クラス。</summary>
        private sealed class DerivedFileIconUtility : FileIconUtility
        {
            public static Icon GetSmallTextIcon()
            {
                return LoadIcon("a.txt", FileIconSize.Small, true);
            }
        }
    }
}
