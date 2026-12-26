// バージョン: 2.2.1（変更点は doc/src/ScreenUtility/index.html の「更新履歴」を参照）

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CommonUtil
{
    /// <summary>
    /// 画面（モニター）の情報を取得するメソッドと、マルチモニターでのウィンドウ配置を助けるメソッドを提供します。
    /// </summary>
    public class ScreenUtility
    {
        /// <summary>
        /// EnumDisplaySettings で現在の表示設定を取得するときのモード番号です。
        /// </summary>
        private const int EnumCurrentSettings = -1;

        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected ScreenUtility()
        {
        }

        /// <summary>
        /// 接続されているモニターの数を取得します。
        /// </summary>
        /// <returns>モニターの数。</returns>
        public static int GetScreenCount()
        {
            return Screen.AllScreens.Length;
        }

        /// <summary>
        /// モニターが 2 台以上接続されているかどうかを判定します。
        /// </summary>
        /// <returns>2 台以上の場合は true。</returns>
        public static bool IsMultiScreen()
        {
            return GetScreenCount() > 1;
        }

        /// <summary>
        /// 接続されているすべてのモニターの情報を取得します。
        /// </summary>
        /// <returns>モニターの情報の一覧。</returns>
        public static IList<ScreenInfo> GetScreens()
        {
            Screen[] screens = Screen.AllScreens;
            var result = new List<ScreenInfo>(screens.Length);
            for (int i = 0; i < screens.Length; i++)
            {
                result.Add(CreateScreenInfo(screens[i], i));
            }

            return result;
        }

        /// <summary>
        /// プライマリ モニターの情報を取得します。
        /// </summary>
        /// <returns>プライマリ モニターの情報。</returns>
        public static ScreenInfo GetPrimaryScreen()
        {
            return GetPrimaryScreen(GetScreens());
        }

        /// <summary>
        /// 一覧からプライマリ モニターを探します。
        /// </summary>
        /// <param name="screens">モニターの一覧。</param>
        /// <returns>プライマリ モニター。</returns>
        public static ScreenInfo GetPrimaryScreen(IEnumerable<ScreenInfo> screens)
        {
            ThrowIfNull(screens, "screens");

            ScreenInfo first = null;
            foreach (ScreenInfo screen in screens)
            {
                if (screen == null)
                {
                    continue;
                }

                if (screen.IsPrimary)
                {
                    return screen;
                }

                if (first == null)
                {
                    first = screen;
                }
            }

            return first;
        }

        /// <summary>
        /// すべてのモニターを含む仮想画面の範囲を取得します。
        /// </summary>
        /// <returns>仮想画面の範囲。</returns>
        public static Rectangle GetVirtualScreenBounds()
        {
            return SystemInformation.VirtualScreen;
        }

        /// <summary>
        /// 一覧のすべてのモニターを含む最小の範囲を求めます。
        /// </summary>
        /// <param name="screens">モニターの一覧。</param>
        /// <returns>すべてのモニターを含む範囲。</returns>
        public static Rectangle GetVirtualScreenBounds(IEnumerable<ScreenInfo> screens)
        {
            ThrowIfNull(screens, "screens");

            bool found = false;
            Rectangle result = Rectangle.Empty;
            foreach (ScreenInfo screen in screens)
            {
                if (screen == null)
                {
                    continue;
                }

                result = found ? Rectangle.Union(result, screen.Bounds) : screen.Bounds;
                found = true;
            }

            return result;
        }

        /// <summary>
        /// 指定した点があるモニターを取得します。
        /// </summary>
        /// <param name="point">仮想画面上の点（例: <see cref="Cursor.Position"/>）。</param>
        /// <returns>モニターの情報。</returns>
        public static ScreenInfo GetScreen(Point point)
        {
            return GetScreen(point, GetScreens());
        }

        /// <summary>
        /// 一覧から、指定した点があるモニターを探します。
        /// </summary>
        /// <param name="point">仮想画面上の点。</param>
        /// <param name="screens">モニターの一覧。</param>
        /// <returns>モニター。</returns>
        public static ScreenInfo GetScreen(Point point, IEnumerable<ScreenInfo> screens)
        {
            ThrowIfNull(screens, "screens");

            ScreenInfo nearest = null;
            long nearestDistance = long.MaxValue;
            foreach (ScreenInfo screen in screens)
            {
                if (screen == null)
                {
                    continue;
                }

                if (screen.Bounds.Contains(point))
                {
                    return screen;
                }

                long distance = GetDistanceSquared(point, screen.Bounds);
                if (distance < nearestDistance)
                {
                    nearest = screen;
                    nearestDistance = distance;
                }
            }

            return nearest;
        }

        /// <summary>
        /// 指定した範囲（ウィンドウの位置と大きさなど）が最も多く重なっているモニターを取得します。
        /// </summary>
        /// <param name="bounds">仮想画面上の範囲。</param>
        /// <returns>モニターの情報。</returns>
        public static ScreenInfo GetScreen(Rectangle bounds)
        {
            return GetScreen(bounds, GetScreens());
        }

        /// <summary>
        /// 一覧から、指定した範囲が最も多く重なっているモニターを探します。
        /// </summary>
        /// <param name="bounds">仮想画面上の範囲。</param>
        /// <param name="screens">モニターの一覧。</param>
        /// <returns>モニター。</returns>
        public static ScreenInfo GetScreen(Rectangle bounds, IEnumerable<ScreenInfo> screens)
        {
            ThrowIfNull(screens, "screens");

            ScreenInfo best = null;
            long bestArea = 0;
            ScreenInfo nearest = null;
            long nearestDistance = long.MaxValue;
            foreach (ScreenInfo screen in screens)
            {
                if (screen == null)
                {
                    continue;
                }

                long area = GetIntersectionArea(bounds, screen.Bounds);
                if (area > bestArea)
                {
                    best = screen;
                    bestArea = area;
                }

                long distance = GetDistanceSquared(bounds, screen.Bounds);
                if (distance < nearestDistance)
                {
                    nearest = screen;
                    nearestDistance = distance;
                }
            }

            return best != null ? best : nearest;
        }

        /// <summary>
        /// コントロール（フォームなど）が表示されているモニターを取得します。
        /// </summary>
        /// <param name="control">コントロール。</param>
        /// <returns>モニターの情報。</returns>
        public static ScreenInfo GetScreen(Control control)
        {
            ThrowIfNull(control, "control");

            Screen screen = Screen.FromControl(control);
            IList<ScreenInfo> screens = GetScreens();
            foreach (ScreenInfo info in screens)
            {
                if (string.Equals(info.DeviceName, screen.DeviceName, StringComparison.OrdinalIgnoreCase))
                {
                    return info;
                }
            }

            return GetScreen(screen.Bounds, screens);
        }

        /// <summary>
        /// 指定した範囲の一部でも、いずれかのモニターに表示されるかどうかを判定します。
        /// </summary>
        /// <param name="bounds">仮想画面上の範囲。</param>
        /// <returns>いずれかのモニターと重なる場合は true。</returns>
        public static bool IsOnScreen(Rectangle bounds)
        {
            return IsOnScreen(bounds, GetScreens());
        }

        /// <summary>
        /// 指定した範囲の一部でも、一覧のいずれかのモニターに表示されるかどうかを判定します。
        /// </summary>
        /// <param name="bounds">仮想画面上の範囲。</param>
        /// <param name="screens">モニターの一覧。</param>
        /// <returns>いずれかのモニターと重なる場合は true。</returns>
        public static bool IsOnScreen(Rectangle bounds, IEnumerable<ScreenInfo> screens)
        {
            ThrowIfNull(screens, "screens");

            foreach (ScreenInfo screen in screens)
            {
                if (screen != null && GetIntersectionArea(bounds, screen.Bounds) > 0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// ウィンドウの範囲を、最も多く重なっているモニターの作業領域に収めます。
        /// </summary>
        /// <param name="bounds">ウィンドウの範囲（仮想画面上の座標）。</param>
        /// <returns>作業領域に収めた範囲。</returns>
        public static Rectangle FitToScreen(Rectangle bounds)
        {
            return FitToScreen(bounds, GetScreens());
        }

        /// <summary>
        /// ウィンドウの範囲を、一覧のうち最も多く重なっているモニターの作業領域に収めます。
        /// </summary>
        /// <param name="bounds">ウィンドウの範囲（仮想画面上の座標）。</param>
        /// <param name="screens">モニターの一覧。</param>
        /// <returns>作業領域に収めた範囲。</returns>
        public static Rectangle FitToScreen(Rectangle bounds, IEnumerable<ScreenInfo> screens)
        {
            ScreenInfo screen = GetScreen(bounds, screens);
            if (screen == null)
            {
                return bounds;
            }

            return FitToArea(bounds, screen.WorkingArea);
        }

        /// <summary>
        /// 範囲が指定した領域に収まるように、位置を移動し、はみ出す場合は大きさを縮めます。
        /// </summary>
        /// <param name="bounds">収める範囲。</param>
        /// <param name="area">収める先の領域（モニターの作業領域など）。</param>
        /// <returns>領域に収めた範囲。</returns>
        public static Rectangle FitToArea(Rectangle bounds, Rectangle area)
        {
            int width = Math.Min(Math.Max(bounds.Width, 0), area.Width);
            int height = Math.Min(Math.Max(bounds.Height, 0), area.Height);
            int x = Clamp(bounds.X, area.Left, area.Right - width);
            int y = Clamp(bounds.Y, area.Top, area.Bottom - height);
            return new Rectangle(x, y, width, height);
        }

        /// <summary>
        /// 指定した大きさの範囲を、領域の中央に置いたときの位置と大きさを求めます。
        /// </summary>
        /// <param name="size">置く範囲の大きさ（ウィンドウの大きさなど）。</param>
        /// <param name="area">置く先の領域（モニターの作業領域など）。</param>
        /// <returns>領域の中央に置いた範囲。</returns>
        public static Rectangle CenterInArea(Size size, Rectangle area)
        {
            int width = Math.Min(Math.Max(size.Width, 0), area.Width);
            int height = Math.Min(Math.Max(size.Height, 0), area.Height);
            int x = area.Left + ((area.Width - width) / 2);
            int y = area.Top + ((area.Height - height) / 2);
            return new Rectangle(x, y, width, height);
        }

        /// <summary>
        /// 2 つの矩形が重なっているかどうかを判定します（境界が接している場合も重なりありとします）。
        /// </summary>
        /// <param name="left1">1 つ目の矩形の左端。</param>
        /// <param name="top1">1 つ目の矩形の上端。</param>
        /// <param name="right1">1 つ目の矩形の右端。</param>
        /// <param name="bottom1">1 つ目の矩形の下端。</param>
        /// <param name="left2">2 つ目の矩形の左端。</param>
        /// <param name="top2">2 つ目の矩形の上端。</param>
        /// <param name="right2">2 つ目の矩形の右端。</param>
        /// <param name="bottom2">2 つ目の矩形の下端。</param>
        /// <returns>重なっている、または境界が接している場合は true。</returns>
        public static bool IsRectOverlap(int left1, int top1, int right1, int bottom1, int left2, int top2, int right2, int bottom2)
        {
            return left1 <= right2 && right1 >= left2 && top1 <= bottom2 && bottom1 >= top2;
        }

        /// <summary>
        /// <see cref="Screen"/> から <see cref="ScreenInfo"/> を作ります。
        /// </summary>
        /// <param name="screen">モニター。</param>
        /// <param name="index">一覧での位置。</param>
        /// <returns>モニターの情報。</returns>
        protected static ScreenInfo CreateScreenInfo(Screen screen, int index)
        {
            ThrowIfNull(screen, "screen");

            var info = new ScreenInfo();
            info.Index = index;
            info.DeviceName = screen.DeviceName;
            info.IsPrimary = screen.Primary;
            info.Bounds = screen.Bounds;
            info.WorkingArea = screen.WorkingArea;
            info.BitsPerPixel = screen.BitsPerPixel;

            int width;
            int height;
            int refreshRate;
            if (TryGetDisplaySettings(screen.DeviceName, out width, out height, out refreshRate))
            {
                info.PhysicalWidth = width;
                info.PhysicalHeight = height;
                info.RefreshRate = refreshRate;
            }

            return info;
        }

        /// <summary>
        /// モニターの現在の表示設定（画素数、リフレッシュレート）を取得します。
        /// </summary>
        /// <param name="deviceName">モニターのデバイス名（例: \\.\DISPLAY1）。</param>
        /// <param name="width">横の画素数。</param>
        /// <param name="height">縦の画素数。</param>
        /// <param name="refreshRate">リフレッシュレート（Hz）。</param>
        /// <returns>取得できた場合は true。</returns>
        protected static bool TryGetDisplaySettings(string deviceName, out int width, out int height, out int refreshRate)
        {
            width = 0;
            height = 0;
            refreshRate = 0;
            if (string.IsNullOrEmpty(deviceName))
            {
                return false;
            }

            var mode = new DEVMODE();
            mode.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
            try
            {
                if (!EnumDisplaySettings(deviceName, EnumCurrentSettings, ref mode))
                {
                    return false;
                }
            }
            catch (EntryPointNotFoundException)
            {
                return false;
            }
            catch (DllNotFoundException)
            {
                return false;
            }

            width = mode.dmPelsWidth;
            height = mode.dmPelsHeight;

            // 0 と 1 は「ハードウェアの既定値」を表すため、取得できなかったものとして扱う
            refreshRate = mode.dmDisplayFrequency > 1 ? mode.dmDisplayFrequency : 0;
            return true;
        }

        /// <summary>
        /// 点と範囲の距離の 2 乗を求めます。
        /// </summary>
        /// <param name="point">点。</param>
        /// <param name="bounds">範囲。</param>
        /// <returns>距離の 2 乗。</returns>
        protected static long GetDistanceSquared(Point point, Rectangle bounds)
        {
            long dx = 0;
            if (point.X < bounds.Left)
            {
                dx = (long)bounds.Left - point.X;
            }
            else if (point.X >= bounds.Right)
            {
                dx = (long)point.X - (bounds.Right - 1);
            }

            long dy = 0;
            if (point.Y < bounds.Top)
            {
                dy = (long)bounds.Top - point.Y;
            }
            else if (point.Y >= bounds.Bottom)
            {
                dy = (long)point.Y - (bounds.Bottom - 1);
            }

            return (dx * dx) + (dy * dy);
        }

        /// <summary>
        /// 2 つの範囲の距離（間の隙間）の 2 乗を求めます。
        /// </summary>
        /// <param name="a">1 つ目の範囲。</param>
        /// <param name="b">2 つ目の範囲。</param>
        /// <returns>距離の 2 乗。</returns>
        protected static long GetDistanceSquared(Rectangle a, Rectangle b)
        {
            long dx = Math.Max(0L, Math.Max((long)a.Left - b.Right, (long)b.Left - a.Right));
            long dy = Math.Max(0L, Math.Max((long)a.Top - b.Bottom, (long)b.Top - a.Bottom));
            return (dx * dx) + (dy * dy);
        }

        /// <summary>
        /// 2 つの範囲が重なっている部分の面積を求めます。
        /// </summary>
        /// <param name="a">1 つ目の範囲。</param>
        /// <param name="b">2 つ目の範囲。</param>
        /// <returns>重なっている部分の面積。</returns>
        protected static long GetIntersectionArea(Rectangle a, Rectangle b)
        {
            long width = Math.Min((long)a.Right, b.Right) - Math.Max((long)a.Left, b.Left);
            long height = Math.Min((long)a.Bottom, b.Bottom) - Math.Max((long)a.Top, b.Top);
            return width > 0 && height > 0 ? width * height : 0;
        }

        /// <summary>
        /// 値を最小値と最大値の間に収めます。
        /// </summary>
        /// <param name="value">値。</param>
        /// <param name="min">最小値。</param>
        /// <param name="max">最大値。</param>
        /// <returns>収めた値。</returns>
        protected static int Clamp(int value, int min, int max)
        {
            if (value > max)
            {
                value = max;
            }

            return value < min ? min : value;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);

#pragma warning disable 0169, 0649

        /// <summary>
        /// Win32 の DEVMODE 構造体（表示設定の部分を使う）です。
        /// </summary>
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmDeviceName;
            public short dmSpecVersion;
            public short dmDriverVersion;
            public short dmSize;
            public short dmDriverExtra;
            public int dmFields;
            public int dmPositionX;
            public int dmPositionY;
            public int dmDisplayOrientation;
            public int dmDisplayFixedOutput;
            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel;
            public int dmPelsWidth;
            public int dmPelsHeight;
            public int dmDisplayFlags;
            public int dmDisplayFrequency;
            public int dmICMMethod;
            public int dmICMIntent;
            public int dmMediaType;
            public int dmDitherType;
            public int dmReserved1;
            public int dmReserved2;
            public int dmPanningWidth;
            public int dmPanningHeight;
        }

#pragma warning restore 0169, 0649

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
    }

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
        /// 作業領域の左端から、幅の指定した割合だけ右へ進んだ位置の X 座標を整数で取得します。
        /// </summary>
        /// <param name="rate">作業領域の幅に対する割合（0.0 ～ 1.0 が作業領域の範囲）。</param>
        /// <returns>仮想画面上の X 座標。</returns>
        public virtual int GetLeftByRate(double rate)
        {
            return Convert.ToInt32(WorkingArea.Left + WorkingArea.Width * rate);
        }

        /// <summary>
        /// 作業領域の上端から、高さの指定した割合だけ下へ進んだ位置の Y 座標を整数で取得します。
        /// </summary>
        /// <param name="rate">作業領域の高さに対する割合（0.0 ～ 1.0 が作業領域の範囲）。</param>
        /// <returns>仮想画面上の Y 座標。</returns>
        public virtual int GetTopByRate(double rate)
        {
            return Convert.ToInt32(WorkingArea.Top + WorkingArea.Height * rate);
        }

        /// <summary>
        /// 作業領域の幅に、指定した割合を掛けた大きさを整数で取得します。
        /// </summary>
        /// <param name="rate">作業領域の幅に対する割合（0.0 ～ 1.0 が作業領域の範囲）。</param>
        /// <returns>幅。</returns>
        public virtual int GetWidthByRate(double rate)
        {
            return Convert.ToInt32(WorkingArea.Width * rate);
        }

        /// <summary>
        /// 作業領域の高さに、指定した割合を掛けた大きさを整数で取得します。
        /// </summary>
        /// <param name="rate">作業領域の高さに対する割合（0.0 ～ 1.0 が作業領域の範囲）。</param>
        /// <returns>高さ。</returns>
        public virtual int GetHeightByRate(double rate)
        {
            return Convert.ToInt32(WorkingArea.Height * rate);
        }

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
