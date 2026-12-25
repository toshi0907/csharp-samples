using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace CommonUtil.Tests
{
    public class ScreenCaptureTests
    {
        private static readonly Color TargetColor = Color.FromArgb(255, 10, 200, 30);
        private static readonly Color CoverColor = Color.FromArgb(255, 200, 20, 40);

        private string directory;

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "ScreenCaptureTests_" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }

        [Test]
        public void CaptureVirtualScreen_ReturnsVirtualScreenSize()
        {
            using (Bitmap bitmap = ScreenCapture.CaptureVirtualScreen())
            {
                Assert.AreEqual(SystemInformation.VirtualScreen.Size, bitmap.Size);
            }
        }

        [TestCase(0, 0, 1, 1)]
        [TestCase(10, 20, 120, 80)]
        [TestCase(-30, -20, 100, 50)]
        public void CaptureRectangle_ReturnsSpecifiedSize(int x, int y, int width, int height)
        {
            using (Bitmap bitmap = ScreenCapture.CaptureRectangle(new Rectangle(x, y, width, height)))
            {
                Assert.AreEqual(new Size(width, height), bitmap.Size);
            }
        }

        [Test]
        public void CaptureRectangle_NegativeLocation_CopiesScreenAtSpecifiedPosition()
        {
            using (Form form = ShowForm(new Rectangle(0, 0, 200, 150), TargetColor))
            {
                // 画面の (0, 0) は、(-30, -20) から取得した画像の (30, 20) になる
                Assert.IsTrue(WaitForColor(
                    () => ScreenCapture.CaptureRectangle(new Rectangle(-30, -20, 100, 80)),
                    new Point(30, 20),
                    TargetColor));
            }
        }

        [TestCase(0, 10)]
        [TestCase(10, 0)]
        [TestCase(-1, 10)]
        [TestCase(10, -1)]
        public void CaptureRectangle_EmptySize_Throws(int width, int height)
        {
            ArgumentOutOfRangeException ex = Assert.Throws<ArgumentOutOfRangeException>(
                () => ScreenCapture.CaptureRectangle(new Rectangle(0, 0, width, height)));
            Assert.AreEqual("bounds", ex.ParamName);
        }

        [Test]
        public void CaptureWindow_CoveredByOtherWindow_ReturnsWindowContent()
        {
            var bounds = new Rectangle(40, 50, 240, 160);
            var center = new Point(bounds.Width / 2, bounds.Height / 2);
            using (Form form = ShowForm(bounds, TargetColor))
            using (Form cover = ShowForm(bounds, CoverColor))
            {
                // 画面上では別のウィンドウに隠れていることを確認してから取得する
                Assert.IsTrue(WaitForColor(() => ScreenCapture.CaptureRectangle(bounds), center, CoverColor));
                Assert.IsTrue(WaitForColor(() => ScreenCapture.CaptureWindow(form.Handle), center, TargetColor));

                using (Bitmap bitmap = ScreenCapture.CaptureWindow(form.Handle))
                {
                    Assert.AreEqual(bounds.Size, bitmap.Size);
                }
            }
        }

        [Test]
        public void CaptureWindow_InvalidHandle_Throws()
        {
            ArgumentException ex = Assert.Throws<ArgumentException>(() => ScreenCapture.CaptureWindow(IntPtr.Zero));
            Assert.AreEqual("hWnd", ex.ParamName);

            IntPtr closed;
            using (Form form = ShowForm(new Rectangle(40, 50, 100, 80), TargetColor))
            {
                closed = form.Handle;
            }

            ex = Assert.Throws<ArgumentException>(() => ScreenCapture.CaptureWindow(closed));
            Assert.AreEqual("hWnd", ex.ParamName);
        }

        [Test]
        public void CaptureWindow_Minimized_Throws()
        {
            using (Form form = ShowForm(new Rectangle(40, 50, 100, 80), TargetColor))
            {
                form.WindowState = FormWindowState.Minimized;
                Assert.Throws<InvalidOperationException>(() => ScreenCapture.CaptureWindow(form.Handle));
            }
        }

        [Test]
        public void CaptureWindow_EmptySize_Throws()
        {
            using (var parent = new Panel())
            using (var child = new Panel())
            {
                child.Size = Size.Empty;
                parent.Controls.Add(child);
                parent.CreateControl();
                Assert.Throws<InvalidOperationException>(() => ScreenCapture.CaptureWindow(child.Handle));
            }
        }

        [TestCase("a.png", "Png")]
        [TestCase("a.PNG", "Png")]
        [TestCase("a.jpg", "Jpeg")]
        [TestCase("a.jpeg", "Jpeg")]
        [TestCase("a.bmp", "Bmp")]
        [TestCase("a.gif", "Gif")]
        [TestCase("a.tif", "Tiff")]
        [TestCase("a.tiff", "Tiff")]
        public void Save_UsesFormatOfExtension(string fileName, string expectedFormat)
        {
            string path = Path.Combine(directory, "sub", fileName);
            using (var bitmap = new Bitmap(20, 10))
            {
                ScreenCapture.Save(bitmap, path);
            }

            using (Image saved = Image.FromFile(path))
            {
                Assert.AreEqual(new Size(20, 10), saved.Size);
                Assert.AreEqual(GetFormat(expectedFormat).Guid, saved.RawFormat.Guid);
            }
        }

        [Test]
        public void Save_CapturedImage_IsOpaqueAndOverwritesExistingFile()
        {
            string path = Path.Combine(directory, "capture.png");
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(path, new byte[1024 * 1024]);

            Color expected;
            using (Bitmap bitmap = ScreenCapture.CaptureRectangle(new Rectangle(0, 0, 30, 20)))
            {
                expected = bitmap.GetPixel(5, 5);
                ScreenCapture.Save(bitmap, path);
            }

            Assert.IsTrue(new FileInfo(path).Length < 1024 * 1024);
            using (var saved = new Bitmap(path))
            {
                Assert.AreEqual(new Size(30, 20), saved.Size);
                Assert.AreEqual(255, (int)saved.GetPixel(5, 5).A);
                Assert.AreEqual(expected.ToArgb(), saved.GetPixel(5, 5).ToArgb());
            }
        }

        [Test]
        public void Save_InvalidArguments_Throws()
        {
            using (var bitmap = new Bitmap(1, 1))
            {
                string path = Path.Combine(directory, "a.txt");
                Assert.Throws<ArgumentNullException>(() => ScreenCapture.Save(null, "a.png"));
                Assert.Throws<ArgumentNullException>(() => ScreenCapture.Save(bitmap, null));
                Assert.Throws<ArgumentException>(() => ScreenCapture.Save(bitmap, string.Empty));
                Assert.Throws<ArgumentException>(() => ScreenCapture.Save(bitmap, path));
                Assert.Throws<ArgumentException>(() => ScreenCapture.Save(bitmap, Path.Combine(directory, "a")));
                Assert.IsFalse(Directory.Exists(directory));
            }
        }

        [Test]
        public void ScreenCapture_IsInheritable()
        {
            Assert.IsInheritable(typeof(ScreenCapture));
            Assert.AreEqual(ImageFormat.Png, DerivedScreenCapture.GetFormatOf("a.png"));
            using (Form form = ShowForm(new Rectangle(40, 50, 240, 160), TargetColor))
            {
                Assert.AreEqual(form.Size, DerivedScreenCapture.GetSizeOf(form.Handle));
            }
        }

        private static ImageFormat GetFormat(string name)
        {
            return (ImageFormat)typeof(ImageFormat).GetProperty(name).GetValue(null, null);
        }

        /// <summary>
        /// 枠の無い最前面のフォームを表示する。
        /// </summary>
        private static Form ShowForm(Rectangle bounds, Color color)
        {
            var form = new Form();
            form.FormBorderStyle = FormBorderStyle.None;
            form.StartPosition = FormStartPosition.Manual;
            form.ShowInTaskbar = false;
            form.TopMost = true;
            form.BackColor = color;
            form.Bounds = bounds;
            form.Show();
            form.Bounds = bounds;
            form.BringToFront();
            form.Refresh();
            return form;
        }

        /// <summary>
        /// 取得した画像の指定した位置が指定した色になるまで待つ（画面への反映に時間がかかるため）。
        /// </summary>
        private static bool WaitForColor(Func<Bitmap> capture, Point point, Color expected)
        {
            Stopwatch watch = Stopwatch.StartNew();
            do
            {
                Application.DoEvents();
                using (Bitmap bitmap = capture())
                {
                    if (bitmap.GetPixel(point.X, point.Y).ToArgb() == expected.ToArgb())
                    {
                        return true;
                    }
                }

                Thread.Sleep(50);
            }
            while (watch.ElapsedMilliseconds < 5000);

            return false;
        }

        private class DerivedScreenCapture : ScreenCapture
        {
            public static ImageFormat GetFormatOf(string path)
            {
                return GetImageFormat(path);
            }

            public static Size GetSizeOf(IntPtr hWnd)
            {
                return GetWindowSize(hWnd);
            }
        }
    }
}
