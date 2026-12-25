using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace CommonUtil.Tests
{
    public class HotKeyTests
    {
        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const int ERROR_HOTKEY_ALREADY_REGISTERED = 1409;
        private const HotKeyModifiers ControlAlt = HotKeyModifiers.Control | HotKeyModifiers.Alt;

        private TestHotKey hotKey;
        private List<string> pressed;

        [SetUp]
        public void SetUp()
        {
            pressed = new List<string>();
            hotKey = new TestHotKey();
            hotKey.Pressed += (sender, e) => pressed.Add(e.Modifiers + "+" + e.Key);
        }

        [TearDown]
        public void TearDown()
        {
            hotKey.Dispose();
        }

        [Test]
        public void Classes_AreInheritable()
        {
            Assert.IsInheritable(typeof(HotKey));
            Assert.IsInheritable(typeof(HotKeyEventArgs));
        }

        [Test]
        public void Register_RaisesPressedForEachCombination()
        {
            // 通常のキーボードに無く、ほかのアプリケーションに影響しない F23・F24 を使う
            hotKey.Register(ControlAlt, Keys.F24);
            Assert.IsTrue(hotKey.TryRegister(HotKeyModifiers.Shift, Keys.F24));
            Assert.IsTrue(hotKey.TryRegister(HotKeyModifiers.None, Keys.F23));

            Press(Keys.F24, Keys.ControlKey, Keys.Menu);
            WaitForCount(1);
            Press(Keys.F24, Keys.ShiftKey);
            WaitForCount(2);
            Press(Keys.F23);
            WaitForCount(3);

            Assert.SequenceEqual(new[] { "Alt, Control+F24", "Shift+F24", "None+F23" }, pressed);
        }

        [Test]
        public void Pressed_IsNotRaisedForOtherCombinations()
        {
            hotKey.Register(ControlAlt, Keys.F24);
            Press(Keys.F24);
            Press(Keys.F24, Keys.ControlKey);
            Press(Keys.F23, Keys.ControlKey, Keys.Menu);
            Pump(200);
            Assert.IsEmpty(pressed);
        }

        [Test]
        public void Pressed_IsNotRepeatedWhileKeyIsHeld()
        {
            hotKey.Register(HotKeyModifiers.None, Keys.F24);
            try
            {
                for (int i = 0; i < 5; i++)
                {
                    SendKey(Keys.F24, false);
                    Pump(30);
                }
            }
            finally
            {
                SendKey(Keys.F24, true);
            }

            Pump(200);
            Assert.AreEqual(1, pressed.Count);

            Press(Keys.F24);
            WaitForCount(2);
            Assert.AreEqual(2, pressed.Count);
        }

        [Test]
        public void Register_InUse_FailsInBothWays()
        {
            using (var other = new HotKey())
            {
                other.Register(ControlAlt, Keys.F24);
                var ex = Assert.Throws<Win32Exception>(() => hotKey.Register(ControlAlt, Keys.F24));
                Assert.AreEqual(ERROR_HOTKEY_ALREADY_REGISTERED, ex.NativeErrorCode);
                Assert.IsFalse(hotKey.TryRegister(ControlAlt, Keys.F24));
                Assert.IsFalse(hotKey.Unregister(ControlAlt, Keys.F24));
            }

            Assert.IsTrue(hotKey.TryRegister(ControlAlt, Keys.F24));
        }

        [Test]
        public void Register_SameCombinationTwice_KeepsFirstRegistration()
        {
            hotKey.Register(HotKeyModifiers.None, Keys.F24);
            var ex = Assert.Throws<Win32Exception>(() => hotKey.Register(HotKeyModifiers.None, Keys.F24));
            Assert.AreEqual(ERROR_HOTKEY_ALREADY_REGISTERED, ex.NativeErrorCode);
            Assert.IsFalse(hotKey.TryRegister(HotKeyModifiers.None, Keys.F24));

            Press(Keys.F24);
            WaitForCount(1);
            Assert.AreEqual(1, pressed.Count);
        }

        [Test]
        public void Unregister_StopsOnlySpecifiedCombination()
        {
            hotKey.Register(HotKeyModifiers.None, Keys.F23);
            hotKey.Register(HotKeyModifiers.None, Keys.F24);
            Assert.IsTrue(hotKey.Unregister(HotKeyModifiers.None, Keys.F24));
            Assert.IsFalse(hotKey.Unregister(HotKeyModifiers.None, Keys.F24));

            Press(Keys.F24);
            Press(Keys.F23);
            WaitForCount(1);
            Pump(200);
            Assert.SequenceEqual(new[] { "None+F23" }, pressed);

            hotKey.Register(HotKeyModifiers.None, Keys.F24);
            Press(Keys.F24);
            WaitForCount(2);
            Assert.SequenceEqual(new[] { "None+F23", "None+F24" }, pressed);
        }

        [Test]
        public void Unregister_WhenNothingIsRegistered_ReturnsFalse()
        {
            Assert.IsFalse(hotKey.Unregister(HotKeyModifiers.None, Keys.F24));
            Assert.DoesNotThrow(() => hotKey.UnregisterAll());
        }

        [Test]
        public void Unregister_DiscardsWaitingNotification()
        {
            hotKey.Register(HotKeyModifiers.None, Keys.F24);
            Press(Keys.F24);
            Thread.Sleep(200);
            hotKey.Unregister(HotKeyModifiers.None, Keys.F24);
            Pump(200);
            Assert.IsEmpty(pressed);
        }

        [Test]
        public void UnregisterAll_ReleasesAllCombinations()
        {
            hotKey.Register(HotKeyModifiers.None, Keys.F23);
            hotKey.Register(HotKeyModifiers.None, Keys.F24);
            hotKey.UnregisterAll();
            Press(Keys.F23);
            Press(Keys.F24);
            Pump(200);
            Assert.IsEmpty(pressed);
            AssertAvailable(Keys.F23);
            AssertAvailable(Keys.F24);
        }

        [Test]
        public void Dispose_ReleasesAllCombinations()
        {
            hotKey.Register(HotKeyModifiers.None, Keys.F23);
            hotKey.Register(HotKeyModifiers.None, Keys.F24);
            hotKey.Dispose();
            Assert.IsTrue(hotKey.IsDisposedForTest);
            Press(Keys.F24);
            Pump(200);
            Assert.IsEmpty(pressed);
            AssertAvailable(Keys.F23);
            AssertAvailable(Keys.F24);

            Assert.DoesNotThrow(() => hotKey.Dispose());
            Assert.Throws<ObjectDisposedException>(() => hotKey.Register(HotKeyModifiers.None, Keys.F24));
            Assert.Throws<ObjectDisposedException>(() => hotKey.TryRegister(HotKeyModifiers.None, Keys.F24));
            Assert.Throws<ObjectDisposedException>(() => hotKey.Unregister(HotKeyModifiers.None, Keys.F24));
            Assert.Throws<ObjectDisposedException>(() => hotKey.UnregisterAll());
        }

        [Test]
        public void Dispose_InPressedHandler_ReleasesAllCombinations()
        {
            hotKey.Pressed += (sender, e) => hotKey.Dispose();
            hotKey.Register(HotKeyModifiers.None, Keys.F24);
            Press(Keys.F24);
            WaitForCount(1);
            Assert.AreEqual(1, pressed.Count);
            AssertAvailable(Keys.F24);
        }

        [Test]
        public void OtherThread_CanOnlyDispose()
        {
            hotKey.Register(HotKeyModifiers.None, Keys.F24);
            RunOnOtherThread(() =>
            {
                Assert.Throws<InvalidOperationException>(() => hotKey.Register(HotKeyModifiers.None, Keys.F23));
                Assert.Throws<InvalidOperationException>(() => hotKey.TryRegister(HotKeyModifiers.None, Keys.F23));
                Assert.Throws<InvalidOperationException>(() => hotKey.Unregister(HotKeyModifiers.None, Keys.F24));
                Assert.Throws<InvalidOperationException>(() => hotKey.UnregisterAll());
                hotKey.Dispose();
            });

            Pump(200);
            AssertAvailable(Keys.F24);
        }

        [Test]
        public void Pressed_HandlerException_IsReportedAsThreadException()
        {
            Exception reported = null;
            ThreadExceptionEventHandler handler = (sender, e) => reported = e.Exception;
            var expected = new InvalidOperationException("テスト");
            hotKey.Pressed += (sender, e) => { throw expected; };
            hotKey.Register(HotKeyModifiers.None, Keys.F24);

            Application.ThreadException += handler;
            try
            {
                Press(Keys.F24);
                WaitForCount(1);
            }
            finally
            {
                Application.ThreadException -= handler;
            }

            Assert.IsTrue(ReferenceEquals(expected, reported));
        }

        [TestCase(HotKeyModifiers.None, Keys.None)]
        [TestCase(HotKeyModifiers.None, (Keys)255)]
        [TestCase(HotKeyModifiers.None, Keys.Control | Keys.V)]
        [TestCase((HotKeyModifiers)16, Keys.F24)]
        [TestCase((HotKeyModifiers)(-1), Keys.F24)]
        public void InvalidArguments_Throw(HotKeyModifiers modifiers, Keys key)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => hotKey.Register(modifiers, key));
            Assert.Throws<ArgumentOutOfRangeException>(() => hotKey.TryRegister(modifiers, key));
            Assert.Throws<ArgumentOutOfRangeException>(() => hotKey.Unregister(modifiers, key));
        }

        [Test]
        public void DerivedClass_CanOverrideRegisterCoreAndOnPressed()
        {
            hotKey.ErrorCode = 5;
            Assert.IsFalse(hotKey.TryRegister(HotKeyModifiers.None, Keys.F24));
            Assert.AreEqual(5, Assert.Throws<Win32Exception>(() => hotKey.Register(HotKeyModifiers.None, Keys.F24)).NativeErrorCode);

            hotKey.RaisePressed(new HotKeyEventArgs(HotKeyModifiers.Win, Keys.A));
            Assert.SequenceEqual(new[] { "Win+A" }, pressed);
        }

        private static void AssertAvailable(Keys key)
        {
            using (var other = new HotKey())
            {
                Assert.IsTrue(other.TryRegister(HotKeyModifiers.None, key), key + " の登録が残っています。");
            }
        }

        private static void RunOnOtherThread(Action action)
        {
            Exception error = null;
            var thread = new Thread(() =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    error = ex;
                }
            });
            thread.Start();
            thread.Join();
            if (error != null)
            {
                throw new InvalidOperationException("別のスレッドの処理が失敗しました。", error);
            }
        }

        private static void Press(Keys key, params Keys[] modifiers)
        {
            foreach (Keys modifier in modifiers)
            {
                SendKey(modifier, false);
            }

            SendKey(key, false);
            SendKey(key, true);
            for (int i = modifiers.Length - 1; i >= 0; i--)
            {
                SendKey(modifiers[i], true);
            }
        }

        private static void SendKey(Keys key, bool isUp)
        {
            keybd_event((byte)key, 0, isUp ? KEYEVENTF_KEYUP : 0, UIntPtr.Zero);
        }

        private static void Pump(int milliseconds)
        {
            Stopwatch watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < milliseconds)
            {
                Application.DoEvents();
                Thread.Sleep(5);
            }
        }

        private void WaitForCount(int count)
        {
            Stopwatch watch = Stopwatch.StartNew();
            while (pressed.Count < count && watch.ElapsedMilliseconds < 5000)
            {
                Application.DoEvents();
                Thread.Sleep(5);
            }
        }

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        private class TestHotKey : HotKey
        {
            public int ErrorCode { get; set; }

            public bool IsDisposedForTest
            {
                get { return IsDisposed; }
            }

            public void RaisePressed(HotKeyEventArgs e)
            {
                OnPressed(e);
            }

            protected override int RegisterCore(HotKeyModifiers modifiers, Keys key)
            {
                return ErrorCode != 0 ? ErrorCode : base.RegisterCore(modifiers, key);
            }
        }
    }
}
