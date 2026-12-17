using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CSharpSamples.Tests
{
    public class NoWheelComboBoxTests
    {
        private const int WheelDelta = 120;
        private const int WM_MOUSEWHEEL = 0x020A;

        [Test]
        public void CanBeInherited()
        {
            Assert.IsInheritable(typeof(NoWheelComboBox));
        }

        [Test]
        public void OnMouseWheel_DoesNotRaiseMouseWheelEvent()
        {
            using (var control = new WheelTestNoWheelComboBox())
            {
                bool raised = false;
                control.MouseWheel += delegate { raised = true; };

                control.RaiseMouseWheel(new MouseEventArgs(MouseButtons.None, 0, 0, 0, WheelDelta));

                Assert.IsFalse(raised);
            }
        }

        [Test]
        public void StandardComboBox_WheelMessage_ChangesSelection()
        {
            // 比較用：通常の ComboBox はホイールで選択項目が変わり、親には転送しないことを確認しておく
            using (var parent = new WheelRecordingPanel())
            using (var control = CreateComboBox(new ComboBox()))
            {
                parent.Controls.Add(control);
                CreateHandles(parent, control);
                control.SelectedIndex = 1;

                SendMouseWheel(control.Handle, WheelDelta);

                Assert.AreNotEqual(1, control.SelectedIndex);
                Assert.AreEqual(0, parent.WheelCount);
            }
        }

        [TestCase(WheelDelta)]
        [TestCase(-WheelDelta)]
        public void WheelMessage_DoesNotChangeSelection_AndIsForwardedToParent(int delta)
        {
            using (var parent = new WheelRecordingPanel())
            using (var control = CreateComboBox(new NoWheelComboBox()))
            {
                parent.Controls.Add(control);
                CreateHandles(parent, control);
                control.SelectedIndex = 1;
                bool selectionChanged = false;
                control.SelectedIndexChanged += delegate { selectionChanged = true; };

                SendMouseWheel(control.Handle, delta);

                Assert.AreEqual(1, control.SelectedIndex);
                Assert.IsFalse(selectionChanged);
                Assert.AreEqual(1, parent.WheelCount);
                Assert.AreEqual(delta, parent.LastDelta);
            }
        }

        [Test]
        public void WheelMessage_WithoutParent_DoesNotChangeSelection()
        {
            using (var control = CreateComboBox(new NoWheelComboBox()))
            {
                IntPtr handle = control.Handle;
                control.SelectedIndex = 1;

                Assert.DoesNotThrow(delegate { SendMouseWheel(handle, WheelDelta); });

                Assert.AreEqual(1, control.SelectedIndex);
            }
        }

        [Test]
        public void SelectedIndex_CanStillBeChanged()
        {
            using (var control = CreateComboBox(new NoWheelComboBox()))
            {
                control.SelectedIndex = 2;
                Assert.AreEqual(2, control.SelectedIndex);
                Assert.AreEqual("C", control.SelectedItem);
            }
        }

        [Test]
        public void ForwardMouseWheel_CanBeOverridden()
        {
            using (var parent = new WheelRecordingPanel())
            using (var control = new CountingNoWheelComboBox())
            {
                CreateComboBox(control);
                parent.Controls.Add(control);
                CreateHandles(parent, control);
                control.SelectedIndex = 1;

                SendMouseWheel(control.Handle, WheelDelta);

                Assert.AreEqual(1, control.ForwardCount);
                Assert.AreEqual(0, parent.WheelCount);
                Assert.AreEqual(1, control.SelectedIndex);
            }
        }

        private static T CreateComboBox<T>(T control) where T : ComboBox
        {
            control.DropDownStyle = ComboBoxStyle.DropDownList;
            control.Items.AddRange(new object[] { "A", "B", "C" });
            return control;
        }

        private static void CreateHandles(Control parent, Control child)
        {
            // 親のハンドルを先に作らないと、子は WinForms の仮置き用ウィンドウの子として作られ、
            // ホイールの転送先が親にならない
            IntPtr parentHandle = parent.Handle;
            Assert.AreEqual(parentHandle, GetParent(child.Handle), "子コントロールのウィンドウが親の子になっていません。");
        }

        private static void SendMouseWheel(IntPtr handle, int delta)
        {
            // wParam の上位ワードがホイールの回転量、下位ワードが押されているキー（なし）
            var wParam = new IntPtr(delta << 16);
            SendMessage(handle, WM_MOUSEWHEEL, wParam, IntPtr.Zero);
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetParent(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        /// <summary>受け取ったホイール操作の回数と回転量を記録するパネル。</summary>
        private sealed class WheelRecordingPanel : Panel
        {
            public int WheelCount { get; private set; }

            public int LastDelta { get; private set; }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                WheelCount++;
                LastDelta = e.Delta;
                base.OnMouseWheel(e);
            }
        }

        /// <summary>保護メンバーの OnMouseWheel をテストから呼ぶためのクラス。</summary>
        private sealed class WheelTestNoWheelComboBox : NoWheelComboBox
        {
            public void RaiseMouseWheel(MouseEventArgs e)
            {
                OnMouseWheel(e);
            }
        }

        /// <summary>ForwardMouseWheel を差し替え、親に転送せずに回数だけ数えるクラス。</summary>
        private sealed class CountingNoWheelComboBox : NoWheelComboBox
        {
            public int ForwardCount { get; private set; }

            protected override void ForwardMouseWheel(ref Message m)
            {
                ForwardCount++;
            }
        }
    }
}
