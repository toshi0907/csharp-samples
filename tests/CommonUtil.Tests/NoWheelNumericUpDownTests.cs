using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CommonUtil.Tests
{
    public class NoWheelNumericUpDownTests
    {
        private const int WheelDelta = 120;
        private const int WM_MOUSEWHEEL = 0x020A;

        [Test]
        public void StandardNumericUpDown_WheelChangesValue()
        {
            // 比較用：通常の NumericUpDown はホイールで値が変わることを確認しておく
            using (var control = new WheelTestNumericUpDown())
            {
                control.Value = 5;
                control.RaiseMouseWheel(new HandledMouseEventArgs(MouseButtons.None, 0, 0, 0, WheelDelta));
                Assert.AreNotEqual(5m, control.Value);
            }
        }

        [TestCase(WheelDelta)]
        [TestCase(-WheelDelta)]
        public void Wheel_DoesNotChangeValue(int delta)
        {
            using (var control = new WheelTestNoWheelNumericUpDown())
            {
                control.Value = 5;
                bool valueChanged = false;
                control.ValueChanged += delegate { valueChanged = true; };

                control.RaiseMouseWheel(new HandledMouseEventArgs(MouseButtons.None, 0, 0, 0, delta));

                Assert.AreEqual(5m, control.Value);
                Assert.IsFalse(valueChanged);
            }
        }

        [Test]
        public void OnMouseWheel_LeavesEventUnhandled()
        {
            using (var control = new WheelTestNoWheelNumericUpDown())
            {
                var args = new HandledMouseEventArgs(MouseButtons.None, 0, 0, 0, WheelDelta);
                control.RaiseMouseWheel(args);
                Assert.IsFalse(args.Handled);
            }
        }

        [Test]
        public void CanBeInherited()
        {
            Assert.IsInheritable(typeof(NoWheelNumericUpDown));
        }

        [Test]
        public void UpButton_StillChangesValue()
        {
            using (var control = new NoWheelNumericUpDown())
            {
                control.Value = 5;
                control.UpButton();
                Assert.AreEqual(6m, control.Value);
            }
        }

        [Test]
        public void WheelMessage_IsForwardedToParent()
        {
            // 実際のウィンドウに WM_MOUSEWHEEL を送り、Windows によって親に転送されることを確認する
            using (var parent = new WheelRecordingPanel())
            using (var control = new NoWheelNumericUpDown())
            {
                parent.Controls.Add(control);
                control.Value = 5;

                CreateHandles(parent, control);
                SendMouseWheel(control.Handle, WheelDelta);

                Assert.AreEqual(1, parent.WheelCount);
                Assert.AreEqual(5m, control.Value);
            }
        }

        [Test]
        public void WheelMessageToEditBox_IsForwardedToParent()
        {
            // 入力欄（内部の TextBox）にフォーカスがある場合も、値を変えずに親へ転送されることを確認する
            using (var parent = new WheelRecordingPanel())
            using (var control = new NoWheelNumericUpDown())
            {
                parent.Controls.Add(control);
                control.Value = 5;

                CreateHandles(parent, control);
                Control edit = FindEditBox(control);
                Assert.IsTrue(edit != null, "内部の入力欄が見つかりません。");
                SendMouseWheel(edit.Handle, WheelDelta);

                Assert.AreEqual(1, parent.WheelCount);
                Assert.AreEqual(5m, control.Value);
            }
        }

        [Test]
        public void WheelMessage_DoesNotRaiseMouseWheelEvent()
        {
            using (var parent = new WheelRecordingPanel())
            using (var control = new NoWheelNumericUpDown())
            {
                parent.Controls.Add(control);
                bool raised = false;
                control.MouseWheel += delegate { raised = true; };

                CreateHandles(parent, control);
                SendMouseWheel(control.Handle, WheelDelta);

                Assert.IsFalse(raised);
                Assert.AreEqual(1, parent.WheelCount);
            }
        }

        [Test]
        public void WheelMessage_WithoutParent_DoesNotChangeValue()
        {
            using (var control = new NoWheelNumericUpDown())
            {
                control.Value = 5;
                SendMouseWheel(control.Handle, WheelDelta);
                Assert.AreEqual(5m, control.Value);
            }
        }

        [Test]
        public void ForwardMouseWheel_CanBeOverridden()
        {
            // 派生クラスで転送処理を差し替えられることを確認する
            using (var parent = new WheelRecordingPanel())
            using (var control = new ForwardRecordingNumericUpDown())
            {
                parent.Controls.Add(control);

                CreateHandles(parent, control);
                SendMouseWheel(control.Handle, WheelDelta);

                Assert.AreEqual(1, control.ForwardCount);
                Assert.AreEqual(WheelDelta, control.LastDelta);
                Assert.AreEqual(0, parent.WheelCount);
            }
        }

        [Test]
        public void ForwardMouseWheel_BaseForwardsToParent()
        {
            using (var parent = new WheelRecordingPanel())
            using (var control = new ForwardRecordingNumericUpDown())
            {
                parent.Controls.Add(control);
                control.CallBase = true;

                CreateHandles(parent, control);
                SendMouseWheel(control.Handle, WheelDelta);

                Assert.AreEqual(1, control.ForwardCount);
                Assert.AreEqual(1, parent.WheelCount);
            }
        }

        [Test]
        public void StandardNumericUpDown_WheelMessage_IsNotForwardedToParent()
        {
            // 比較用：通常の NumericUpDown はホイールを自分で処理し、親には転送しない
            using (var parent = new WheelRecordingPanel())
            using (var control = new NumericUpDown())
            {
                parent.Controls.Add(control);

                CreateHandles(parent, control);
                SendMouseWheel(control.Handle, WheelDelta);

                Assert.AreEqual(0, parent.WheelCount);
            }
        }

        private static void CreateHandles(Control parent, Control child)
        {
            // 親のハンドルを先に作らないと、子は WinForms の仮置き用ウィンドウの子として作られ、
            // ホイールの転送先が親にならない
            IntPtr parentHandle = parent.Handle;
            Assert.AreEqual(parentHandle, GetParent(child.Handle), "子コントロールのウィンドウが親の子になっていません。");
        }

        private static Control FindEditBox(Control control)
        {
            foreach (Control child in control.Controls)
            {
                if (child is TextBoxBase)
                {
                    return child;
                }
            }

            return null;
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

        /// <summary>受け取ったホイール操作の回数を数えるパネル。</summary>
        private sealed class WheelRecordingPanel : Panel
        {
            public int WheelCount { get; private set; }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                WheelCount++;
                base.OnMouseWheel(e);
            }
        }

        /// <summary>保護メンバーの OnMouseWheel をテストから呼ぶためのクラス。</summary>
        private sealed class WheelTestNoWheelNumericUpDown : NoWheelNumericUpDown
        {
            public void RaiseMouseWheel(MouseEventArgs e)
            {
                OnMouseWheel(e);
            }
        }

        /// <summary>ForwardMouseWheel を差し替えて、呼ばれた回数と回転量を記録するクラス。</summary>
        private sealed class ForwardRecordingNumericUpDown : NoWheelNumericUpDown
        {
            public bool CallBase { get; set; }

            public int ForwardCount { get; private set; }

            public int LastDelta { get; private set; }

            protected override void ForwardMouseWheel(ref Message m)
            {
                ForwardCount++;
                LastDelta = (short)(((long)m.WParam >> 16) & 0xFFFF);
                Assert.AreEqual(WM_MOUSEWHEEL, m.Msg);
                if (CallBase)
                {
                    base.ForwardMouseWheel(ref m);
                }
            }
        }

        /// <summary>比較用に、通常の NumericUpDown の OnMouseWheel をテストから呼ぶためのクラス。</summary>
        private sealed class WheelTestNumericUpDown : NumericUpDown
        {
            public void RaiseMouseWheel(MouseEventArgs e)
            {
                OnMouseWheel(e);
            }
        }
    }
}
