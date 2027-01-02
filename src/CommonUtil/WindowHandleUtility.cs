// バージョン: 1.1.0（変更点は doc/src/WindowHandleUtility/index.html の「更新履歴」を参照）

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace CommonUtil
{
    /// <summary>
    /// ウィンドウ ハンドル（HWND）を使ってウィンドウの列挙、情報の取得、移動、アクティブ化などを行うメソッドを提供します。
    /// </summary>
    public class WindowHandleUtility
    {
        /// <summary>
        /// ShowWindow で最小化や最大化から元の大きさに戻すときの値です。
        /// </summary>
        private const int SwRestore = 9;

        /// <summary>
        /// ShowWindow で最小化するときの値です。
        /// </summary>
        private const int SwMinimize = 6;

        /// <summary>
        /// SetWindowPos で大きさを変えないことを表すフラグです。
        /// </summary>
        private const int SwpNoSize = 0x0001;

        /// <summary>
        /// SetWindowPos で位置を変えないことを表すフラグです。
        /// </summary>
        private const int SwpNoMove = 0x0002;

        /// <summary>
        /// SetWindowPos で Z オーダーを変えないことを表すフラグです。
        /// </summary>
        private const int SwpNoZOrder = 0x0004;

        /// <summary>
        /// SetWindowPos でウィンドウをアクティブにしないことを表すフラグです。
        /// </summary>
        private const int SwpNoActivate = 0x0010;

        /// <summary>
        /// SetWindowPos で最前面に置くときの挿入位置です。
        /// </summary>
        private static readonly IntPtr HwndTopMost = new IntPtr(-1);

        /// <summary>
        /// SetWindowPos で最前面を解除するときの挿入位置です。
        /// </summary>
        private static readonly IntPtr HwndNoTopMost = new IntPtr(-2);

        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected WindowHandleUtility()
        {
        }

        /// <summary>
        /// 現在アクティブな（フォアグラウンドの）ウィンドウのハンドルを取得します。
        /// </summary>
        /// <returns>ウィンドウ ハンドル。無い場合は IntPtr.Zero。</returns>
        public static IntPtr GetActiveWindowHandle()
        {
            return NativeMethods.GetForegroundWindow();
        }

        /// <summary>
        /// 表示されていてタイトルを持つトップレベル ウィンドウの一覧を取得します。
        /// </summary>
        /// <returns>ウィンドウの情報の一覧。</returns>
        public static IList<WindowHandleItem> GetWindows()
        {
            var items = new List<WindowHandleItem>();
            NativeMethods.EnumWindowsProc callback = delegate(IntPtr hWnd, IntPtr lParam)
            {
                WindowHandleItem item = CreateWindowHandleItem(hWnd);
                if (item != null)
                {
                    items.Add(item);
                }

                return true;
            };

            NativeMethods.EnumWindows(callback, IntPtr.Zero);

            // 列挙が終わるまでデリゲートがガベージ コレクトされないようにする
            GC.KeepAlive(callback);
            return items;
        }

        /// <summary>
        /// 現在アクティブなウィンドウの情報を取得します。
        /// </summary>
        /// <returns>ウィンドウの情報。表示されていない、またはタイトルが無い場合は null。</returns>
        public static WindowHandleItem GetActiveWindowItem()
        {
            return CreateWindowHandleItem(GetActiveWindowHandle());
        }

        /// <summary>
        /// 現在アクティブなウィンドウの位置と大きさを取得します。
        /// </summary>
        /// <returns>ウィンドウの範囲。</returns>
        public static WindowRect GetActiveWindowRect()
        {
            return GetWindowRect(GetActiveWindowHandle());
        }

        /// <summary>
        /// 指定したウィンドウの位置と大きさを取得します。
        /// </summary>
        /// <param name="hWnd">ウィンドウ ハンドル。</param>
        /// <returns>ウィンドウの範囲。</returns>
        public static WindowRect GetWindowRect(IntPtr hWnd)
        {
            var result = new WindowRect();
            if (hWnd == IntPtr.Zero)
            {
                return result;
            }

            NativeMethods.RECT rect;
            if (!NativeMethods.GetWindowRect(hWnd, out rect))
            {
                return result;
            }

            result.Left = rect.Left;
            result.Top = rect.Top;
            result.Right = rect.Right;
            result.Bottom = rect.Bottom;
            result.IsDesktop = IsDesktopWindow(hWnd);
            return result;
        }

        /// <summary>
        /// ウィンドウを最小化・最大化から元に戻し、位置と大きさを変えて前面に出します。
        /// </summary>
        /// <param name="hWnd">ウィンドウ ハンドル。</param>
        /// <param name="x">左端の X 座標。</param>
        /// <param name="y">上端の Y 座標。</param>
        /// <param name="width">幅。</param>
        /// <param name="height">高さ。</param>
        /// <returns>位置と大きさを変えられた場合は true。</returns>
        public static bool MoveWindow(IntPtr hWnd, int x, int y, int width, int height)
        {
            if (hWnd == IntPtr.Zero)
            {
                return false;
            }

            // 最小化・最大化のままだと位置と大きさが反映されないため、先に同期的に元に戻す
            RestoreWindow(hWnd);

            if (!NativeMethods.MoveWindow(hWnd, x, y, width, height, true))
            {
                return false;
            }

            // 一度最前面にしてから解除し、Z オーダーの先頭に出す
            NativeMethods.SetWindowPos(hWnd, HwndTopMost, 0, 0, 0, 0, SwpNoMove | SwpNoSize);
            NativeMethods.SetWindowPos(hWnd, HwndNoTopMost, 0, 0, 0, 0, SwpNoMove | SwpNoSize);
            ActivateWindow(hWnd);
            return true;
        }

        /// <summary>
        /// Z オーダーとアクティブなウィンドウを変えずに、ウィンドウの位置と大きさを変えます。
        /// </summary>
        /// <param name="hWnd">ウィンドウ ハンドル。</param>
        /// <param name="x">左端の X 座標。</param>
        /// <param name="y">上端の Y 座標。</param>
        /// <param name="width">幅。</param>
        /// <param name="height">高さ。</param>
        /// <returns>位置と大きさの変更を要求できた場合は true。</returns>
        public static bool SetWindowBounds(IntPtr hWnd, int x, int y, int width, int height)
        {
            if (hWnd == IntPtr.Zero)
            {
                return false;
            }

            return NativeMethods.SetWindowPos(hWnd, IntPtr.Zero, x, y, width, height, SwpNoZOrder | SwpNoActivate);
        }

        /// <summary>
        /// ウィンドウが最小化・最大化されている場合に、元に戻します。
        /// </summary>
        /// <param name="hWnd">ウィンドウ ハンドル。</param>
        /// <returns>最小化・最大化されていて、元に戻す操作をした場合は true。</returns>
        public static bool RestoreWindow(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero || (!NativeMethods.IsIconic(hWnd) && !NativeMethods.IsZoomed(hWnd)))
            {
                return false;
            }

            NativeMethods.ShowWindow(hWnd, SwRestore);
            return true;
        }

        /// <summary>
        /// ウィンドウを最小化から元に戻し、アクティブにします。
        /// </summary>
        /// <param name="hWnd">ウィンドウ ハンドル。</param>
        /// <returns>アクティブにできた場合は true。</returns>
        public static bool ActivateWindow(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero)
            {
                return false;
            }

            if (NativeMethods.IsIconic(hWnd))
            {
                NativeMethods.ShowWindowAsync(hWnd, SwRestore);
            }

            return NativeMethods.SetForegroundWindow(hWnd);
        }

        /// <summary>
        /// ウィンドウを最前面に表示するかどうかを切り替えます。
        /// </summary>
        /// <param name="hWnd">ウィンドウ ハンドル。</param>
        /// <param name="isTopMost">最前面に表示する場合は true。</param>
        /// <returns>切り替えられた場合は true。</returns>
        public static bool SetTopMost(IntPtr hWnd, bool isTopMost)
        {
            if (hWnd == IntPtr.Zero)
            {
                return false;
            }

            IntPtr insertAfter = isTopMost ? HwndTopMost : HwndNoTopMost;
            return NativeMethods.SetWindowPos(hWnd, insertAfter, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
        }

        /// <summary>
        /// ウィンドウを最小化します。
        /// </summary>
        /// <param name="hWnd">ウィンドウ ハンドル。</param>
        public static void MinimizeWindow(IntPtr hWnd)
        {
            if (hWnd != IntPtr.Zero)
            {
                NativeMethods.ShowWindow(hWnd, SwMinimize);
            }
        }

        /// <summary>
        /// ウィンドウ ハンドルが既存のウィンドウを指しているかどうかを判定します。
        /// </summary>
        /// <param name="hWnd">ウィンドウ ハンドル。</param>
        /// <returns>既存のウィンドウを指している場合は true。</returns>
        public static bool IsHandleValid(IntPtr hWnd)
        {
            if (hWnd.ToInt64() <= 0)
            {
                return false;
            }

            return NativeMethods.IsWindow(hWnd);
        }

        /// <summary>
        /// ウィンドウの一覧（プロセス名、タイトル、位置と大きさ）をコンソールに書き出します。
        /// </summary>
        public static void DebugPrint()
        {
            DebugPrint(Console.Out);
        }

        /// <summary>
        /// ウィンドウの一覧（プロセス名、タイトル、位置と大きさ）を指定した書き込み先に書き出します。
        /// </summary>
        /// <param name="writer">書き込み先。</param>
        public static void DebugPrint(TextWriter writer)
        {
            ThrowIfNull(writer, "writer");

            foreach (WindowHandleItem item in GetWindows())
            {
                writer.WriteLine(string.Format(CultureInfo.InvariantCulture, "ProcName:{0} Title:{1}", item.ProcessName, item.Title));
                NativeMethods.RECT rect;
                if (NativeMethods.GetWindowRect(item.Handle, out rect))
                {
                    writer.WriteLine(string.Format(
                        CultureInfo.InvariantCulture,
                        "X:{0}, Y:{1}, W:{2}, H:{3}",
                        rect.Left,
                        rect.Top,
                        rect.Right - rect.Left,
                        rect.Bottom - rect.Top));
                }
            }
        }

        /// <summary>
        /// ウィンドウの情報を作ります。
        /// </summary>
        /// <param name="hWnd">ウィンドウ ハンドル。</param>
        /// <returns>ウィンドウの情報。表示されていない、またはタイトルが無い場合は null。</returns>
        protected static WindowHandleItem CreateWindowHandleItem(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero || !NativeMethods.IsWindowVisible(hWnd))
            {
                return null;
            }

            string title = GetWindowTitle(hWnd);
            if (title.Length == 0)
            {
                return null;
            }

            int processId;
            NativeMethods.GetWindowThreadProcessId(hWnd, out processId);

            var item = new WindowHandleItem();
            item.Handle = hWnd;
            item.Title = title;
            item.ProcessId = processId;
            item.ProcessName = GetProcessName(processId);
            return item;
        }

        /// <summary>
        /// ウィンドウのタイトルを取得します。
        /// </summary>
        /// <param name="hWnd">ウィンドウ ハンドル。</param>
        /// <returns>タイトル。無い場合は空文字列。</returns>
        protected static string GetWindowTitle(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero)
            {
                return string.Empty;
            }

            int length = NativeMethods.GetWindowTextLength(hWnd);
            if (length <= 0)
            {
                return string.Empty;
            }

            var title = new StringBuilder(length + 1);
            NativeMethods.GetWindowText(hWnd, title, title.Capacity);
            return title.ToString();
        }

        /// <summary>
        /// ウィンドウのクラス名を取得します。
        /// </summary>
        /// <param name="hWnd">ウィンドウ ハンドル。</param>
        /// <returns>クラス名。取得できない場合は空文字列。</returns>
        protected static string GetWindowClassName(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero)
            {
                return string.Empty;
            }

            // クラス名は最大 256 文字
            var className = new StringBuilder(257);
            int length = NativeMethods.GetClassName(hWnd, className, className.Capacity);
            return length > 0 ? className.ToString() : string.Empty;
        }

        /// <summary>
        /// ウィンドウがデスクトップまたはタスク バーかどうかを判定します。
        /// </summary>
        /// <param name="hWnd">ウィンドウ ハンドル。</param>
        /// <returns>デスクトップまたはタスク バーの場合は true。</returns>
        protected static bool IsDesktopWindow(IntPtr hWnd)
        {
            string className = GetWindowClassName(hWnd);
            return className == "Progman" || className == "Shell_TrayWnd";
        }

        /// <summary>
        /// プロセス ID からプロセス名を取得します。
        /// </summary>
        /// <param name="processId">プロセス ID。</param>
        /// <returns>プロセス名。プロセスが終了しているなど取得できない場合は空文字列。</returns>
        protected static string GetProcessName(int processId)
        {
            try
            {
                using (Process process = Process.GetProcessById(processId))
                {
                    return process.ProcessName;
                }
            }
            catch (ArgumentException)
            {
                return string.Empty;
            }
            catch (InvalidOperationException)
            {
                return string.Empty;
            }
            catch (Win32Exception)
            {
                return string.Empty;
            }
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
        /// user32.dll の関数の宣言です。
        /// </summary>
        private class NativeMethods
        {
            public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

            [DllImport("user32.dll")]
            public static extern IntPtr GetForegroundWindow();

            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

            [DllImport("user32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

            [DllImport("user32.dll", CharSet = CharSet.Unicode)]
            public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool IsWindowVisible(IntPtr hWnd);

            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool IsWindow(IntPtr hWnd);

            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool IsIconic(IntPtr hWnd);

            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool IsZoomed(IntPtr hWnd);

            [DllImport("user32.dll", CharSet = CharSet.Unicode)]
            public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

            [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            public static extern int GetWindowTextLength(IntPtr hWnd);

            [DllImport("user32.dll")]
            public static extern int GetWindowThreadProcessId(IntPtr hWnd, out int lpdwProcessId);

            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool ShowWindowAsync(IntPtr hWnd, int nCmdShow);

            [DllImport("user32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool MoveWindow(IntPtr hWnd, int x, int y, int nWidth, int nHeight, [MarshalAs(UnmanagedType.Bool)] bool bRepaint);

            [DllImport("user32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, int uFlags);

            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool SetForegroundWindow(IntPtr hWnd);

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

    /// <summary>
    /// ウィンドウ 1 つ分の情報（ハンドル、タイトル、プロセス）を表します。
    /// </summary>
    public class WindowHandleItem
    {
        /// <summary>
        /// ウィンドウ ハンドルを取得または設定します。
        /// </summary>
        public virtual IntPtr Handle { get; set; }

        /// <summary>
        /// ウィンドウのタイトルを取得または設定します。
        /// </summary>
        public virtual string Title { get; set; }

        /// <summary>
        /// ウィンドウを作ったプロセスの ID を取得または設定します。
        /// </summary>
        public virtual int ProcessId { get; set; }

        /// <summary>
        /// ウィンドウを作ったプロセスの名前（拡張子なし）を取得または設定します。
        /// </summary>
        public virtual string ProcessName { get; set; }

        /// <summary>
        /// プロセス名とタイトルを表す文字列を返します。
        /// </summary>
        /// <returns>"notepad: タイトル なし - メモ帳" の形式の文字列。</returns>
        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "{0}: {1}", ProcessName, Title);
        }
    }

    /// <summary>
    /// ウィンドウの位置と大きさ（画面座標の左・上・右・下）を表します。
    /// </summary>
    public class WindowRect
    {
        /// <summary>
        /// 左端の X 座標を取得または設定します。
        /// </summary>
        public virtual int Left { get; set; }

        /// <summary>
        /// 上端の Y 座標を取得または設定します。
        /// </summary>
        public virtual int Top { get; set; }

        /// <summary>
        /// 右端の X 座標（範囲に含まない）を取得または設定します。
        /// </summary>
        public virtual int Right { get; set; }

        /// <summary>
        /// 下端の Y 座標（範囲に含まない）を取得または設定します。
        /// </summary>
        public virtual int Bottom { get; set; }

        /// <summary>
        /// ウィンドウがデスクトップまたはタスク バーかどうかを取得または設定します。
        /// </summary>
        public virtual bool IsDesktop { get; set; }

        /// <summary>
        /// 幅を取得します。
        /// </summary>
        public virtual int Width
        {
            get { return Right - Left; }
        }

        /// <summary>
        /// 高さを取得します。
        /// </summary>
        public virtual int Height
        {
            get { return Bottom - Top; }
        }

        /// <summary>
        /// <see cref="Rectangle"/> に変換します。
        /// </summary>
        /// <returns>位置と大きさが同じ範囲。</returns>
        public virtual Rectangle ToRectangle()
        {
            return Rectangle.FromLTRB(Left, Top, Right, Bottom);
        }

        /// <summary>
        /// 位置と大きさを表す文字列を返します。
        /// </summary>
        /// <returns>"X:0, Y:0, W:800, H:600" の形式の文字列。</returns>
        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "X:{0}, Y:{1}, W:{2}, H:{3}", Left, Top, Width, Height);
        }
    }
}
