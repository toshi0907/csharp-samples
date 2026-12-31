using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace CommonUtil.Tests
{
    public class ImageUtilityTests
    {
        private string path;

        [SetUp]
        public void SetUp()
        {
            path = Path.Combine(Path.GetTempPath(), "CommonUtil.Tests." + Guid.NewGuid().ToString("N") + ".png");
        }

        [TearDown]
        public void TearDown()
        {
            File.Delete(path);
        }

        [Test]
        public void LoadWithoutLock_ReturnsImageAndDoesNotLockFile()
        {
            using (var source = new Bitmap(3, 2))
            {
                source.SetPixel(2, 1, Color.FromArgb(255, 10, 20, 30));
                source.Save(path, ImageFormat.Png);
            }

            using (Bitmap image = ImageUtility.LoadWithoutLock(path))
            {
                // 画像を使っている間もファイルを削除できる
                File.Delete(path);
                Assert.IsFalse(File.Exists(path));
                Assert.AreEqual(new Size(3, 2), image.Size);
                Assert.AreEqual(Color.FromArgb(255, 10, 20, 30), image.GetPixel(2, 1));
            }
        }

        [Test]
        public void LoadWithoutLock_NotImage_ThrowsAndDoesNotLockFile()
        {
            File.WriteAllText(path, "not image");
            Assert.Throws<ArgumentException>(() => ImageUtility.LoadWithoutLock(path));
            File.Delete(path);
            Assert.IsFalse(File.Exists(path));
        }

        [Test]
        public void LoadWithoutLock_InvalidPath_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => ImageUtility.LoadWithoutLock(null));
            Assert.Throws<ArgumentException>(() => ImageUtility.LoadWithoutLock(string.Empty));
            Assert.Throws<FileNotFoundException>(() => ImageUtility.LoadWithoutLock(path));
        }

        [TestCase(400, 200, 100, 100, 100, 50)]
        [TestCase(200, 400, 100, 100, 50, 100)]
        [TestCase(400, 200, int.MaxValue, 100, 200, 100)]
        [TestCase(40, 20, 100, 100, 40, 20)]
        [TestCase(1000, 1, 100, 100, 100, 1)]
        public void CreateThumbnail_KeepsAspectRatioAndNeverEnlarges(int width, int height, int maxWidth, int maxHeight, int expectedWidth, int expectedHeight)
        {
            using (var source = new Bitmap(width, height))
            using (Bitmap thumbnail = ImageUtility.CreateThumbnail(source, maxWidth, maxHeight))
            {
                Assert.AreEqual(new Size(expectedWidth, expectedHeight), thumbnail.Size);
                Assert.AreEqual(new Size(width, height), source.Size);
            }
        }

        [Test]
        public void CreateThumbnail_DrawsImage()
        {
            using (var source = new Bitmap(40, 40))
            {
                using (Graphics graphics = Graphics.FromImage(source))
                {
                    graphics.Clear(Color.Red);
                }

                using (Bitmap thumbnail = ImageUtility.CreateThumbnail(source, 10, 10))
                {
                    Assert.AreEqual(Color.Red.ToArgb(), thumbnail.GetPixel(5, 5).ToArgb());
                }
            }
        }

        [Test]
        public void CreateThumbnail_InvalidArguments_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => ImageUtility.CreateThumbnail(null, 1, 1));
            using (var source = new Bitmap(1, 1))
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => ImageUtility.CreateThumbnail(source, 0, 1));
                Assert.Throws<ArgumentOutOfRangeException>(() => ImageUtility.CreateThumbnail(source, 1, 0));
            }
        }

        [Test]
        public void CanBeInheritedButNotInstantiated()
        {
            Assert.IsInheritable(typeof(ImageUtility));
            Assert.IsFalse(typeof(ImageUtility).IsAbstract);
            Assert.AreEqual(0, typeof(ImageUtility).GetConstructors().Length);
        }

        [Test]
        public void DerivedClass_CanUseProtectedMembers()
        {
            Assert.AreEqual(new Size(10, 5), DerivedImageUtility.Fit(new Size(20, 10), 10));
        }

        /// <summary>継承できることを確認するための派生クラス。</summary>
        private sealed class DerivedImageUtility : ImageUtility
        {
            public static Size Fit(Size size, int max)
            {
                return GetFitSize(size, max, max);
            }
        }
    }
}
