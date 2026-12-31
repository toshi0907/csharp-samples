// バージョン: 1.0.0（変更点は doc/src/ImageUtility/index.html の「更新履歴」を参照）

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;

namespace CommonUtil
{
    /// <summary>
    /// 画像を扱うメソッドを提供します。
    /// </summary>
    public class ImageUtility
    {
        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected ImageUtility()
        {
        }

        /// <summary>
        /// 読み込んだ後にファイルをロックしないように、画像を読み込みます。
        /// </summary>
        /// <param name="path">画像ファイルのパス。</param>
        /// <returns>読み込んだ画像。</returns>
        public static Bitmap LoadWithoutLock(string path)
        {
            ThrowIfNullOrEmpty(path, "path");

            using (var buffer = new MemoryStream())
            {
                using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    file.CopyTo(buffer);
                }

                buffer.Position = 0;
                using (Image image = Image.FromStream(buffer))
                {
                    // Image.FromStream の画像は破棄するまでストリームを必要とするため、独立したコピーを返す
                    return new Bitmap(image);
                }
            }
        }

        /// <summary>
        /// 縦横比を保って、指定した大きさに収まるように縮小した画像を作成します。
        /// </summary>
        /// <param name="image">元の画像。</param>
        /// <param name="maxWidth">幅の上限（ピクセル）。</param>
        /// <param name="maxHeight">高さの上限（ピクセル）。</param>
        /// <returns>縮小した新しい画像。元の画像が収まる場合は同じ大きさのコピー。</returns>
        public static Bitmap CreateThumbnail(Image image, int maxWidth, int maxHeight)
        {
            ThrowIfNull(image, "image");
            Size size = GetFitSize(image.Size, maxWidth, maxHeight);

            var thumbnail = new Bitmap(size.Width, size.Height);
            try
            {
                using (Graphics graphics = Graphics.FromImage(thumbnail))
                {
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    graphics.DrawImage(image, new Rectangle(Point.Empty, size));
                }

                return thumbnail;
            }
            catch
            {
                thumbnail.Dispose();
                throw;
            }
        }

        /// <summary>
        /// 縦横比を保って上限に収まる大きさを求めます。
        /// </summary>
        /// <param name="size">元の大きさ。</param>
        /// <param name="maxWidth">幅の上限（ピクセル）。</param>
        /// <param name="maxHeight">高さの上限（ピクセル）。</param>
        /// <returns>上限に収まる大きさ。幅と高さは 1 以上。</returns>
        protected static Size GetFitSize(Size size, int maxWidth, int maxHeight)
        {
            ThrowIfOutOfRange(maxWidth, 1, int.MaxValue, "maxWidth");
            ThrowIfOutOfRange(maxHeight, 1, int.MaxValue, "maxHeight");
            if (size.Width <= maxWidth && size.Height <= maxHeight)
            {
                return size;
            }

            double scale = Math.Min((double)maxWidth / size.Width, (double)maxHeight / size.Height);
            return new Size(
                Math.Min(maxWidth, Math.Max(1, (int)Math.Round(size.Width * scale))),
                Math.Min(maxHeight, Math.Max(1, (int)Math.Round(size.Height * scale))));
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
        /// 値が範囲（両端を含む）の外の場合に <see cref="ArgumentOutOfRangeException"/> を投げます。
        /// </summary>
        private static void ThrowIfOutOfRange(int value, int min, int max, string paramName)
        {
            if (value < min || value > max)
            {
                throw new ArgumentOutOfRangeException(
                    paramName,
                    value,
                    string.Format("{0} 以上 {1} 以下の値を指定してください。", min, max));
            }
        }
    }
}
