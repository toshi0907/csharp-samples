using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace CommonUtil.Tests
{
    public class ScreenUtilityTests
    {
        // テスト用のモニター配置（左から順に）
        //   Left    : (-1280, 0) 1280x720
        //   Primary : (0, 0) 1920x1080、作業領域は下 40 をタスク バーが占める
        //   Right   : (1920, 0) 1280x1024、作業領域は下 40 をタスク バーが占める
        private ScreenInfo left;
        private ScreenInfo primary;
        private ScreenInfo right;
        private List<ScreenInfo> screens;

        [SetUp]
        public void SetUp()
        {
            left = CreateScreen(0, @"\\.\DISPLAY3", false, new Rectangle(-1280, 0, 1280, 720), new Rectangle(-1280, 0, 1280, 720));
            primary = CreateScreen(1, @"\\.\DISPLAY1", true, new Rectangle(0, 0, 1920, 1080), new Rectangle(0, 0, 1920, 1040));
            right = CreateScreen(2, @"\\.\DISPLAY2", false, new Rectangle(1920, 0, 1280, 1024), new Rectangle(1920, 0, 1280, 984));
            screens = new List<ScreenInfo> { left, primary, right };
        }

        [Test]
        public void GetScreens_ReturnsCurrentScreens()
        {
            IList<ScreenInfo> current = ScreenUtility.GetScreens();

            Assert.AreEqual(ScreenUtility.GetScreenCount(), current.Count);
            Assert.IsTrue(current.Count >= 1, "モニターが 1 台もありません。");
            Assert.AreEqual(current.Count > 1, ScreenUtility.IsMultiScreen());

            int primaryCount = 0;
            for (int i = 0; i < current.Count; i++)
            {
                ScreenInfo screen = current[i];
                Assert.AreEqual(i, screen.Index);
                Assert.IsTrue(!string.IsNullOrEmpty(screen.DeviceName), "デバイス名が空です。");
                Assert.IsTrue(screen.Width > 0 && screen.Height > 0, "解像度が 0 です。");
                Assert.IsTrue(screen.Bounds.Contains(screen.WorkingArea), "作業領域がモニターの範囲を超えています。");
                Assert.IsTrue(ScreenUtility.GetVirtualScreenBounds().Contains(screen.Bounds), "モニターが仮想画面を超えています。");
                Assert.IsTrue(screen.PhysicalWidth >= 0 && screen.PhysicalHeight >= 0 && screen.RefreshRate >= 0);
                if (screen.IsPrimary)
                {
                    primaryCount++;
                }
            }

            Assert.AreEqual(1, primaryCount);
        }

        [Test]
        public void GetPrimaryScreen_ReturnsCurrentPrimaryScreen()
        {
            ScreenInfo screen = ScreenUtility.GetPrimaryScreen();

            Assert.IsTrue(screen != null, "プライマリ モニターを取得できません。");
            Assert.IsTrue(screen.IsPrimary);
            Assert.AreEqual(Screen.PrimaryScreen.DeviceName, screen.DeviceName);
            Assert.AreEqual(Screen.PrimaryScreen.Bounds, screen.Bounds);
        }

        [Test]
        public void GetScreen_CurrentEnvironment_ReturnsScreenOfPointAndControl()
        {
            ScreenInfo primaryScreen = ScreenUtility.GetPrimaryScreen();
            Point center = new Point(primaryScreen.Bounds.Left + (primaryScreen.Width / 2), primaryScreen.Bounds.Top + (primaryScreen.Height / 2));

            Assert.AreEqual(primaryScreen.DeviceName, ScreenUtility.GetScreen(center).DeviceName);
            Assert.AreEqual(primaryScreen.DeviceName, ScreenUtility.GetScreen(new Rectangle(center, new Size(10, 10))).DeviceName);
            Assert.IsTrue(ScreenUtility.IsOnScreen(new Rectangle(center, new Size(10, 10))));

            using (var form = new Form())
            {
                form.StartPosition = FormStartPosition.Manual;
                form.Bounds = new Rectangle(center, new Size(100, 100));
                Assert.AreEqual(primaryScreen.DeviceName, ScreenUtility.GetScreen(form).DeviceName);
            }
        }

        [Test]
        public void GetScreen_NullControl_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => ScreenUtility.GetScreen((Control)null));
        }

        [Test]
        public void GetPrimaryScreen_FromList_ReturnsPrimaryOrFirst()
        {
            Assert.AreEqual(primary, ScreenUtility.GetPrimaryScreen(screens));
            Assert.AreEqual(left, ScreenUtility.GetPrimaryScreen(new List<ScreenInfo> { null, left, right }));
            Assert.AreEqual(null, ScreenUtility.GetPrimaryScreen(new List<ScreenInfo>()));
            Assert.Throws<ArgumentNullException>(() => ScreenUtility.GetPrimaryScreen(null));
        }

        [Test]
        public void GetVirtualScreenBounds_FromList_ReturnsUnion()
        {
            Assert.AreEqual(new Rectangle(-1280, 0, 4480, 1080), ScreenUtility.GetVirtualScreenBounds(screens));
            Assert.AreEqual(Rectangle.Empty, ScreenUtility.GetVirtualScreenBounds(new List<ScreenInfo>()));
            Assert.Throws<ArgumentNullException>(() => ScreenUtility.GetVirtualScreenBounds(null));
        }

        [TestCase(100, 100, 1)]
        [TestCase(-1, 0, 0)]
        [TestCase(1919, 1079, 1)]
        [TestCase(1920, 0, 2)]
        [TestCase(5000, 500, 2)]
        [TestCase(-5000, 100, 0)]
        [TestCase(100, -50, 1)]
        [TestCase(2000, 1050, 2)]
        public void GetScreen_Point_ReturnsContainingOrNearestScreen(int x, int y, int expectedIndex)
        {
            Assert.AreEqual(expectedIndex, ScreenUtility.GetScreen(new Point(x, y), screens).Index);
        }

        [Test]
        public void GetScreen_Point_EmptyOrNullList()
        {
            Assert.AreEqual(null, ScreenUtility.GetScreen(Point.Empty, new List<ScreenInfo>()));
            Assert.Throws<ArgumentNullException>(() => ScreenUtility.GetScreen(Point.Empty, null));
        }

        [Test]
        public void GetScreen_Rectangle_ReturnsScreenWithLargestOverlap()
        {
            // 大部分が右のモニターにある
            Assert.AreEqual(right, ScreenUtility.GetScreen(new Rectangle(1800, 100, 800, 600), screens));

            // 大部分がプライマリ モニターにある
            Assert.AreEqual(primary, ScreenUtility.GetScreen(new Rectangle(1200, 100, 800, 600), screens));

            // 左のモニターとプライマリ モニターにまたがり、左の方が多い
            Assert.AreEqual(left, ScreenUtility.GetScreen(new Rectangle(-700, 100, 800, 600), screens));
        }

        [Test]
        public void GetScreen_Rectangle_NotOnAnyScreen_ReturnsNearestScreen()
        {
            Assert.AreEqual(right, ScreenUtility.GetScreen(new Rectangle(6000, 100, 800, 600), screens));
            Assert.AreEqual(left, ScreenUtility.GetScreen(new Rectangle(-3000, 100, 800, 600), screens));
            Assert.AreEqual(primary, ScreenUtility.GetScreen(new Rectangle(500, 2000, 800, 600), screens));
            Assert.AreEqual(null, ScreenUtility.GetScreen(new Rectangle(0, 0, 10, 10), new List<ScreenInfo>()));
            Assert.Throws<ArgumentNullException>(() => ScreenUtility.GetScreen(Rectangle.Empty, null));
        }

        [Test]
        public void IsOnScreen_ReturnsWhetherAnyPartIsVisible()
        {
            Assert.IsTrue(ScreenUtility.IsOnScreen(new Rectangle(100, 100, 800, 600), screens));
            Assert.IsTrue(ScreenUtility.IsOnScreen(new Rectangle(3100, 900, 800, 600), screens));

            // 右のモニターの下（高さ 1024 より下）の隙間
            Assert.IsFalse(ScreenUtility.IsOnScreen(new Rectangle(2000, 1030, 100, 40), screens));

            // 外したモニターの位置
            Assert.IsFalse(ScreenUtility.IsOnScreen(new Rectangle(6000, 100, 800, 600), screens));

            // 辺が接しているだけ
            Assert.IsFalse(ScreenUtility.IsOnScreen(new Rectangle(3200, 0, 100, 100), screens));

            Assert.IsFalse(ScreenUtility.IsOnScreen(new Rectangle(0, 0, 10, 10), new List<ScreenInfo>()));
            Assert.Throws<ArgumentNullException>(() => ScreenUtility.IsOnScreen(Rectangle.Empty, null));
        }

        [Test]
        public void FitToScreen_MovesWindowIntoWorkingArea()
        {
            // 右のモニターの右下からはみ出している
            Assert.AreEqual(new Rectangle(2400, 384, 800, 600), ScreenUtility.FitToScreen(new Rectangle(2600, 900, 800, 600), screens));

            // 外したモニターの位置にある：最も近い右のモニターに移す
            Assert.AreEqual(new Rectangle(2400, 100, 800, 600), ScreenUtility.FitToScreen(new Rectangle(6000, 100, 800, 600), screens));

            // 作業領域より大きい：作業領域の大きさに縮める
            Assert.AreEqual(new Rectangle(-1280, 0, 1280, 720), ScreenUtility.FitToScreen(new Rectangle(-1500, -100, 2000, 1000), screens));

            // すでに収まっている
            Assert.AreEqual(new Rectangle(100, 100, 800, 600), ScreenUtility.FitToScreen(new Rectangle(100, 100, 800, 600), screens));

            // 一覧が空
            Assert.AreEqual(new Rectangle(1, 2, 3, 4), ScreenUtility.FitToScreen(new Rectangle(1, 2, 3, 4), new List<ScreenInfo>()));
        }

        [Test]
        public void FitToArea_MovesAndShrinks()
        {
            var area = new Rectangle(100, 50, 800, 600);

            Assert.AreEqual(new Rectangle(200, 100, 300, 200), ScreenUtility.FitToArea(new Rectangle(200, 100, 300, 200), area));
            Assert.AreEqual(new Rectangle(600, 450, 300, 200), ScreenUtility.FitToArea(new Rectangle(700, 500, 300, 200), area));
            Assert.AreEqual(new Rectangle(100, 50, 300, 200), ScreenUtility.FitToArea(new Rectangle(-500, -500, 300, 200), area));
            Assert.AreEqual(new Rectangle(100, 50, 800, 600), ScreenUtility.FitToArea(new Rectangle(0, 0, 1000, 1000), area));
            Assert.AreEqual(new Rectangle(100, 450, 800, 200), ScreenUtility.FitToArea(new Rectangle(300, 600, 1000, 200), area));
        }

        [Test]
        public void CenterInArea_ReturnsCenteredBounds()
        {
            Assert.AreEqual(new Rectangle(560, 270, 800, 500), ScreenUtility.CenterInArea(new Size(800, 500), new Rectangle(0, 0, 1920, 1040)));
            Assert.AreEqual(new Rectangle(2160, 192, 800, 600), ScreenUtility.CenterInArea(new Size(800, 600), right.WorkingArea));
            Assert.AreEqual(new Rectangle(-1280, 0, 1280, 720), ScreenUtility.CenterInArea(new Size(2000, 1000), left.WorkingArea));
        }

        [TestCase(5, 5, 15, 15, true)]
        [TestCase(2, 2, 8, 8, true)]
        [TestCase(-5, -5, 15, 15, true)]
        [TestCase(10, 0, 20, 10, true)]
        [TestCase(-10, 0, 0, 10, true)]
        [TestCase(0, 10, 10, 20, true)]
        [TestCase(0, -10, 10, 0, true)]
        [TestCase(10, 10, 20, 20, true)]
        [TestCase(11, 0, 20, 10, false)]
        [TestCase(-10, 0, -1, 10, false)]
        [TestCase(0, 11, 10, 20, false)]
        [TestCase(0, -10, 10, -1, false)]
        public void IsRectOverlap_ReturnsTrueWhenOverlappingOrTouching(int left, int top, int right, int bottom, bool expected)
        {
            Assert.AreEqual(expected, ScreenUtility.IsRectOverlap(0, 0, 10, 10, left, top, right, bottom));
            Assert.AreEqual(expected, ScreenUtility.IsRectOverlap(left, top, right, bottom, 0, 0, 10, 10));
        }

        [Test]
        public void CanBeInheritedButNotInstantiated()
        {
            // static class は継承できないため、protected コンストラクターを持つ通常のクラスにしている
            Assert.IsInheritable(typeof(ScreenUtility));
            Assert.IsFalse(typeof(ScreenUtility).IsAbstract);
            Assert.AreEqual(0, typeof(ScreenUtility).GetConstructors().Length);
        }

        [Test]
        public void DerivedClass_CanCallBaseAndProtectedMethods()
        {
            ScreenInfo info = DerivedScreenUtility.CallCreateScreenInfo(Screen.PrimaryScreen, 5);
            Assert.AreEqual(5, info.Index);
            Assert.AreEqual(Screen.PrimaryScreen.DeviceName, info.DeviceName);
            Assert.AreEqual(Screen.PrimaryScreen.Bounds, info.Bounds);
            Assert.AreEqual(Screen.PrimaryScreen.WorkingArea, info.WorkingArea);
            Assert.AreEqual(Screen.PrimaryScreen.BitsPerPixel, info.BitsPerPixel);
            Assert.IsTrue(info.IsPrimary);
            Assert.Throws<ArgumentNullException>(() => DerivedScreenUtility.CallCreateScreenInfo(null, 0));

            int width;
            int height;
            int refreshRate;
            Assert.IsFalse(DerivedScreenUtility.CallTryGetDisplaySettings(null, out width, out height, out refreshRate));
            Assert.AreEqual(0, width);
            Assert.IsFalse(DerivedScreenUtility.CallTryGetDisplaySettings(@"\\.\NO_SUCH_DISPLAY", out width, out height, out refreshRate));

            Assert.AreEqual(25L, DerivedScreenUtility.CallGetDistanceSquared(new Point(12, 13), new Rectangle(0, 0, 10, 10)));
            Assert.AreEqual(0L, DerivedScreenUtility.CallGetDistanceSquared(new Point(5, 5), new Rectangle(0, 0, 10, 10)));
            Assert.AreEqual(100L, DerivedScreenUtility.CallGetIntersectionArea(new Rectangle(0, 0, 20, 20), new Rectangle(10, 10, 20, 20)));
            Assert.AreEqual(0L, DerivedScreenUtility.CallGetIntersectionArea(new Rectangle(0, 0, 10, 10), new Rectangle(10, 0, 10, 10)));

            Assert.AreEqual(right, DerivedScreenUtility.GetRightmostScreen(screens));
        }

        private static ScreenInfo CreateScreen(int index, string deviceName, bool isPrimary, Rectangle bounds, Rectangle workingArea)
        {
            var screen = new ScreenInfo();
            screen.Index = index;
            screen.DeviceName = deviceName;
            screen.IsPrimary = isPrimary;
            screen.Bounds = bounds;
            screen.WorkingArea = workingArea;
            return screen;
        }

        /// <summary>継承できることを確認するための派生クラス。</summary>
        private sealed class DerivedScreenUtility : ScreenUtility
        {
            public static ScreenInfo CallCreateScreenInfo(Screen screen, int index)
            {
                return CreateScreenInfo(screen, index);
            }

            public static bool CallTryGetDisplaySettings(string deviceName, out int width, out int height, out int refreshRate)
            {
                return TryGetDisplaySettings(deviceName, out width, out height, out refreshRate);
            }

            public static long CallGetDistanceSquared(Point point, Rectangle bounds)
            {
                return GetDistanceSquared(point, bounds);
            }

            public static long CallGetIntersectionArea(Rectangle a, Rectangle b)
            {
                return GetIntersectionArea(a, b);
            }

            /// <summary>基底クラスのメソッドを使って機能を追加する例：最も右にあるモニターを返す。</summary>
            public static ScreenInfo GetRightmostScreen(IEnumerable<ScreenInfo> screens)
            {
                Rectangle all = GetVirtualScreenBounds(screens);
                return GetScreen(new Point(all.Right - 1, all.Top), screens);
            }
        }
    }

    public class ScreenInfoTests
    {
        [Test]
        public void WidthAndHeight_ReturnBoundsSize()
        {
            var screen = new ScreenInfo();
            screen.Bounds = new Rectangle(1920, -200, 1280, 1024);
            Assert.AreEqual(1280, screen.Width);
            Assert.AreEqual(1024, screen.Height);
        }

        [TestCase(0.0, -1280, 40, 0, 0)]
        [TestCase(0.25, -960, 210, 320, 170)]
        [TestCase(1.0, 0, 720, 1280, 680)]
        // 範囲外の割合も、そのまま計算する
        [TestCase(-0.5, -1920, -300, -640, -340)]
        [TestCase(1.5, 640, 1060, 1920, 1020)]
        public void GetByRate_ReturnsPositionAndSizeInWorkingArea(double rate, int left, int top, int width, int height)
        {
            var screen = new ScreenInfo();
            screen.Bounds = new Rectangle(-1280, 0, 1280, 720);
            screen.WorkingArea = new Rectangle(-1280, 40, 1280, 680);
            Assert.AreEqual(left, screen.GetLeftByRate(rate));
            Assert.AreEqual(top, screen.GetTopByRate(rate));
            Assert.AreEqual(width, screen.GetWidthByRate(rate));
            Assert.AreEqual(height, screen.GetHeightByRate(rate));
        }

        [Test]
        public void GetByRate_RoundsHalfToEven()
        {
            var screen = new ScreenInfo();
            screen.WorkingArea = new Rectangle(1, 1, 5, 7);
            Assert.AreEqual(4, screen.GetLeftByRate(0.5));   // 3.5
            Assert.AreEqual(4, screen.GetTopByRate(0.5));    // 4.5
            Assert.AreEqual(2, screen.GetWidthByRate(0.5));  // 2.5
            Assert.AreEqual(4, screen.GetHeightByRate(0.5)); // 3.5
        }

        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.NegativeInfinity)]
        [TestCase(1e10)]
        public void GetByRate_NotRepresentableAsInt_Throws(double rate)
        {
            var screen = new ScreenInfo();
            screen.WorkingArea = new Rectangle(0, 0, 1920, 1040);
            Assert.Throws<OverflowException>(() => screen.GetLeftByRate(rate));
            Assert.Throws<OverflowException>(() => screen.GetTopByRate(rate));
            Assert.Throws<OverflowException>(() => screen.GetWidthByRate(rate));
            Assert.Throws<OverflowException>(() => screen.GetHeightByRate(rate));
        }

        [Test]
        public void ToString_ReturnsIndexDeviceNameAndResolution()
        {
            var screen = new ScreenInfo();
            screen.Index = 0;
            screen.DeviceName = @"\\.\DISPLAY1";
            screen.Bounds = new Rectangle(0, 0, 1920, 1080);
            screen.IsPrimary = true;
            Assert.AreEqual(@"0: \\.\DISPLAY1 1920x1080 (プライマリ)", screen.ToString());

            screen.IsPrimary = false;
            Assert.AreEqual(@"0: \\.\DISPLAY1 1920x1080", screen.ToString());
        }

        [Test]
        public void CanBeInherited()
        {
            Assert.IsInheritable(typeof(ScreenInfo));
        }

        [Test]
        public void DerivedClass_CanOverrideProperties()
        {
            ScreenInfo screen = new PhysicalSizeScreenInfo();
            screen.Bounds = new Rectangle(0, 0, 1536, 864);
            screen.PhysicalWidth = 1920;
            screen.PhysicalHeight = 1080;
            Assert.AreEqual(1920, screen.Width);
            Assert.AreEqual(1080, screen.Height);
        }

        /// <summary>解像度として表示設定の画素数を返す派生クラス。</summary>
        private sealed class PhysicalSizeScreenInfo : ScreenInfo
        {
            public override int Width
            {
                get { return PhysicalWidth > 0 ? PhysicalWidth : base.Width; }
            }

            public override int Height
            {
                get { return PhysicalHeight > 0 ? PhysicalHeight : base.Height; }
            }
        }
    }
}
