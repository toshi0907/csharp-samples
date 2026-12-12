using System.Drawing;
using System.Globalization;

namespace CSharpSamples
{
    /// <summary>
    /// モニター 1 台分の情報（解像度、作業領域、色数、リフレッシュレートなど）を表します。
    /// </summary>
    public class ScreenInfo
    {
        /// <summary>
        /// <see cref="ScreenUtility.GetScreens()"/> が返した一覧での位置（0 始まり）を取得または設定します。
        /// </summary>
        public virtual int Index { get; set; }

        /// <summary>
        /// モニターのデバイス名（例: \\.\DISPLAY1）を取得または設定します。
        /// </summary>
        public virtual string DeviceName { get; set; }

        /// <summary>
        /// プライマリ モニターかどうかを取得または設定します。
        /// </summary>
        public virtual bool IsPrimary { get; set; }

        /// <summary>
        /// モニター全体の範囲（仮想画面上の座標）を取得または設定します。
        /// </summary>
        public virtual Rectangle Bounds { get; set; }

        /// <summary>
        /// タスク バーなどを除いた作業領域（仮想画面上の座標）を取得または設定します。
        /// </summary>
        public virtual Rectangle WorkingArea { get; set; }

        /// <summary>
        /// 横の解像度（<see cref="Bounds"/> の幅）を取得します。
        /// </summary>
        public virtual int Width
        {
            get { return Bounds.Width; }
        }

        /// <summary>
        /// 縦の解像度（<see cref="Bounds"/> の高さ）を取得します。
        /// </summary>
        public virtual int Height
        {
            get { return Bounds.Height; }
        }

        /// <summary>
        /// 1 画素あたりのビット数（色数）を取得または設定します。
        /// </summary>
        public virtual int BitsPerPixel { get; set; }

        /// <summary>
        /// 表示設定の横の画素数を取得または設定します。
        /// </summary>
        public virtual int PhysicalWidth { get; set; }

        /// <summary>
        /// 表示設定の縦の画素数を取得または設定します。
        /// </summary>
        public virtual int PhysicalHeight { get; set; }

        /// <summary>
        /// リフレッシュレート（Hz）を取得または設定します。
        /// </summary>
        public virtual int RefreshRate { get; set; }

        /// <summary>
        /// 位置、デバイス名、解像度を表す文字列を返します。
        /// </summary>
        /// <returns>"0: \\.\DISPLAY1 1920x1080 (プライマリ)" の形式の文字列。</returns>
        public override string ToString()
        {
            string text = string.Format(CultureInfo.InvariantCulture, "{0}: {1} {2}x{3}", Index, DeviceName, Width, Height);
            return IsPrimary ? text + " (プライマリ)" : text;
        }
    }
}
