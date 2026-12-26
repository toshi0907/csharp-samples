// バージョン: 1.0.1（変更点は doc/src/ScreenCapture/index.html の「更新履歴」を参照）

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CommonUtil
{
    /// <summary>
    /// 画面やウィンドウの画像を取得し、ファイルに保存するメソッドを提供します。
    /// </summary>
    public class ScreenCapture
    {
        /// <summary>
        /// PrintWindow で、DirectX などで描画された内容も含めることを表すフラグです（Windows 8.1 以降）。
        /// </summary>
        private const uint PwRenderFullContent = 0x00000002;

        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected ScreenCapture()
        {
        }

        /// <summary>
        /// すべてのモニターを含む仮想画面全体の画像を取得します。
        /// </summary>
        /// <returns>取得した画像。</returns>
        public static Bitmap CaptureVirtualScreen()
        {
            return CaptureRectangle(SystemInformation.VirtualScreen);
        }

        /// <summary>
        /// 画面の指定した範囲の画像を取得します。
        /// </summary>
        /// <param name="bounds">仮想画面上の範囲。</param>
        /// <returns>範囲と同じ大きさの画像。</returns>
        public static Bitmap CaptureRectangle(Rectangle bounds)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                throw new ArgumentOutOfRangeException("bounds", bounds, "幅と高さが 1 以上の範囲を指定してください。");
            }

            Bitmap bitmap = CreateBitmap(bounds.Size);
            try
            {
                using (Graphics graphics = Graphics.FromImage(bitmap))
                {
                    graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size, CopyPixelOperation.SourceCopy);
                }

                return bitmap;
            }
            catch
            {
                bitmap.Dispose();
                throw;
            }
        }

        /// <summary>
        /// 指定したウィンドウの画像を、他のウィンドウに隠れた部分も含めて取得します。
        /// </summary>
        /// <param name="hWnd">ウィンドウ ハンドル。</param>
        /// <returns>ウィンドウと同じ大きさの画像。</returns>
        public static Bitmap CaptureWindow(IntPtr hWnd)
        {
            Bitmap bitmap = CreateBitmap(GetWindowSize(hWnd));
            try
            {
                using (Graphics graphics = Graphics.FromImage(bitmap))
                {
                    IntPtr hdc = graphics.GetHdc();
                    try
                    {
                        // PwRenderFullContent を使えない Windows では、フラグなしで取得し直す
                        if (!NativeMethods.PrintWindow(hWnd, hdc, PwRenderFullContent) &&
                            !NativeMethods.PrintWindow(hWnd, hdc, 0))
                        {
                            throw new InvalidOperationException("ウィンドウの画像を取得できませんでした。");
                        }
                    }
                    finally
                    {
                        graphics.ReleaseHdc(hdc);
                    }
                }

                return bitmap;
            }
            catch
            {
                bitmap.Dispose();
                throw;
            }
        }

        /// <summary>
        /// 画像を、拡張子に合わせた形式でファイルに保存します。
        /// </summary>
        /// <param name="image">保存する画像。</param>
        /// <param name="path">保存先のパス。</param>
        public static void Save(Image image, string path)
        {
            ThrowIfNull(image, "image");
            ThrowIfNullOrEmpty(path, "path");

            ImageFormat format = GetImageFormat(path);
            using (var stream = new MemoryStream())
            {
                // Image.Save でファイルに直接書くと失敗の原因が分からない例外になるため、変換してから書き込む
                image.Save(stream, format);

                string fullPath = Path.GetFullPath(path);
                Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
                using (var file = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.WriteTo(file);
                }
            }
        }

        /// <summary>
        /// パスの拡張子から画像の形式を求めます。
        /// </summary>
        /// <param name="path">ファイルのパス。</param>
        /// <returns>画像の形式。</returns>
        protected static ImageFormat GetImageFormat(string path)
        {
            ThrowIfNullOrEmpty(path, "path");

            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".png":
                    return ImageFormat.Png;
                case ".jpg":
                case ".jpeg":
                    return ImageFormat.Jpeg;
                case ".bmp":
                    return ImageFormat.Bmp;
                case ".gif":
                    return ImageFormat.Gif;
                case ".tif":
                case ".tiff":
                    return ImageFormat.Tiff;
                default:
                    throw new ArgumentException("拡張子は png、jpg、jpeg、bmp、gif、tif、tiff のどれかを指定してください。", "path");
            }
        }

        /// <summary>
        /// 画像を取得できるウィンドウかを確認し、大きさを取得します。
        /// </summary>
        /// <param name="hWnd">ウィンドウ ハンドル。</param>
        /// <returns>ウィンドウの大きさ。</returns>
        protected static Size GetWindowSize(IntPtr hWnd)
        {
            if (!NativeMethods.IsWindow(hWnd))
            {
                throw new ArgumentException("ウィンドウ ハンドルが無効です。", "hWnd");
            }

            // 最小化中は本来の大きさと内容を取得できない
            if (NativeMethods.IsIconic(hWnd))
            {
                throw new InvalidOperationException("最小化されているウィンドウの画像は取得できません。");
            }

            NativeMethods.RECT rect;
            if (!NativeMethods.GetWindowRect(hWnd, out rect))
            {
                throw new InvalidOperationException("ウィンドウの大きさを取得できませんでした。");
            }

            var size = new Size(rect.Right - rect.Left, rect.Bottom - rect.Top);
            if (size.Width <= 0 || size.Height <= 0)
            {
                throw new InvalidOperationException("大きさが 0 のウィンドウの画像は取得できません。");
            }

            return size;
        }

        /// <summary>
        /// 取得した画像を入れるビットマップを作ります。
        /// </summary>
        private static Bitmap CreateBitmap(Size size)
        {
            // GDI はアルファ値を書き込まないため、透明にならないようにアルファなしの形式にする
            return new Bitmap(size.Width, size.Height, PixelFormat.Format32bppRgb);
        }

        /// <summary>
        /// 値が null の場合に <see cref="ArgumentNullException"/> を投げます。
        /// </summary>
        private static void ThrowIfNull(object value, string paramName)
        {
            if (value == null)
            {
                throw new ArgumentNullException(paramName);
            }
        }

        /// <summary>
        /// 文字列が null または空文字列の場合に例外を投げます。
        /// </summary>
        private static void ThrowIfNullOrEmpty(string value, string paramName)
        {
            ThrowIfNull(value, paramName);
            if (value.Length == 0)
            {
                throw new ArgumentException("空文字列は指定できません。", paramName);
            }
        }

        /// <summary>
        /// user32.dll の関数の宣言です。
        /// </summary>
        private class NativeMethods
        {
            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool IsWindow(IntPtr hWnd);

            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool IsIconic(IntPtr hWnd);

            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);

#pragma warning disable 0649

            /// <summary>
            /// Win32 の RECT 構造体です。
            /// </summary>
            [StructLayout(LayoutKind.Sequential)]
            public struct RECT
            {
                public int Left;
                public int Top;
                public int Right;
                public int Bottom;
            }

#pragma warning restore 0649
        }
    }
}
