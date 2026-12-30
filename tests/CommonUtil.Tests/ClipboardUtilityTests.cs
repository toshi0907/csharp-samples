using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace CommonUtil.Tests
{
    public class ClipboardUtilityTests
    {
        [SetUp]
        public void SetUp()
        {
            ClipboardUtility.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            ClipboardUtility.Clear();
        }

        [Test]
        public void SetText_CanBeReadBack()
        {
            string text = "日本語 abc\r\n2 行目\t😀";
            ClipboardUtility.SetText(text);

            Assert.IsTrue(ClipboardUtility.ContainsText());
            Assert.IsFalse(ClipboardUtility.ContainsImage());
            Assert.IsFalse(ClipboardUtility.ContainsFileDropList());
            Assert.AreEqual(text, ClipboardUtility.GetText());
            Assert.AreEqual(text, Clipboard.GetText());

            string actual;
            Assert.IsTrue(ClipboardUtility.TryGetText(out actual));
            Assert.AreEqual(text, actual);
        }

        [Test]
        public void GetText_ReadsTextSetByStandardClipboard()
        {
            Clipboard.SetText("標準のクラスで設定");
            Assert.AreEqual("標準のクラスで設定", ClipboardUtility.GetText());

            // コピーせずに設定したデータ（遅延レンダリング）も読み取れる
            Clipboard.SetDataObject("遅延", false);
            Assert.AreEqual("遅延", ClipboardUtility.GetText());
        }

        [Test]
        public void Get_ReadsFormatsConvertedByWindows()
        {
            // ANSI テキストだけ、DIB だけのデータも、Windows が変換した形式で読み取れる
            var text = new DataObject();
            text.SetData(DataFormats.Text, false, "abc");
            Clipboard.SetDataObject(text, true);
            Assert.IsTrue(ClipboardUtility.ContainsText());
            Assert.AreEqual("abc", ClipboardUtility.GetText());

            // 1×1 ピクセル、24 ビットの赤（BITMAPINFOHEADER と画素）
            var dib = new byte[44];
            dib[0] = 40;
            dib[4] = 1;
            dib[8] = 1;
            dib[12] = 1;
            dib[14] = 24;
            dib[42] = 255;
            var image = new DataObject();
            image.SetData(DataFormats.Dib, false, new MemoryStream(dib));
            Clipboard.SetDataObject(image, true);
            Assert.IsTrue(ClipboardUtility.ContainsImage());
            using (var bitmap = new Bitmap(ClipboardUtility.GetImage()))
            {
                Assert.AreEqual(Color.Red.ToArgb(), bitmap.GetPixel(0, 0).ToArgb());
            }
        }

        [Test]
        public void SetImage_CanBeReadBack()
        {
            using (Bitmap bitmap = CreateBitmap())
            {
                ClipboardUtility.SetImage(bitmap);
            }

            Assert.IsTrue(ClipboardUtility.ContainsImage());
            Assert.IsFalse(ClipboardUtility.ContainsText());
            using (Image image = ClipboardUtility.GetImage())
            {
                AssertImage(image);
            }

            Image actual;
            Assert.IsTrue(ClipboardUtility.TryGetImage(out actual));
            using (actual)
            {
                AssertImage(actual);
            }
        }

        [Test]
        public void SetImage_ConvertsMetafileOnWhiteBackground()
        {
            using (Bitmap reference = new Bitmap(1, 1))
            using (Graphics referenceGraphics = Graphics.FromImage(reference))
            {
                IntPtr hdc = referenceGraphics.GetHdc();
                try
                {
                    using (var metafile = new Metafile(hdc, new Rectangle(0, 0, 20, 10), MetafileFrameUnit.Pixel, EmfType.EmfOnly))
                    {
                        using (Graphics graphics = Graphics.FromImage(metafile))
                        {
                            graphics.FillRectangle(Brushes.Red, 0, 0, 10, 10);
                        }

                        ClipboardUtility.SetImage(metafile);
                    }
                }
                finally
                {
                    referenceGraphics.ReleaseHdc(hdc);
                }
            }

            using (Image image = ClipboardUtility.GetImage())
            {
                Assert.IsTrue(image != null, "画像が設定されていません。");
                using (var bitmap = new Bitmap(image))
                {
                    Assert.AreEqual(Color.Red.ToArgb(), bitmap.GetPixel(1, bitmap.Height / 2).ToArgb());
                    Assert.AreEqual(Color.White.ToArgb(), bitmap.GetPixel(bitmap.Width - 1, bitmap.Height / 2).ToArgb());
                }
            }
        }

        [Test]
        public void SetImage_FillsTransparentPixelsWithWhite()
        {
            using (var transparent = new Bitmap(2, 2, PixelFormat.Format32bppArgb))
            {
                transparent.SetPixel(0, 0, Color.Red);
                ClipboardUtility.SetImage(transparent);
            }

            using (var bitmap = new Bitmap(ClipboardUtility.GetImage()))
            {
                Assert.AreEqual(Color.Red.ToArgb(), bitmap.GetPixel(0, 0).ToArgb());
                Assert.AreEqual(Color.White.ToArgb(), bitmap.GetPixel(1, 1).ToArgb());
            }
        }

        [Test]
        public void SetFileDropList_CanBeReadBack()
        {
            string first = Path.Combine(Path.GetTempPath(), "日本語 1.txt");
            string second = Path.Combine(Path.GetTempPath(), "2.txt");
            ClipboardUtility.SetFileDropList(new[] { first, second });

            Assert.IsTrue(ClipboardUtility.ContainsFileDropList());
            Assert.IsFalse(ClipboardUtility.ContainsText());
            Assert.SequenceEqual(new[] { first, second }, ClipboardUtility.GetFileDropList());
            Assert.SequenceEqual(new[] { first, second }, Clipboard.GetFileDropList());

            IList<string> actual;
            Assert.IsTrue(ClipboardUtility.TryGetFileDropList(out actual));
            Assert.SequenceEqual(new[] { first, second }, actual);
        }

        [Test]
        public void SetFileDropList_ConvertsToFullPath()
        {
            ClipboardUtility.SetFileDropList(new[] { "relative.txt" });
            Assert.SequenceEqual(new[] { Path.GetFullPath("relative.txt") }, ClipboardUtility.GetFileDropList());
        }

        [Test]
        public void Set_DisablesCloudUpload()
        {
            ClipboardUtility.SetText("abc");
            AssertCloudUploadDisabled();

            ClipboardUtility.SetFileDropList(new[] { "relative.txt" });
            AssertCloudUploadDisabled();

            using (Bitmap bitmap = CreateBitmap())
            {
                ClipboardUtility.SetImage(bitmap);
            }

            AssertCloudUploadDisabled();

            DerivedClipboardUtility.SetHtml("<b>abc</b>");
            AssertCloudUploadDisabled();
        }

        [Test]
        public void TrySet_ReturnsTrueAndSetsData()
        {
            Assert.IsTrue(ClipboardUtility.TrySetText("abc"));
            Assert.AreEqual("abc", ClipboardUtility.GetText());

            string path = Path.Combine(Path.GetTempPath(), "a.txt");
            Assert.IsTrue(ClipboardUtility.TrySetFileDropList(new[] { path }));
            Assert.SequenceEqual(new[] { path }, ClipboardUtility.GetFileDropList());

            using (Bitmap bitmap = CreateBitmap())
            {
                Assert.IsTrue(ClipboardUtility.TrySetImage(bitmap));
            }

            using (Image image = ClipboardUtility.GetImage())
            {
                AssertImage(image);
            }

            Assert.IsTrue(ClipboardUtility.TryClear());
            Assert.IsFalse(ClipboardUtility.ContainsImage());
        }

        [Test]
        public void Get_ReturnsEmptyValueWhenNoData()
        {
            Assert.IsFalse(ClipboardUtility.ContainsText());
            Assert.IsFalse(ClipboardUtility.ContainsImage());
            Assert.IsFalse(ClipboardUtility.ContainsFileDropList());
            Assert.AreEqual(string.Empty, ClipboardUtility.GetText());
            Assert.AreEqual(null, ClipboardUtility.GetImage());
            Assert.IsEmpty(ClipboardUtility.GetFileDropList());

            // 読み取りはできているので、データが無くても true を返す
            string text;
            Image image;
            IList<string> paths;
            Assert.IsTrue(ClipboardUtility.TryGetText(out text));
            Assert.AreEqual(string.Empty, text);
            Assert.IsTrue(ClipboardUtility.TryGetImage(out image));
            Assert.AreEqual(null, image);
            Assert.IsTrue(ClipboardUtility.TryGetFileDropList(out paths));
            Assert.IsEmpty(paths);
        }

        [Test]
        public void Clear_RemovesData()
        {
            ClipboardUtility.SetText("abc");
            ClipboardUtility.Clear();
            Assert.IsFalse(ClipboardUtility.ContainsText());
            Assert.AreEqual(string.Empty, ClipboardUtility.GetText());
        }

        [Test]
        public void InvalidArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => ClipboardUtility.SetText(null));
            Assert.Throws<ArgumentException>(() => ClipboardUtility.SetText(string.Empty));
            Assert.Throws<ArgumentNullException>(() => ClipboardUtility.SetImage(null));
            Assert.Throws<ArgumentNullException>(() => ClipboardUtility.SetFileDropList(null));
            Assert.Throws<ArgumentException>(() => ClipboardUtility.SetFileDropList(new string[0]));
            Assert.Throws<ArgumentNullException>(() => ClipboardUtility.SetFileDropList(new string[] { null }));
            Assert.Throws<ArgumentException>(() => ClipboardUtility.SetFileDropList(new[] { string.Empty }));
            Assert.Throws<ArgumentOutOfRangeException>(() => ClipboardUtility.GetText(-1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => ClipboardUtility.Clear(0, -1));

            // Try～ も引数の誤りは例外で知らせる
            Assert.Throws<ArgumentNullException>(() => ClipboardUtility.TrySetText(null));
            Assert.Throws<ArgumentOutOfRangeException>(() => ClipboardUtility.TryClear(-1, 0));
            using (Bitmap bitmap = CreateBitmap())
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => ClipboardUtility.SetImage(bitmap, -1, 0));
                Assert.Throws<ArgumentOutOfRangeException>(() => ClipboardUtility.TrySetImage(bitmap, 0, -1));
            }
        }

        [Test]
        public void WhileInUse_ThrowsOrReturnsFalse()
        {
            ClipboardUtility.SetText("abc");
            string[] paths = { Path.GetTempPath() };
            using (Bitmap bitmap = CreateBitmap())
            using (new ClipboardHolder(Timeout.Infinite))
            {
                Assert.Throws<ExternalException>(() => ClipboardUtility.GetText(1, 10));
                Assert.Throws<ExternalException>(() => ClipboardUtility.GetImage(1, 10));
                Assert.Throws<ExternalException>(() => ClipboardUtility.GetFileDropList(1, 10));
                Assert.Throws<ExternalException>(() => ClipboardUtility.SetText("def", 1, 10));
                Assert.Throws<ExternalException>(() => ClipboardUtility.SetImage(bitmap, 1, 10));
                Assert.Throws<ExternalException>(() => ClipboardUtility.SetFileDropList(paths, 1, 10));
                Assert.Throws<ExternalException>(() => ClipboardUtility.Clear(1, 10));

                string text;
                Image image;
                IList<string> list;
                Assert.IsFalse(ClipboardUtility.TryGetText(out text, 1, 10));
                Assert.AreEqual(string.Empty, text);
                Assert.IsFalse(ClipboardUtility.TryGetImage(out image, 1, 10));
                Assert.AreEqual(null, image);
                Assert.IsFalse(ClipboardUtility.TryGetFileDropList(out list, 1, 10));
                Assert.IsEmpty(list);
                Assert.IsFalse(ClipboardUtility.TrySetText("def", 1, 10));
                Assert.IsFalse(ClipboardUtility.TrySetImage(bitmap, 1, 10));
                Assert.IsFalse(ClipboardUtility.TrySetFileDropList(paths, 1, 10));
                Assert.IsFalse(ClipboardUtility.TryClear(1, 10));

                Assert.Throws<ExternalException>(() => ClipboardUtility.ContainsText());
            }

            Assert.AreEqual("abc", ClipboardUtility.GetText());
        }

        [Test]
        public void ReleasedDuringRetry_Succeeds()
        {
            using (new ClipboardHolder(200))
            {
                ClipboardUtility.SetText("abc", 100, 50);
            }

            using (new ClipboardHolder(200))
            {
                Assert.AreEqual("abc", ClipboardUtility.GetText(100, 50));
            }
        }

        [Test]
        public void MtaThread_CanGetAndClearButCannotSet()
        {
            ClipboardUtility.SetText("abc");
            string text = null;
            bool contains = false;
            Exception busyError = null;
            Exception setError = null;
            Exception error = null;
            var thread = new Thread(() =>
            {
                try
                {
                    contains = ClipboardUtility.ContainsText();
                    text = ClipboardUtility.GetText();
                    using (new ClipboardHolder(Timeout.Infinite))
                    {
                        try
                        {
                            ClipboardUtility.GetText(0, 0);
                        }
                        catch (ExternalException ex)
                        {
                            busyError = ex;
                        }
                    }

                    try
                    {
                        ClipboardUtility.TrySetText("def");
                    }
                    catch (ThreadStateException ex)
                    {
                        setError = ex;
                    }

                    ClipboardUtility.Clear();
                }
                catch (Exception ex)
                {
                    error = ex;
                }
            });
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
            thread.Join();

            Assert.AreEqual(null, error);
            Assert.IsTrue(contains);
            Assert.AreEqual("abc", text);
            Assert.IsTrue(busyError != null, "ExternalException が投げられませんでした。");
            Assert.IsTrue(setError != null, "ThreadStateException が投げられませんでした。");
            Assert.IsFalse(ClipboardUtility.ContainsText());
        }

        [Test]
        public void MtaThread_DoesNotRaiseApplicationExit()
        {
            int count = 0;
            EventHandler handler = (sender, e) => count++;
            Application.ApplicationExit += handler;
            try
            {
                RunInMta(() =>
                {
                    ClipboardUtility.ContainsText();
                    ClipboardUtility.Clear();
                });
            }
            finally
            {
                Application.ApplicationExit -= handler;
            }

            Assert.AreEqual(0, count);
        }

        [Test]
        public void MtaThread_InterruptedWhileWaiting_CompletesBeforeReturning()
        {
            bool completed = false;
            bool completedOnReturn = false;
            bool interrupted = false;
            RunInMta(() =>
            {
                Thread.CurrentThread.Interrupt();
                DerivedClipboardUtility.RunAction(() =>
                {
                    Thread.Sleep(200);
                    completed = true;
                });
                completedOnReturn = completed;
                try
                {
                    // 割り込みは、処理が終わった後の待機で通知される
                    Thread.Sleep(1);
                }
                catch (ThreadInterruptedException)
                {
                    interrupted = true;
                }
            });

            Assert.IsTrue(interrupted);
            Assert.IsTrue(completedOnReturn);
        }

        [Test]
        public void CanBeInheritedButNotInstantiated()
        {
            Assert.IsInheritable(typeof(ClipboardUtility));
            Assert.IsFalse(typeof(ClipboardUtility).IsAbstract);
            Assert.AreEqual(0, typeof(ClipboardUtility).GetConstructors().Length);
        }

        [Test]
        public void DerivedClass_CanUseProtectedMethods()
        {
            // 最初の実行と再試行 2 回
            Assert.AreEqual(3, DerivedClipboardUtility.CountAttempts(5, 2));
            Assert.AreEqual(3, DerivedClipboardUtility.CountAttempts(2, 5));
            Assert.AreEqual(1, DerivedClipboardUtility.CountAttempts(5, 0));

            // データを読み取れない場合（CLIPBRD_E_BAD_DATA）は再試行しない
            Assert.AreEqual(1, DerivedClipboardUtility.CountBadDataAttempts(5));

            DerivedClipboardUtility.SetHtml("<b>abc</b>");
            Assert.IsTrue(DerivedClipboardUtility.ContainsHtml());
            Assert.IsTrue(DerivedClipboardUtility.GetHtml().Contains("<b>abc</b>"));
            ClipboardUtility.Clear();
            Assert.AreEqual(null, DerivedClipboardUtility.GetHtml());

            // 時間の上限（回数 × 間隔）を超えたら、回数が残っていても再試行しない
            Assert.AreEqual(1, DerivedClipboardUtility.CountSlowReadAttempts(5, 10));
        }

        /// <summary>STA でないスレッドで処理を実行し、発生した例外があれば確認に失敗させる。</summary>
        private static void RunInMta(Action action)
        {
            Exception error = null;
            var thread = new Thread(() =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    error = ex;
                }
            });
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
            thread.Join();
            Assert.AreEqual(null, error);
        }

        private static Bitmap CreateBitmap()
        {
            var bitmap = new Bitmap(3, 2);
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(Color.Red);
            }

            bitmap.SetPixel(2, 1, Color.Blue);
            return bitmap;
        }

        private static void AssertImage(Image image)
        {
            Assert.AreEqual(new Size(3, 2), image.Size);
            using (var bitmap = new Bitmap(image))
            {
                Assert.AreEqual(Color.Red.ToArgb(), bitmap.GetPixel(0, 0).ToArgb());
                Assert.AreEqual(Color.Blue.ToArgb(), bitmap.GetPixel(2, 1).ToArgb());
            }
        }

        private static void AssertCloudUploadDisabled()
        {
            var stream = Clipboard.GetDataObject().GetData("CanUploadToCloudClipboard", false) as MemoryStream;
            Assert.IsTrue(stream != null);

            // クリップボードのメモリは、設定した大きさより大きく確保されることがある
            byte[] value = stream.ToArray();
            Assert.IsTrue(value.Length >= sizeof(int));
            Assert.AreEqual(0, BitConverter.ToInt32(value, 0));
        }

        /// <summary>継承できることを確認するための派生クラス。</summary>
        private sealed class DerivedClipboardUtility : ClipboardUtility
        {
            public static int CountAttempts(int failures, int retryCount)
            {
                int attempts = 0;
                bool succeeded = TryExecute(
                    () =>
                    {
                        attempts++;
                        if (attempts <= failures)
                        {
                            throw new ExternalException();
                        }
                    },
                    retryCount,
                    0);
                Assert.AreEqual(failures <= retryCount, succeeded);
                return attempts;
            }

            public static int CountBadDataAttempts(int retryCount)
            {
                int attempts = 0;
                bool succeeded = TryExecute(
                    () =>
                    {
                        attempts++;
                        throw new ExternalException("読み取れない", unchecked((int)0x800401D3));
                    },
                    retryCount,
                    0);
                Assert.IsFalse(succeeded);
                return attempts;
            }

            public static void RunAction(Action action)
            {
                RunInSta(action);
            }

            public static void SetHtml(string html)
            {
                DataObject data = CreateDataObject();
                data.SetText(html, TextDataFormat.Html);
                WriteDataObject(data, DefaultRetryCount, DefaultRetryInterval);
            }

            public static bool ContainsHtml()
            {
                return ContainsFormat(DataFormats.Html);
            }

            public static string GetHtml()
            {
                return ReadData<string>(DataFormats.Html);
            }

            public static int CountSlowReadAttempts(int retryCount, int retryInterval)
            {
                int attempts = 0;
                Assert.Throws<ExternalException>(() => ExecuteRead(
                    () =>
                    {
                        attempts++;
                        Thread.Sleep(200);
                        throw new ExternalException();
                    },
                    retryCount,
                    retryInterval));
                return attempts;
            }
        }

        /// <summary>別のスレッドのウィンドウでクリップボードを開いたままにし、使用中の状態を作る。</summary>
        private sealed class ClipboardHolder : IDisposable
        {
            private readonly ManualResetEvent opened = new ManualResetEvent(false);
            private readonly ManualResetEvent release = new ManualResetEvent(false);
            private readonly Thread thread;
            private bool succeeded;

            public ClipboardHolder(int holdMilliseconds)
            {
                thread = new Thread(() => Hold(holdMilliseconds));
                thread.IsBackground = true;
                thread.Start();
                opened.WaitOne();
                if (!succeeded)
                {
                    Dispose();
                    throw new InvalidOperationException("テストの準備でクリップボードを開けませんでした。");
                }
            }

            public void Dispose()
            {
                release.Set();
                thread.Join();
                opened.Dispose();
                release.Dispose();
            }

            private void Hold(int holdMilliseconds)
            {
                var window = new NativeWindow();
                window.CreateHandle(new CreateParams());
                try
                {
                    for (int i = 0; i < 50 && !succeeded; i++)
                    {
                        succeeded = OpenClipboard(window.Handle);
                        if (!succeeded)
                        {
                            Thread.Sleep(20);
                        }
                    }

                    opened.Set();
                    if (succeeded)
                    {
                        release.WaitOne(holdMilliseconds);
                        CloseClipboard();
                    }
                }
                finally
                {
                    window.DestroyHandle();
                }
            }

            [DllImport("user32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            private static extern bool OpenClipboard(IntPtr hWndNewOwner);

            [DllImport("user32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            private static extern bool CloseClipboard();
        }
    }
}
