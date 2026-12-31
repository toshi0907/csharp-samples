using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CommonUtil.Tests
{
    public class BufferedListViewTests
    {
        private const int LVM_GETEXTENDEDLISTVIEWSTYLE = 0x1037;
        private const int LVS_EX_DOUBLEBUFFER = 0x10000;

        [Test]
        public void CanBeInherited()
        {
            Assert.IsInheritable(typeof(BufferedListView));
            using (var control = new DerivedBufferedListView())
            {
                Assert.IsTrue(control.IsDoubleBuffered);
            }
        }

        [Test]
        public void Handle_HasDoubleBufferStyle()
        {
            // 比較用：通常の ListView ではダブル バッファリングが有効にならないことを確認しておく
            using (var standard = new ListView())
            using (var control = new BufferedListView())
            {
                Assert.IsFalse(HasDoubleBufferStyle(standard));
                Assert.IsTrue(HasDoubleBufferStyle(control));
            }
        }

        private static bool HasDoubleBufferStyle(ListView control)
        {
            int style = SendMessage(control.Handle, LVM_GETEXTENDEDLISTVIEWSTYLE, IntPtr.Zero, IntPtr.Zero).ToInt32();
            return (style & LVS_EX_DOUBLEBUFFER) != 0;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        /// <summary>保護メンバーの DoubleBuffered をテストから確認するためのクラス。</summary>
        private sealed class DerivedBufferedListView : BufferedListView
        {
            public bool IsDoubleBuffered
            {
                get { return DoubleBuffered; }
            }
        }
    }
}
