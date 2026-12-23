using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CommonUtil.Tests
{
    public class KeyboardHookTests
    {
        private TestKeyboardHook hook;

        [SetUp]
        public void SetUp()
        {
            hook = new TestKeyboardHook();
        }

        [TearDown]
        public void TearDown()
        {
            hook.Dispose();
        }

        [Test]
        public void StartAndStop_ChangeIsRunning()
        {
            Assert.IsFalse(hook.IsRunning);
            hook.Start();
            Assert.IsTrue(hook.IsRunning);
            hook.Start();
            Assert.IsTrue(hook.IsRunning);
            hook.Stop();
            Assert.IsFalse(hook.IsRunning);
            hook.Stop();
            hook.Start();
            Assert.IsTrue(hook.IsRunning);
            hook.Dispose();
            Assert.IsFalse(hook.IsRunning);
        }

        [TestCase(0x0100, true)]
        [TestCase(0x0101, false)]
        [TestCase(0x0104, true)]
        [TestCase(0x0105, false)]
        public void ProcessMessage_RaisesKeyEvents(int message, bool isKeyDown)
        {
            var downs = new List<Keys>();
            var ups = new List<Keys>();
            hook.KeyDown += (sender, e) => downs.Add(e.Key);
            hook.KeyUp += (sender, e) => ups.Add(e.Key);

            hook.SendMessage(message, Keys.LMenu);

            Assert.SequenceEqual(isKeyDown ? new[] { Keys.LMenu } : new Keys[0], downs);
            Assert.SequenceEqual(isKeyDown ? new Keys[0] : new[] { Keys.LMenu }, ups);
        }

        [Test]
        public void IsRepeat_IsTrueWhileKeyIsHeld()
        {
            var repeats = new List<bool>();
            hook.KeyDown += (sender, e) => repeats.Add(e.IsRepeat);
            hook.Send(Keys.A, true, 0);
            hook.Send(Keys.A, true, 500);
            hook.Send(Keys.B, true, 510);
            hook.Send(Keys.A, false, 600);
            hook.Send(Keys.A, true, 700);

            // 離した通知が届かなかった場合は、間隔が空いていれば新しい押下とみなす
            hook.Send(Keys.A, true, 5000);
            Assert.SequenceEqual(new[] { false, true, false, false, false }, repeats);
        }

        [Test]
        public void IsInputDisabled_DiscardsOnlyKeyDown()
        {
            Assert.IsFalse(hook.Send(Keys.A, true, 0));
            hook.IsInputDisabled = true;
            Assert.IsTrue(hook.Send(Keys.A, true, 0));
            Assert.IsFalse(hook.Send(Keys.A, false, 0));
            hook.IsInputDisabled = false;
            Assert.IsFalse(hook.Send(Keys.A, true, 0));
        }

        [Test]
        public void Handled_DiscardsKey()
        {
            hook.KeyDown += (sender, e) => e.Handled = e.Key == Keys.A;
            Assert.IsTrue(hook.Send(Keys.A, true, 0));
            Assert.IsFalse(hook.Send(Keys.B, true, 0));
        }

        [Test]
        public void RecentInput_IsRecordedOnlyInDebugMode()
        {
            hook.Send(Keys.A, true, 0);
            Assert.AreEqual(string.Empty, hook.RecentInput);

            hook.IsDebugMode = true;
            hook.Send(Keys.Escape, true, 0);
            hook.Send(Keys.Escape, false, 0);
            hook.Send(Keys.B, true, 0);
            Assert.AreEqual("EscapeB", hook.RecentInput);

            for (int i = 0; i < 60; i++)
            {
                hook.Send(Keys.C, true, 0);
            }

            Assert.AreEqual(new string('C', 50), hook.RecentInput);
        }

        [Test]
        public void Items_AreNotifiedOnlyWhenEnabledAndRegistered()
        {
            var item = new KeySequenceHookItem(Keys.Escape) { DetectOnKeyDown = true };
            hook.AddItem(item);
            Assert.SequenceEqual(new KeyboardHookItem[] { item }, hook.Items);
            hook.Press(Keys.Escape, 0);
            Assert.IsTrue(item.TakeDetected());

            item.IsEnabled = false;
            hook.Press(Keys.Escape, 10);
            Assert.IsFalse(item.TakeDetected());

            item.IsEnabled = true;
            Assert.IsTrue(hook.RemoveItem(item));
            Assert.IsFalse(hook.RemoveItem(item));
            hook.Press(Keys.Escape, 20);
            Assert.IsFalse(item.TakeDetected());
        }

        [Test]
        public void AddItem_InvalidItem_Throws()
        {
            var item = new TextInputHookItem();
            hook.AddItem(item);
            Assert.Throws<ArgumentNullException>(() => hook.AddItem(null));
            Assert.Throws<ArgumentException>(() => hook.AddItem(item));
        }

        [Test]
        public void ExceptionInHandler_DoesNotStopOtherItems()
        {
            var first = new KeySequenceHookItem(Keys.A);
            var second = new KeySequenceHookItem(Keys.A);
            first.Detected += (sender, e) => { throw new InvalidOperationException(); };
            hook.KeyDown += (sender, e) => { throw new InvalidOperationException(); };
            hook.AddItem(first);
            hook.AddItem(second);
            hook.Press(Keys.A, 0);
            Assert.AreEqual(2, hook.ErrorCount);
            Assert.IsTrue(second.TakeDetected());
        }

        [Test]
        public void RemoveItem_InDetectedHandler_IsAllowed()
        {
            var item = new KeySequenceHookItem(Keys.A);
            item.Detected += (sender, e) => hook.RemoveItem(item);
            hook.AddItem(item);
            hook.Press(Keys.A, 0);
            Assert.AreEqual(0, hook.ErrorCount);
            Assert.IsEmpty(hook.Items);
        }

        [Test]
        public void Dispose_ThenUse_Throws()
        {
            hook.Dispose();
            hook.Dispose();
            Assert.Throws<ObjectDisposedException>(() => hook.Start());
            Assert.Throws<ObjectDisposedException>(() => hook.AddItem(new TextInputHookItem()));
        }

        [Test]
        public void CanBeInherited()
        {
            Assert.IsInheritable(typeof(KeyboardHook));
            Assert.IsInheritable(typeof(KeyboardHookEventArgs));
            Assert.IsInheritable(typeof(KeyboardHookItem));
            Assert.IsInheritable(typeof(KeySequenceHookItem));
            Assert.IsInheritable(typeof(TextInputHookItem));
        }

        /// <summary>フックを開始せずにキー入力を渡せる派生クラス。</summary>
        private class TestKeyboardHook : KeyboardHook
        {
            public int ErrorCount { get; private set; }

            public bool Send(Keys key, bool isKeyDown, int tickCount)
            {
                return ProcessKey(key, isKeyDown, tickCount);
            }

            public void Press(Keys key, int tickCount)
            {
                ProcessKey(key, true, tickCount);
                ProcessKey(key, false, tickCount);
            }

            public bool SendMessage(int message, Keys key)
            {
                // KBDLLHOOKSTRUCT（4 バイトのメンバー 4 つとポインター 1 つ）
                IntPtr buffer = Marshal.AllocHGlobal(16 + IntPtr.Size);
                try
                {
                    Marshal.WriteInt32(buffer, (int)key);
                    return ProcessMessage(new IntPtr(message), buffer);
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }

            protected override void OnHookError(Exception exception)
            {
                ErrorCount++;
            }
        }
    }

    public class KeySequenceHookItemTests
    {
        [Test]
        public void Repeat_DetectsAfterCount()
        {
            var item = new KeySequenceHookItem(Keys.Pause, 3);
            int count = 0;
            item.Detected += (sender, e) => count++;
            Press(item, Keys.Pause, 0);
            Press(item, Keys.Pause, 300);
            Assert.IsFalse(item.TakeDetected());
            Down(item, Keys.Pause, 600);
            Assert.IsFalse(item.TakeDetected());
            Up(item, Keys.Pause, 700);
            Assert.AreEqual(1, count);
            Assert.IsTrue(item.TakeDetected());
            Assert.IsFalse(item.TakeDetected());

            // 続けて押した分は、次の検出の 1 回目から数える
            Press(item, Keys.Pause, 800);
            Press(item, Keys.Pause, 900);
            Assert.AreEqual(1, count);
            Press(item, Keys.Pause, 1000);
            Assert.AreEqual(2, count);
        }

        [Test]
        public void Sequence_DetectsInOrderOnly()
        {
            var item = new KeySequenceHookItem(Keys.LControlKey, Keys.LShiftKey);
            Press(item, Keys.LShiftKey, 0);
            Press(item, Keys.LControlKey, 100);
            Assert.IsFalse(item.TakeDetected());
            Press(item, Keys.LShiftKey, 200);
            Assert.IsTrue(item.TakeDetected());

            Press(item, Keys.LControlKey, 300);
            Press(item, Keys.A, 400);
            Press(item, Keys.LShiftKey, 500);
            Assert.IsFalse(item.TakeDetected());
        }

        [Test]
        public void Sequence_RestartsFromOverlappingKeys()
        {
            var item = new KeySequenceHookItem(Keys.A, Keys.A, Keys.B);
            Press(item, Keys.A, 0);
            Press(item, Keys.A, 10);
            Press(item, Keys.A, 20);
            Press(item, Keys.B, 30);
            Assert.IsTrue(item.TakeDetected());
        }

        [Test]
        public void Chord_IsNotDetected()
        {
            var item = new KeySequenceHookItem(Keys.ControlKey, 1);
            Down(item, Keys.LControlKey, 0);
            Down(item, Keys.C, 10);
            Up(item, Keys.C, 20);
            Up(item, Keys.LControlKey, 30);
            Assert.IsFalse(item.TakeDetected());
        }

        [Test]
        public void MaxInterval_ResetsProgress()
        {
            var item = new KeySequenceHookItem(Keys.A, 2);
            Press(item, Keys.A, 0);
            Press(item, Keys.A, 1001);
            Assert.IsFalse(item.TakeDetected());
            Press(item, Keys.A, 2001);
            Assert.IsTrue(item.TakeDetected());

            item.MaxInterval = TimeSpan.Zero;
            Press(item, Keys.A, 10000);
            Press(item, Keys.A, 900000);
            Assert.IsTrue(item.TakeDetected());
        }

        [Test]
        public void MaxInterval_WorksWhenTickCountWraps()
        {
            var item = new KeySequenceHookItem(Keys.A, 2);
            Press(item, Keys.A, int.MaxValue);
            Press(item, Keys.A, int.MinValue + 100);
            Assert.IsTrue(item.TakeDetected());
        }

        [Test]
        public void HeldKey_IsCountedOnce()
        {
            var item = new KeySequenceHookItem(Keys.A, 2);
            Down(item, Keys.A, 0);
            item.ProcessKey(new KeyboardHookEventArgs(Keys.A, true, true, 500));
            item.ProcessKey(new KeyboardHookEventArgs(Keys.A, true, true, 530));
            Up(item, Keys.A, 600);
            Assert.IsFalse(item.TakeDetected());
            Press(item, Keys.A, 700);
            Assert.IsTrue(item.TakeDetected());
        }

        [Test]
        public void DetectOnKeyDown_DetectsBeforeKeyUp()
        {
            var item = new KeySequenceHookItem(Keys.Escape) { DetectOnKeyDown = true };
            Down(item, Keys.Escape, 0);
            Assert.IsTrue(item.TakeDetected());
            Up(item, Keys.Escape, 10);
            Assert.IsFalse(item.TakeDetected());
        }

        [TestCase(Keys.ControlKey, Keys.LControlKey, Keys.RControlKey)]
        [TestCase(Keys.ShiftKey, Keys.LShiftKey, Keys.RShiftKey)]
        [TestCase(Keys.Menu, Keys.LMenu, Keys.RMenu)]
        public void ModifierKey_MatchesBothSides(Keys key, Keys left, Keys right)
        {
            var item = new KeySequenceHookItem(key, 2);
            Press(item, left, 0);
            Press(item, right, 10);
            Assert.IsTrue(item.TakeDetected());
        }

        [Test]
        public void Reset_ClearsProgressAndDetected()
        {
            var item = new KeySequenceHookItem(Keys.A, 2);
            Press(item, Keys.A, 0);
            item.Reset();
            Press(item, Keys.A, 10);
            Assert.IsFalse(item.TakeDetected());
            Press(item, Keys.A, 20);
            item.Reset();
            Assert.IsFalse(item.TakeDetected());
        }

        [Test]
        public void InvalidArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => new KeySequenceHookItem(null));
            Assert.Throws<ArgumentException>(() => new KeySequenceHookItem());
            Assert.Throws<ArgumentException>(() => new KeySequenceHookItem(Keys.A, Keys.None));
            Assert.Throws<ArgumentException>(() => new KeySequenceHookItem(Keys.Control, 3));
            Assert.Throws<ArgumentOutOfRangeException>(() => new KeySequenceHookItem(Keys.A, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new KeySequenceHookItem(Keys.A).MaxInterval = TimeSpan.FromSeconds(-1));
            Assert.Throws<ArgumentNullException>(() => new KeySequenceHookItem(Keys.A).ProcessKey(null));
        }

        [Test]
        public void KeySequence_ReturnsKeys()
        {
            Assert.SequenceEqual(new[] { Keys.A, Keys.A }, new KeySequenceHookItem(Keys.A, 2).KeySequence);
            Assert.SequenceEqual(new[] { Keys.A, Keys.B }, new KeySequenceHookItem(Keys.A, Keys.B).KeySequence);
        }

        private static void Down(KeyboardHookItem item, Keys key, int tickCount)
        {
            item.ProcessKey(new KeyboardHookEventArgs(key, true, false, tickCount));
        }

        private static void Up(KeyboardHookItem item, Keys key, int tickCount)
        {
            item.ProcessKey(new KeyboardHookEventArgs(key, false, false, tickCount));
        }

        private static void Press(KeyboardHookItem item, Keys key, int tickCount)
        {
            Down(item, key, tickCount);
            Up(item, key, tickCount);
        }
    }

    public class TextInputHookItemTests
    {
        [Test]
        public void Text_CollectsLettersAndDigits()
        {
            var item = new TextInputHookItem();
            Input(item, 0, Keys.A, Keys.LShiftKey, Keys.Z, Keys.D1, Keys.NumPad9, Keys.F1);
            Assert.AreEqual("AZ19", item.Text);
            Input(item, 0, Keys.Back);
            Assert.AreEqual("AZ1", item.Text);
        }

        [Test]
        public void Back_WhenEmpty_DoesNothing()
        {
            var item = new TextInputHookItem();
            Input(item, 0, Keys.Back);
            Assert.AreEqual(string.Empty, item.Text);
        }

        [TestCase(Keys.Escape)]
        [TestCase(Keys.LControlKey)]
        [TestCase(Keys.RControlKey)]
        public void ClearKey_ClearsText(Keys key)
        {
            var item = new TextInputHookItem();
            Input(item, 0, Keys.A, key);
            Assert.AreEqual(string.Empty, item.Text);
        }

        [Test]
        public void MaxInterval_ClearsText()
        {
            var item = new TextInputHookItem();
            Input(item, 0, Keys.A);
            Input(item, 3000, Keys.B);
            Assert.AreEqual("AB", item.Text);
            Input(item, 6001, Keys.C);
            Assert.AreEqual("C", item.Text);
            item.Reset();
            Assert.AreEqual(string.Empty, item.Text);
            Assert.Throws<ArgumentOutOfRangeException>(() => item.MaxInterval = TimeSpan.FromSeconds(-1));
        }

        [Test]
        public void DerivedClass_CanDetectText()
        {
            var item = new CommandHookItem();
            Input(item, 0, Keys.G);
            Assert.IsFalse(item.TakeDetected());
            Input(item, 0, Keys.O);
            Assert.IsTrue(item.TakeDetected());
        }

        private static void Input(KeyboardHookItem item, int tickCount, params Keys[] keys)
        {
            foreach (Keys key in keys)
            {
                item.ProcessKey(new KeyboardHookEventArgs(key, true, false, tickCount));
                item.ProcessKey(new KeyboardHookEventArgs(key, false, false, tickCount));
            }
        }

        /// <summary>「GO」と入力されたことを検出する派生クラス。</summary>
        private class CommandHookItem : TextInputHookItem
        {
            public override void ProcessKey(KeyboardHookEventArgs e)
            {
                base.ProcessKey(e);
                if (e.IsKeyDown && Text == "GO")
                {
                    OnDetected(EventArgs.Empty);
                }
            }
        }
    }
}
