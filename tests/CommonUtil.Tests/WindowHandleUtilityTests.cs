using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CommonUtil.Tests
{
    public class WindowHandleUtilityTests
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOPMOST = 0x0008;

        private Form form;

        [SetUp]
        public void SetUp()
        {
            form = new Form();
            form.Text = "WindowHandleUtilityTests " + Guid.NewGuid().ToString("N");
            form.StartPosition = FormStartPosition.Manual;
            form.Bounds = new Rectangle(50, 60, 400, 300);
            form.ShowInTaskbar = false;
            form.Show();
        }

        [TearDown]
        public void TearDown()
        {
            form.Dispose();
        }

        [Test]
        public void GetWindows_ContainsVisibleFormWithTitleAndProcess()
        {
            WindowHandleItem found = FindItem(WindowHandleUtility.GetWindows(), form.Handle);

            Assert.IsTrue(found != null, "表示中のフォームが一覧にありません。");
            Assert.AreEqual(form.Text, found.Title);
            using (Process current = Process.GetCurrentProcess())
            {
                Assert.AreEqual(current.Id, found.ProcessId);
                Assert.AreEqual(current.ProcessName, found.ProcessName);
            }
        }

        [Test]
        public void GetWindows_ExcludesHiddenWindowAndWindowWithoutTitle()
        {
            form.Hide();
            Assert.AreEqual(null, FindItem(WindowHandleUtility.GetWindows(), form.Handle));

            form.Show();
            form.Text = string.Empty;
            Assert.AreEqual(null, FindItem(WindowHandleUtility.GetWindows(), form.Handle));
        }

        [Test]
        public void GetWindows_ReturnsNewListEachTime()
        {
            IList<WindowHandleItem> first = WindowHandleUtility.GetWindows();
            IList<WindowHandleItem> second = WindowHandleUtility.GetWindows();
            Assert.IsFalse(object.ReferenceEquals(first, second));

            int count = first.Count;
            first.Clear();
            Assert.IsTrue(second.Count > 0 || count == 0);
        }

        [Test]
        public void GetActiveWindow_ReturnsConsistentValues()
        {
            IntPtr active = WindowHandleUtility.GetActiveWindowHandle();
            WindowHandleItem item = WindowHandleUtility.GetActiveWindowItem();
            if (item != null)
            {
                Assert.IsTrue(item.Handle != IntPtr.Zero);
            }

            WindowRect rect = WindowHandleUtility.GetActiveWindowRect();
            Assert.IsTrue(rect != null);
            if (active == IntPtr.Zero)
            {
                Assert.AreEqual(0, rect.Width);
            }
        }

        [Test]
        public void GetWindowRect_ReturnsFormBounds()
        {
            WindowRect rect = WindowHandleUtility.GetWindowRect(form.Handle);

            Assert.AreEqual(form.Bounds, rect.ToRectangle());
            Assert.AreEqual(form.Width, rect.Width);
            Assert.AreEqual(form.Height, rect.Height);
            Assert.IsFalse(rect.IsDesktop);
        }

        [Test]
        public void GetWindowRect_InvalidHandle_ReturnsEmpty()
        {
            WindowRect rect = WindowHandleUtility.GetWindowRect(IntPtr.Zero);
            Assert.AreEqual(Rectangle.Empty, rect.ToRectangle());
            Assert.IsFalse(rect.IsDesktop);

            IntPtr handle = form.Handle;
            form.Dispose();
            Assert.AreEqual(Rectangle.Empty, WindowHandleUtility.GetWindowRect(handle).ToRectangle());
        }

        [Test]
        public void GetWindowRect_TaskBar_IsDesktop()
        {
            // CI など、タスク バーが無い環境では確認しない
            IntPtr taskBar = FindWindow("Shell_TrayWnd", null);
            if (taskBar != IntPtr.Zero)
            {
                Assert.IsTrue(WindowHandleUtility.GetWindowRect(taskBar).IsDesktop);
            }
        }

        [Test]
        public void MoveWindow_ChangesBounds()
        {
            Assert.IsTrue(WindowHandleUtility.MoveWindow(form.Handle, 100, 120, 320, 240));
            Assert.AreEqual(new Rectangle(100, 120, 320, 240), WindowHandleUtility.GetWindowRect(form.Handle).ToRectangle());
        }

        [Test]
        public void MoveWindow_MinimizedWindow_RestoresAndMoves()
        {
            WindowHandleUtility.MinimizeWindow(form.Handle);
            Assert.IsTrue(IsIconic(form.Handle));

            Assert.IsTrue(WindowHandleUtility.MoveWindow(form.Handle, 110, 130, 330, 250));
            Assert.IsFalse(IsIconic(form.Handle));
            Assert.AreEqual(new Rectangle(110, 130, 330, 250), WindowHandleUtility.GetWindowRect(form.Handle).ToRectangle());
        }

        [Test]
        public void MoveWindow_InvalidHandle_ReturnsFalse()
        {
            Assert.IsFalse(WindowHandleUtility.MoveWindow(IntPtr.Zero, 0, 0, 100, 100));

            IntPtr handle = form.Handle;
            form.Dispose();
            Assert.IsFalse(WindowHandleUtility.MoveWindow(handle, 0, 0, 100, 100));
        }

        [Test]
        public void SetWindowBounds_ChangesBoundsWithoutActivating()
        {
            using (var front = new Form())
            {
                front.Text = form.Text + " front";
                front.ShowInTaskbar = false;
                front.Show();
                IntPtr active = GetActiveWindow();
                Assert.AreEqual(front.Handle, active);
                Assert.IsTrue(IsInFrontOf(front.Handle, form.Handle));

                Assert.IsTrue(WindowHandleUtility.SetWindowBounds(form.Handle, 100, 120, 320, 240));
                Assert.AreEqual(new Rectangle(100, 120, 320, 240), WindowHandleUtility.GetWindowRect(form.Handle).ToRectangle());
                Assert.AreEqual(active, GetActiveWindow());
                Assert.IsTrue(IsInFrontOf(front.Handle, form.Handle));
            }
        }

        [Test]
        public void SetWindowBounds_InvalidHandle_ReturnsFalse()
        {
            Assert.IsFalse(WindowHandleUtility.SetWindowBounds(IntPtr.Zero, 0, 0, 100, 100));

            IntPtr handle = form.Handle;
            form.Dispose();
            Assert.IsFalse(WindowHandleUtility.SetWindowBounds(handle, 0, 0, 100, 100));
        }

        [Test]
        public void RestoreWindow_RestoresMinimizedAndMaximizedWindow()
        {
            Rectangle bounds = form.Bounds;
            Assert.IsFalse(WindowHandleUtility.RestoreWindow(form.Handle));

            form.WindowState = FormWindowState.Minimized;
            Assert.IsTrue(WindowHandleUtility.RestoreWindow(form.Handle));
            Assert.AreEqual(FormWindowState.Normal, form.WindowState);
            Assert.AreEqual(bounds, form.Bounds);

            form.WindowState = FormWindowState.Maximized;
            Assert.IsTrue(WindowHandleUtility.RestoreWindow(form.Handle));
            Assert.AreEqual(FormWindowState.Normal, form.WindowState);
            Assert.AreEqual(bounds, form.Bounds);
        }

        [Test]
        public void RestoreWindow_InvalidHandle_ReturnsFalse()
        {
            Assert.IsFalse(WindowHandleUtility.RestoreWindow(IntPtr.Zero));

            IntPtr handle = form.Handle;
            form.Dispose();
            Assert.IsFalse(WindowHandleUtility.RestoreWindow(handle));
        }

        [Test]
        public void ActivateWindow_InvalidHandle_ReturnsFalse()
        {
            Assert.IsFalse(WindowHandleUtility.ActivateWindow(IntPtr.Zero));

            // フォアグラウンドにできるかは実行環境によるため、例外にならないことだけを確認する
            Assert.DoesNotThrow(() => WindowHandleUtility.ActivateWindow(form.Handle));
        }

        [Test]
        public void SetTopMost_TogglesTopMostStyle()
        {
            Assert.IsTrue(WindowHandleUtility.SetTopMost(form.Handle, true));
            Assert.IsTrue((GetWindowLong(form.Handle, GWL_EXSTYLE) & WS_EX_TOPMOST) != 0);

            Assert.IsTrue(WindowHandleUtility.SetTopMost(form.Handle, false));
            Assert.IsTrue((GetWindowLong(form.Handle, GWL_EXSTYLE) & WS_EX_TOPMOST) == 0);

            Assert.IsFalse(WindowHandleUtility.SetTopMost(IntPtr.Zero, true));
        }

        [Test]
        public void MinimizeWindow_MinimizesAndIgnoresZero()
        {
            WindowHandleUtility.MinimizeWindow(form.Handle);
            Assert.IsTrue(IsIconic(form.Handle));
            Assert.DoesNotThrow(() => WindowHandleUtility.MinimizeWindow(IntPtr.Zero));
        }

        [Test]
        public void IsHandleValid_ReturnsWhetherWindowExists()
        {
            IntPtr handle = form.Handle;
            Assert.IsTrue(WindowHandleUtility.IsHandleValid(handle));
            Assert.IsFalse(WindowHandleUtility.IsHandleValid(IntPtr.Zero));
            Assert.IsFalse(WindowHandleUtility.IsHandleValid(new IntPtr(-1)));

            form.Dispose();
            Assert.IsFalse(WindowHandleUtility.IsHandleValid(handle));
        }

        [Test]
        public void DebugPrint_WritesProcessNameTitleAndBounds()
        {
            WindowHandleUtility.MoveWindow(form.Handle, 100, 120, 320, 240);
            using (var writer = new StringWriter())
            {
                WindowHandleUtility.DebugPrint(writer);
                string text = writer.ToString();
                Assert.IsTrue(text.Contains("Title:" + form.Text), "フォームのタイトルが出力されていません。");
                Assert.IsTrue(text.Contains("X:100, Y:120, W:320, H:240"), "フォームの位置と大きさが出力されていません。");
            }

            Assert.Throws<ArgumentNullException>(() => WindowHandleUtility.DebugPrint(null));
        }

        [Test]
        public void CanBeInheritedButNotInstantiated()
        {
            Assert.IsInheritable(typeof(WindowHandleUtility));
            Assert.IsFalse(typeof(WindowHandleUtility).IsAbstract);
            Assert.AreEqual(0, typeof(WindowHandleUtility).GetConstructors().Length);
        }

        [Test]
        public void DerivedClass_CanCallProtectedMethods()
        {
            WindowHandleItem item = DerivedWindowHandleUtility.CallCreateWindowHandleItem(form.Handle);
            Assert.IsTrue(item != null);
            Assert.AreEqual(form.Handle, item.Handle);
            Assert.AreEqual(form.Text, item.Title);
            Assert.AreEqual(null, DerivedWindowHandleUtility.CallCreateWindowHandleItem(IntPtr.Zero));

            Assert.AreEqual(form.Text, DerivedWindowHandleUtility.CallGetWindowTitle(form.Handle));
            Assert.AreEqual(string.Empty, DerivedWindowHandleUtility.CallGetWindowTitle(IntPtr.Zero));
            Assert.IsTrue(DerivedWindowHandleUtility.CallGetWindowClassName(form.Handle).StartsWith("WindowsForms10.", StringComparison.Ordinal));
            Assert.AreEqual(string.Empty, DerivedWindowHandleUtility.CallGetWindowClassName(IntPtr.Zero));
            Assert.IsFalse(DerivedWindowHandleUtility.CallIsDesktopWindow(form.Handle));

            using (Process current = Process.GetCurrentProcess())
            {
                Assert.AreEqual(current.ProcessName, DerivedWindowHandleUtility.CallGetProcessName(current.Id));
            }

            Assert.AreEqual(string.Empty, DerivedWindowHandleUtility.CallGetProcessName(-1));

            Assert.AreEqual(form.Handle, DerivedWindowHandleUtility.FindByTitle(form.Text));
            Assert.AreEqual(IntPtr.Zero, DerivedWindowHandleUtility.FindByTitle(Guid.NewGuid().ToString("N")));
        }

        private static WindowHandleItem FindItem(IEnumerable<WindowHandleItem> items, IntPtr handle)
        {
            foreach (WindowHandleItem item in items)
            {
                if (item.Handle == handle)
                {
                    return item;
                }
            }

            return null;
        }

        /// <summary>一覧は手前から順に並ぶので、先に見つかった方を手前とみなす。</summary>
        private static bool IsInFrontOf(IntPtr front, IntPtr back)
        {
            foreach (WindowHandleItem item in WindowHandleUtility.GetWindows())
            {
                if (item.Handle == front || item.Handle == back)
                {
                    return item.Handle == front;
                }
            }

            return false;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        /// <summary>継承できることを確認するための派生クラス。</summary>
        private sealed class DerivedWindowHandleUtility : WindowHandleUtility
        {
            public static WindowHandleItem CallCreateWindowHandleItem(IntPtr hWnd)
            {
                return CreateWindowHandleItem(hWnd);
            }

            public static string CallGetWindowTitle(IntPtr hWnd)
            {
                return GetWindowTitle(hWnd);
            }

            public static string CallGetWindowClassName(IntPtr hWnd)
            {
                return GetWindowClassName(hWnd);
            }

            public static bool CallIsDesktopWindow(IntPtr hWnd)
            {
                return IsDesktopWindow(hWnd);
            }

            public static string CallGetProcessName(int processId)
            {
                return GetProcessName(processId);
            }

            /// <summary>基底クラスのメソッドを使って機能を追加する例：タイトルが一致するウィンドウを探す。</summary>
            public static IntPtr FindByTitle(string title)
            {
                foreach (WindowHandleItem item in GetWindows())
                {
                    if (item.Title == title)
                    {
                        return item.Handle;
                    }
                }

                return IntPtr.Zero;
            }
        }
    }

    public class WindowHandleItemTests
    {
        [Test]
        public void ToString_ReturnsProcessNameAndTitle()
        {
            var item = new WindowHandleItem();
            item.ProcessName = "notepad";
            item.Title = "無題 - メモ帳";
            Assert.AreEqual("notepad: 無題 - メモ帳", item.ToString());
        }

        [Test]
        public void CanBeInherited()
        {
            Assert.IsInheritable(typeof(WindowHandleItem));
        }

        [Test]
        public void DerivedClass_CanOverrideMembers()
        {
            WindowHandleItem item = new TitleOnlyWindowHandleItem();
            item.ProcessName = "notepad";
            item.Title = "メモ";
            Assert.AreEqual("メモ", item.ToString());
        }

        /// <summary>タイトルだけを文字列にする派生クラス。</summary>
        private sealed class TitleOnlyWindowHandleItem : WindowHandleItem
        {
            public override string ToString()
            {
                return Title;
            }
        }
    }

    public class WindowRectTests
    {
        [Test]
        public void WidthHeightAndRectangle_AreCalculatedFromEdges()
        {
            var rect = new WindowRect();
            rect.Left = -100;
            rect.Top = 20;
            rect.Right = 700;
            rect.Bottom = 620;

            Assert.AreEqual(800, rect.Width);
            Assert.AreEqual(600, rect.Height);
            Assert.AreEqual(new Rectangle(-100, 20, 800, 600), rect.ToRectangle());
            Assert.AreEqual("X:-100, Y:20, W:800, H:600", rect.ToString());
        }

        [Test]
        public void Default_IsEmpty()
        {
            var rect = new WindowRect();
            Assert.AreEqual(Rectangle.Empty, rect.ToRectangle());
            Assert.IsFalse(rect.IsDesktop);
        }

        [Test]
        public void CanBeInherited()
        {
            Assert.IsInheritable(typeof(WindowRect));
        }

        [Test]
        public void DerivedClass_CanOverrideMembers()
        {
            WindowRect rect = new NonNegativeWindowRect();
            rect.Left = 10;
            rect.Right = 5;
            Assert.AreEqual(0, rect.Width);
        }

        /// <summary>幅と高さが負にならない派生クラス。</summary>
        private sealed class NonNegativeWindowRect : WindowRect
        {
            public override int Width
            {
                get { return Math.Max(0, base.Width); }
            }

            public override int Height
            {
                get { return Math.Max(0, base.Height); }
            }
        }
    }
}
