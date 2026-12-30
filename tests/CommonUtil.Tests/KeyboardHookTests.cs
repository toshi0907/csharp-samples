using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CommonUtil.Tests
{
    public class KeyboardHookTests
    {
        private const byte ScanCode = 0x76;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        private TestHook hook;

        [SetUp]
        public void SetUp()
        {
            hook = new TestHook();
        }

        [TearDown]
        public void TearDown()
        {
            hook.Dispose();
        }

        [Test]
        public void Classes_AreInheritable()
        {
            Assert.IsInheritable(typeof(KeyboardHook));
            Assert.IsInheritable(typeof(KeyboardHookEventArgs));
            Assert.IsInheritable(typeof(KeyboardHookItem));
            Assert.IsInheritable(typeof(KeyboardHookSequence));
            Assert.IsInheritable(typeof(KeyboardHookTextInput));
        }

        [Test]
        public void Start_DetectsRealKeyDownAndKeyUp()
        {
            // 通常のキーボードに無く、ほかのアプリケーションに影響しない F24 を使う
            var events = new List<string>();
            var item = new KeyboardHookSequence(Keys.F24, 2);
            using (var realHook = new KeyboardHook())
            {
                realHook.KeyDown += (sender, e) => AddEvent(events, "Down", e);
                realHook.KeyUp += (sender, e) => AddEvent(events, "Up", e);
                realHook.AddItem(item);

                realHook.Start();
                realHook.Start();
                Assert.IsTrue(realHook.IsRunning);
                GC.Collect();
                TapF24();
                TapF24();
                PumpMessages(() => events.Count >= 4);

                realHook.Stop();
                realHook.Stop();
                Assert.IsFalse(realHook.IsRunning);
                TapF24();
                PumpMessages(() => events.Count > 4, 200);
            }

            Assert.SequenceEqual(new[] { "Down,True", "Up,True", "Down,True", "Up,True" }, events);
            Assert.IsTrue(item.TakeDetected());
        }

        [Test]
        public void Start_AfterDispose_Throws()
        {
            hook.Dispose();
            Assert.IsTrue(hook.IsDisposedForTest);
            Assert.Throws<ObjectDisposedException>(() => hook.Start());
            Assert.DoesNotThrow(() => hook.Stop());
            Assert.DoesNotThrow(() => hook.Dispose());
        }

        [Test]
        public void KeyEvents_AreRaisedWithInformation()
        {
            var received = new List<KeyboardHookEventArgs>();
            hook.KeyDown += (sender, e) => received.Add(e);
            hook.KeyUp += (sender, e) => received.Add(e);

            hook.Down(Keys.A);
            hook.Down(Keys.A);
            hook.Now = 30;
            hook.Up(Keys.A);
            hook.Down(Keys.A);

            Assert.AreEqual(4, received.Count);
            Assert.AreEqual(Keys.A, received[0].KeyCode);
            Assert.AreEqual(5, received[0].ScanCode);
            Assert.IsTrue(received[0].IsKeyDown);
            Assert.IsFalse(received[0].IsRepeat);
            Assert.IsFalse(received[0].IsInjected);
            Assert.IsTrue(received[1].IsRepeat);
            Assert.IsFalse(received[2].IsKeyDown);
            Assert.AreEqual(30, received[2].Timestamp);
            Assert.IsFalse(received[3].IsRepeat);
        }

        [Test]
        public void IsInputDisabled_DiscardsOnlyKeyDown()
        {
            Assert.IsFalse(hook.Down(Keys.A));
            hook.IsInputDisabled = true;
            Assert.IsTrue(hook.Down(Keys.B));
            Assert.IsFalse(hook.Up(Keys.B));
            hook.IsInputDisabled = false;
            Assert.IsFalse(hook.Down(Keys.C));
        }

        [Test]
        public void Handled_DiscardsOnlyKeyDown()
        {
            hook.KeyDown += (sender, e) => e.Handled = e.KeyCode == Keys.A;
            hook.KeyUp += (sender, e) => e.Handled = true;

            Assert.IsTrue(hook.Down(Keys.A));
            Assert.IsFalse(hook.Up(Keys.A));
            Assert.IsFalse(hook.Down(Keys.B));
        }

        [Test]
        public void RecentInput_KeepsLast50Characters()
        {
            hook.Tap(Keys.A);
            hook.Tap(Keys.Escape);
            Assert.AreEqual("AEscape", hook.RecentInput);

            for (int i = 0; i < 50; i++)
            {
                hook.Tap(Keys.B);
            }

            Assert.AreEqual(new string('B', 50), hook.RecentInput);
            hook.ClearRecentInput();
            Assert.AreEqual(string.Empty, hook.RecentInput);
        }

        [Test]
        public void IsDebugMode_WritesKeyToConsole()
        {
            TextWriter original = Console.Out;
            var writer = new StringWriter();
            Console.SetOut(writer);
            try
            {
                hook.Tap(Keys.A);
                hook.IsDebugMode = true;
                hook.Tap(Keys.B);
            }
            finally
            {
                Console.SetOut(original);
            }

            Assert.AreEqual("66 : B" + Environment.NewLine, writer.ToString());
        }

        [Test]
        public void Items_CanBeAddedAndRemoved()
        {
            var item1 = new KeyboardHookSequence(Keys.A);
            var item2 = new KeyboardHookSequence(Keys.B);
            hook.AddItem(item1);
            hook.AddItem(item2);

            Assert.SequenceEqual(new[] { item1, item2 }, hook.Items);
            Assert.Throws<ArgumentNullException>(() => hook.AddItem(null));
            Assert.Throws<ArgumentException>(() => hook.AddItem(item1));
            Assert.IsTrue(hook.RemoveItem(item1));
            Assert.IsFalse(hook.RemoveItem(item1));
            Assert.IsFalse(hook.RemoveItem(null));
            hook.ClearItems();
            Assert.IsEmpty(hook.Items);
        }

        [Test]
        public void Items_CanBeRemovedInDetectedHandler()
        {
            var item = new KeyboardHookSequence(Keys.A);
            int count = 0;
            item.Detected += (sender, e) =>
            {
                count++;
                hook.RemoveItem(item);
            };
            hook.AddItem(item);

            hook.Tap(Keys.A);
            hook.Tap(Keys.A);

            Assert.AreEqual(1, count);
        }

        [Test]
        public void Error_IsReportedAndOtherItemsContinue()
        {
            var bad = new KeyboardHookSequence(Keys.A);
            var good = new KeyboardHookSequence(Keys.A);
            bad.Detected += (sender, e) => { throw new InvalidOperationException("test"); };
            hook.AddItem(bad);
            hook.AddItem(good);
            var errors = new List<string>();
            hook.ErrorOccurred += (sender, e) => errors.Add(e.Exception.Message);

            hook.Tap(Keys.A);

            Assert.SequenceEqual(new[] { "test" }, errors);
            Assert.IsTrue(good.TakeDetected());
        }

        [Test]
        public void Item_ExceptionWithoutHandler_TracesTypeWithoutMessage()
        {
            KeyboardHookSequence bad = AddSequence(Keys.A, 1);
            bad.Detected += (sender, e) => { throw new InvalidOperationException("dummy-secret"); };
            var writer = new StringWriter();
            using (var listener = new TextWriterTraceListener(writer))
            {
                Trace.Listeners.Add(listener);
                try
                {
                    hook.Tap(Keys.A);
                }
                finally
                {
                    Trace.Listeners.Remove(listener);
                }
            }

            Assert.IsTrue(writer.ToString().Contains(typeof(InvalidOperationException).FullName));
            Assert.IsFalse(writer.ToString().Contains("dummy-secret"));
        }

        [Test]
        public void Item_WhenDisabled_IsNotNotifiedAndProgressIsCleared()
        {
            KeyboardHookSequence item = AddSequence(Keys.A, 2);
            hook.Tap(Keys.A);
            item.IsEnabled = false;
            hook.Tap(Keys.A);
            item.IsEnabled = true;
            hook.Tap(Keys.A);
            Assert.IsFalse(item.TakeDetected());
            hook.Tap(Keys.A);
            Assert.IsTrue(item.TakeDetected());
        }

        [TestCase(Keys.LControlKey, 3)]
        [TestCase(Keys.Pause, 5)]
        public void Sequence_DetectsRepeatedKey(Keys key, int count)
        {
            KeyboardHookSequence item = AddSequence(key, count);
            int detected = 0;
            item.Detected += (sender, e) => detected++;

            for (int i = 0; i < count - 1; i++)
            {
                hook.Tap(key);
            }

            hook.Down(key);
            Assert.IsFalse(item.TakeDetected());
            hook.Up(key);

            Assert.AreEqual(1, detected);
            Assert.IsTrue(item.TakeDetected());
            Assert.IsFalse(item.TakeDetected());
        }

        [Test]
        public void Sequence_DetectsKeysInOrder()
        {
            var item = new KeyboardHookSequence(Keys.LControlKey, Keys.LShiftKey);
            hook.AddItem(item);

            hook.Tap(Keys.LShiftKey);
            hook.Tap(Keys.LControlKey);
            Assert.IsFalse(item.TakeDetected());
            hook.Tap(Keys.LShiftKey);
            Assert.IsTrue(item.TakeDetected());
        }

        [Test]
        public void Sequence_IgnoresKeysPressedTogether()
        {
            var item = new KeyboardHookSequence(Keys.LControlKey, Keys.LShiftKey);
            hook.AddItem(item);

            hook.Down(Keys.LControlKey);
            hook.Down(Keys.LShiftKey);
            hook.Up(Keys.LShiftKey);
            hook.Up(Keys.LControlKey);

            Assert.IsFalse(item.TakeDetected());
        }

        [Test]
        public void Sequence_OtherKeyResetsProgress()
        {
            KeyboardHookSequence item = AddSequence(Keys.LControlKey, 3);
            hook.Tap(Keys.LControlKey);
            hook.Tap(Keys.LControlKey);
            hook.Down(Keys.LControlKey);
            hook.Tap(Keys.C);
            hook.Up(Keys.LControlKey);
            hook.Tap(Keys.LControlKey);
            hook.Tap(Keys.LControlKey);
            Assert.IsFalse(item.TakeDetected());
            hook.Tap(Keys.LControlKey);
            Assert.IsTrue(item.TakeDetected());
        }

        [Test]
        public void Sequence_KeepsPartialMatchAfterWrongKey()
        {
            var item = new KeyboardHookSequence(Keys.A, Keys.A, Keys.B);
            hook.AddItem(item);

            hook.Tap(Keys.A);
            hook.Tap(Keys.A);
            hook.Tap(Keys.A);
            hook.Tap(Keys.B);

            Assert.IsTrue(item.TakeDetected());
        }

        [Test]
        public void Sequence_IntervalLimit()
        {
            KeyboardHookSequence item = AddSequence(Keys.A, 2);
            hook.Tap(Keys.A);
            hook.Now += 1000;
            hook.Tap(Keys.A);
            Assert.IsTrue(item.TakeDetected());

            hook.Tap(Keys.A);
            hook.Now += 1001;
            hook.Tap(Keys.A);
            Assert.IsFalse(item.TakeDetected());

            // 時間切れの後の入力は 1 回目として数える
            hook.Tap(Keys.A);
            Assert.IsTrue(item.TakeDetected());
        }

        [Test]
        public void Sequence_WithoutIntervalLimit()
        {
            var item = new KeyboardHookSequence(Keys.A, 2, 0);
            hook.AddItem(item);
            hook.Tap(Keys.A);
            hook.Now += 1000000;
            hook.Tap(Keys.A);
            Assert.IsTrue(item.TakeDetected());
        }

        [Test]
        public void Sequence_AutoRepeatIsNotCounted()
        {
            KeyboardHookSequence item = AddSequence(Keys.A, 2);
            for (int i = 0; i < 100; i++)
            {
                hook.Down(Keys.A);
                hook.Now += 30;
            }

            hook.Up(Keys.A);
            hook.Tap(Keys.A);
            Assert.IsFalse(item.TakeDetected());
        }

        [Test]
        public void Sequence_DetectsOnKeyDown()
        {
            var item = new KeyboardHookSequence(Keys.Escape) { DetectsOnKeyDown = true };
            hook.AddItem(item);

            hook.Down(Keys.Escape);
            Assert.IsTrue(item.TakeDetected());
            hook.Down(Keys.Escape);
            hook.Up(Keys.Escape);
            Assert.IsFalse(item.TakeDetected());
        }

        [TestCase(Keys.ControlKey, Keys.LControlKey, Keys.RControlKey)]
        [TestCase(Keys.ShiftKey, Keys.LShiftKey, Keys.RShiftKey)]
        [TestCase(Keys.Menu, Keys.LMenu, Keys.RMenu)]
        public void Sequence_NeutralModifierMatchesBothSides(Keys neutral, Keys left, Keys right)
        {
            KeyboardHookSequence item = AddSequence(neutral, 2);
            hook.Tap(left);
            hook.Tap(right);
            Assert.IsTrue(item.TakeDetected());
        }

        [Test]
        public void Sequence_InvalidArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => new KeyboardHookSequence(null));
            Assert.Throws<ArgumentException>(() => new KeyboardHookSequence());
            Assert.Throws<ArgumentException>(() => new KeyboardHookSequence(Keys.None));
            Assert.Throws<ArgumentException>(() => new KeyboardHookSequence(Keys.Control | Keys.C));
            Assert.Throws<ArgumentException>(() => new KeyboardHookSequence(Keys.Shift, 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => new KeyboardHookSequence(Keys.A, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new KeyboardHookSequence(Keys.A, 1, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new KeyboardHookSequence(Keys.A).MaxInterval = -1);
            Assert.Throws<ArgumentNullException>(() => new KeyboardHookSequence(Keys.A).HandleKeyEvent(null));
        }

        [Test]
        public void Sequence_Properties()
        {
            var item = new KeyboardHookSequence(new List<Keys> { Keys.A, Keys.B }, 500);
            Assert.SequenceEqual(new[] { Keys.A, Keys.B }, item.Sequence);
            Assert.AreEqual(500, item.MaxInterval);
            Assert.AreEqual(1000, new KeyboardHookSequence(Keys.A).MaxInterval);
            Assert.IsTrue(item.IsEnabled);
            Assert.IsFalse(item.DetectsOnKeyDown);
        }

        [Test]
        public void TextInput_AccumulatesText()
        {
            KeyboardHookTextInput item = AddTextInput();
            Assert.AreEqual(string.Empty, item.Text);
            hook.Tap(Keys.Back);
            Assert.AreEqual(string.Empty, item.Text);

            hook.Tap(Keys.A);
            hook.Tap(Keys.LShiftKey);
            hook.Tap(Keys.B);
            hook.Tap(Keys.D1);
            hook.Tap(Keys.NumPad9);
            hook.Tap(Keys.Enter);
            Assert.AreEqual("AB19", item.Text);

            hook.Tap(Keys.Back);
            Assert.AreEqual("AB1", item.Text);
            item.Reset();
            Assert.AreEqual(string.Empty, item.Text);
        }

        [TestCase(Keys.Escape)]
        [TestCase(Keys.LControlKey)]
        [TestCase(Keys.RControlKey)]
        public void TextInput_ClearKey(Keys key)
        {
            KeyboardHookTextInput item = AddTextInput();
            hook.Tap(Keys.A);
            hook.Tap(key);
            Assert.AreEqual(string.Empty, item.Text);
        }

        [Test]
        public void TextInput_IntervalLimit()
        {
            KeyboardHookTextInput item = AddTextInput();
            hook.Tap(Keys.A);
            hook.Now += 3000;
            hook.Tap(Keys.B);
            Assert.AreEqual("AB", item.Text);
            hook.Now += 3001;
            hook.Tap(Keys.C);
            Assert.AreEqual("C", item.Text);

            item.MaxInterval = 0;
            hook.Now += 1000000;
            hook.Tap(Keys.D);
            Assert.AreEqual("CD", item.Text);
            Assert.Throws<ArgumentOutOfRangeException>(() => new KeyboardHookTextInput(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => item.MaxInterval = -1);
            Assert.Throws<ArgumentNullException>(() => item.HandleKeyEvent(null));
        }

        [Test]
        public void DerivedItem_CanCustomizeDetection()
        {
            var item = new AnyFunctionKeyItem();
            hook.AddItem(item);
            hook.Tap(Keys.A);
            Assert.IsFalse(item.TakeDetected());
            hook.Tap(Keys.F5);
            Assert.IsTrue(item.TakeDetected());
        }

        [Test]
        public void DerivedSequence_CanOverrideIsMatch()
        {
            var item = new DigitSequence(3);
            hook.AddItem(item);
            hook.Tap(Keys.D1);
            hook.Tap(Keys.NumPad1);
            hook.Tap(Keys.D1);
            Assert.IsTrue(item.TakeDetected());
        }

        private static void AddEvent(List<string> events, string name, KeyboardHookEventArgs e)
        {
            if (e.KeyCode == Keys.F24)
            {
                events.Add(name + "," + e.IsInjected);
            }
        }

        private static void TapF24()
        {
            keybd_event((byte)Keys.F24, ScanCode, 0, UIntPtr.Zero);
            keybd_event((byte)Keys.F24, ScanCode, KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        private static void PumpMessages(Func<bool> completed, int timeout = 5000)
        {
            Stopwatch watch = Stopwatch.StartNew();
            while (!completed() && watch.ElapsedMilliseconds < timeout)
            {
                Application.DoEvents();
                System.Threading.Thread.Sleep(5);
            }
        }

        private KeyboardHookSequence AddSequence(Keys key, int count)
        {
            var item = new KeyboardHookSequence(key, count);
            hook.AddItem(item);
            return item;
        }

        private KeyboardHookTextInput AddTextInput()
        {
            var item = new KeyboardHookTextInput();
            hook.AddItem(item);
            return item;
        }

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        /// <summary>
        /// 実際のキー入力を使わずに、キーの押下・離上を通知できるフック。
        /// </summary>
        private class TestHook : KeyboardHook
        {
            public long Now { get; set; }

            public bool IsDisposedForTest
            {
                get { return IsDisposed; }
            }

            public bool Down(Keys key)
            {
                return ProcessKeyEvent(key, 5, true, false);
            }

            public bool Up(Keys key)
            {
                return ProcessKeyEvent(key, 5, false, false);
            }

            public void Tap(Keys key)
            {
                Down(key);
                Up(key);
            }

            protected override long GetTimestamp()
            {
                return Now;
            }
        }

        private class AnyFunctionKeyItem : KeyboardHookItem
        {
            public override void HandleKeyEvent(KeyboardHookEventArgs e)
            {
                if (e.IsKeyDown && !e.IsRepeat && e.KeyCode >= Keys.F1 && e.KeyCode <= Keys.F24)
                {
                    OnDetected(EventArgs.Empty);
                }
            }
        }

        private class DigitSequence : KeyboardHookSequence
        {
            public DigitSequence(int count)
                : base(Keys.D1, count)
            {
            }

            protected override bool IsMatch(Keys expected, Keys actual)
            {
                return base.IsMatch(expected, actual) || (expected == Keys.D1 && actual == Keys.NumPad1);
            }
        }
    }
}
