using System.Drawing;

namespace CSharpSamples.Tests
{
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
