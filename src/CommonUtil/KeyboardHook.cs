// バージョン: 2.0.0（変更点は doc/src/KeyboardHook/index.html の「更新履歴」を参照）

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace CommonUtil
{
    /// <summary>
    /// アプリケーションがアクティブでないときも含めて、キーの押下・離上を検出するグローバル キーボード フックです。
    /// </summary>
    public class KeyboardHook : IDisposable
    {
        /// <summary>
        /// <see cref="RecentInput"/> に残す最大の文字数です。
        /// </summary>
        protected const int RecentInputMaxLength = 50;

        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int WM_SYSKEYUP = 0x0105;
        private const int LLKHF_INJECTED = 0x10;

        private readonly object syncRoot = new object();
        private readonly List<KeyboardHookItem> items = new List<KeyboardHookItem>();
        private readonly HashSet<Keys> pressedKeys = new HashSet<Keys>();
        private HookProc callback;
        private GCHandle callbackHandle;
        private IntPtr hookHandle = IntPtr.Zero;
        private string recentInput = string.Empty;
        private bool isInputDisabled;
        private bool isDebugMode;
        private bool disposed;

        /// <summary>
        /// キーボード フックを作成します（フックは開始しません）。
        /// </summary>
        public KeyboardHook()
        {
        }

        private delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

        /// <summary>
        /// キーが押されたときに発生します。
        /// </summary>
        public virtual event EventHandler<KeyboardHookEventArgs> KeyDown;

        /// <summary>
        /// キーが離されたときに発生します。
        /// </summary>
        public virtual event EventHandler<KeyboardHookEventArgs> KeyUp;

        /// <summary>
        /// 検出条件やイベントの処理で例外が発生したときに発生します。
        /// </summary>
        public virtual event ThreadExceptionEventHandler ErrorOccurred;

        /// <summary>
        /// フックを開始しているかどうかを取得します。
        /// </summary>
        public virtual bool IsRunning
        {
            get { return hookHandle != IntPtr.Zero; }
        }

        /// <summary>
        /// キー入力を捨てて、ほかのアプリケーションに渡さないようにするかどうかを取得または設定します。
        /// </summary>
        public virtual bool IsInputDisabled
        {
            get { return isInputDisabled; }
            set { isInputDisabled = value; }
        }

        /// <summary>
        /// 押されたキーをコンソールに出力するかどうかを取得または設定します。
        /// </summary>
        public virtual bool IsDebugMode
        {
            get { return isDebugMode; }
            set { isDebugMode = value; }
        }

        /// <summary>
        /// 直近に押されたキーの名前をつなげた文字列を取得します。
        /// </summary>
        public virtual string RecentInput
        {
            get { return recentInput; }
        }

        /// <summary>
        /// 登録されている検出条件を登録順に取得します。
        /// </summary>
        public virtual IList<KeyboardHookItem> Items
        {
            get
            {
                lock (syncRoot)
                {
                    return new ReadOnlyCollection<KeyboardHookItem>(items.ToArray());
                }
            }
        }

        /// <summary>
        /// 破棄済みかどうかを返します。
        /// </summary>
        protected bool IsDisposed
        {
            get { return disposed; }
        }

        /// <summary>
        /// フックを開始します。
        /// </summary>
        public virtual void Start()
        {
            ThrowIfDisposed();
            if (hookHandle != IntPtr.Zero)
            {
                return;
            }

            pressedKeys.Clear();

            // フックの処理中に Stop と Start が呼ばれても、実行中のデリゲートが GC で回収されないように使い回す
            callback = callback ?? HookCallback;

            // フックしている間は、このオブジェクトが参照されなくなっても GC で回収されないようにする
            callbackHandle = GCHandle.Alloc(callback);
            hookHandle = SetWindowsHookEx(WH_KEYBOARD_LL, callback, GetModuleHandle(null), 0);
            if (hookHandle == IntPtr.Zero)
            {
                int error = Marshal.GetLastWin32Error();
                callbackHandle.Free();
                throw new Win32Exception(error);
            }
        }

        /// <summary>
        /// フックを終了します。
        /// </summary>
        public virtual void Stop()
        {
            StopHook();
        }

        /// <summary>
        /// 検出条件を登録します。
        /// </summary>
        /// <param name="item">登録する検出条件。</param>
        public virtual void AddItem(KeyboardHookItem item)
        {
            ThrowIfNull(item, "item");
            lock (syncRoot)
            {
                if (items.Contains(item))
                {
                    throw new ArgumentException("既に登録されている検出条件です。", "item");
                }

                items.Add(item);
            }
        }

        /// <summary>
        /// 検出条件の登録を解除します。
        /// </summary>
        /// <param name="item">登録を解除する検出条件。</param>
        /// <returns>登録を解除した場合は true、登録されていなかった場合は false。</returns>
        public virtual bool RemoveItem(KeyboardHookItem item)
        {
            lock (syncRoot)
            {
                return items.Remove(item);
            }
        }

        /// <summary>
        /// すべての検出条件の登録を解除します。
        /// </summary>
        public virtual void ClearItems()
        {
            lock (syncRoot)
            {
                items.Clear();
            }
        }

        /// <summary>
        /// <see cref="RecentInput"/> を空にします。
        /// </summary>
        public virtual void ClearRecentInput()
        {
            recentInput = string.Empty;
        }

        /// <summary>
        /// フックを終了します。
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// フックを終了します。
        /// </summary>
        /// <param name="disposing"><see cref="Dispose()"/> から呼ばれた場合は true、ファイナライザーから呼ばれた場合は false。</param>
        protected virtual void Dispose(bool disposing)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            StopHook();
        }

        /// <summary>
        /// キーの押下・離上を検出条件とイベントに通知します。
        /// </summary>
        /// <param name="keyCode">キー。</param>
        /// <param name="scanCode">スキャン コード。</param>
        /// <param name="isKeyDown">押された場合は true、離された場合は false。</param>
        /// <param name="isInjected">プログラムから送られた入力の場合は true。</param>
        /// <returns>キー入力を捨てる場合は true。</returns>
        protected virtual bool ProcessKeyEvent(Keys keyCode, int scanCode, bool isKeyDown, bool isInjected)
        {
            bool isRepeat = false;
            if (isKeyDown)
            {
                isRepeat = !pressedKeys.Add(keyCode);
            }
            else
            {
                pressedKeys.Remove(keyCode);
            }

            var e = new KeyboardHookEventArgs(keyCode, scanCode, isKeyDown, isRepeat, isInjected, GetTimestamp());
            if (isKeyDown)
            {
                AppendRecentInput(keyCode);
                if (IsDebugMode)
                {
                    Guarded(() => Console.WriteLine("{0} : {1}", (int)keyCode, keyCode));
                }
            }

            foreach (KeyboardHookItem item in Items)
            {
                KeyboardHookItem current = item;
                Guarded(() =>
                {
                    if (current.IsEnabled)
                    {
                        current.HandleKeyEvent(e);
                    }
                });
            }

            if (isKeyDown)
            {
                Guarded(() => OnKeyDown(e));
            }
            else
            {
                Guarded(() => OnKeyUp(e));
            }

            // 離上を捨てると、押されたままの状態がほかのアプリケーションに残るため、押下だけを捨てる
            return isKeyDown && (IsInputDisabled || e.Handled);
        }

        /// <summary>
        /// キー入力の時刻として使う値を取得します。
        /// </summary>
        /// <returns>経過時間の計算に使うミリ秒単位の値。</returns>
        protected virtual long GetTimestamp()
        {
            return (long)(Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency);
        }

        /// <summary>
        /// <see cref="KeyDown"/> イベントを発生させます。
        /// </summary>
        /// <param name="e">イベントデータ。</param>
        protected virtual void OnKeyDown(KeyboardHookEventArgs e)
        {
            EventHandler<KeyboardHookEventArgs> handler = KeyDown;
            if (handler != null)
            {
                handler(this, e);
            }
        }

        /// <summary>
        /// <see cref="KeyUp"/> イベントを発生させます。
        /// </summary>
        /// <param name="e">イベントデータ。</param>
        protected virtual void OnKeyUp(KeyboardHookEventArgs e)
        {
            EventHandler<KeyboardHookEventArgs> handler = KeyUp;
            if (handler != null)
            {
                handler(this, e);
            }
        }

        /// <summary>
        /// <see cref="ErrorOccurred"/> イベントを発生させます。
        /// </summary>
        /// <param name="e">イベントデータ。</param>
        protected virtual void OnErrorOccurred(ThreadExceptionEventArgs e)
        {
            ThreadExceptionEventHandler handler = ErrorOccurred;
            if (handler != null)
            {
                handler(this, e);
            }
            else
            {
                WriteTrace(e.Exception);
            }
        }

        /// <summary>
        /// 破棄済みの場合に例外を投げます。
        /// </summary>
        protected void ThrowIfDisposed()
        {
            if (disposed)
            {
                throw new ObjectDisposedException(GetType().FullName);
            }
        }

        /// <summary>
        /// 例外の型と発生場所をデバッグ出力に書き出します。
        /// </summary>
        private static void WriteTrace(Exception exception)
        {
            // メッセージには入力したキーなどの機密情報が入ることがあるため、出力しない
            Trace.WriteLine(exception.GetType().FullName + Environment.NewLine + exception.StackTrace);
        }

        private void StopHook()
        {
            if (hookHandle == IntPtr.Zero)
            {
                return;
            }

            UnhookWindowsHookEx(hookHandle);
            hookHandle = IntPtr.Zero;
            callbackHandle.Free();
        }

        private void AppendRecentInput(Keys keyCode)
        {
            string text = recentInput + keyCode;
            recentInput = text.Length > RecentInputMaxLength
                ? text.Substring(text.Length - RecentInputMaxLength)
                : text;
        }

        private void Guarded(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                OnErrorOccurred(new ThreadExceptionEventArgs(ex));
            }
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                try
                {
                    int message = wParam.ToInt32();
                    bool isKeyDown = message == WM_KEYDOWN || message == WM_SYSKEYDOWN;
                    if (isKeyDown || message == WM_KEYUP || message == WM_SYSKEYUP)
                    {
                        var data = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
                        bool isInjected = (data.flags & LLKHF_INJECTED) != 0;
                        if (ProcessKeyEvent((Keys)data.vkCode, data.scanCode, isKeyDown, isInjected))
                        {
                            return new IntPtr(1);
                        }
                    }
                }
                catch (Exception ex)
                {
                    // Windows から呼ばれる処理なので、例外を外に出さない
                    WriteTrace(ex);
                }
            }

            return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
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

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        // 値はマーシャリングで設定されるため、未割り当ての警告を抑止する
#pragma warning disable 0649
        [StructLayout(LayoutKind.Sequential)]
        private struct KBDLLHOOKSTRUCT
        {
            public int vkCode;
            public int scanCode;
            public int flags;
            public int time;
            public IntPtr dwExtraInfo;
        }
#pragma warning restore 0649
    }

    /// <summary>
    /// <see cref="KeyboardHook"/> で検出したキーの押下・離上の情報を表します。
    /// </summary>
    public class KeyboardHookEventArgs : EventArgs
    {
        private readonly Keys keyCode;
        private readonly int scanCode;
        private readonly bool isKeyDown;
        private readonly bool isRepeat;
        private readonly bool isInjected;
        private readonly long timestamp;
        private bool handled;

        /// <summary>
        /// キーの押下・離上の情報を作成します。
        /// </summary>
        /// <param name="keyCode">キー。</param>
        /// <param name="scanCode">スキャン コード。</param>
        /// <param name="isKeyDown">押された場合は true、離された場合は false。</param>
        /// <param name="isRepeat">押し続けたことによる繰り返しの場合は true。</param>
        /// <param name="isInjected">プログラムから送られた入力の場合は true。</param>
        /// <param name="timestamp">経過時間の計算に使うミリ秒単位の値。</param>
        public KeyboardHookEventArgs(Keys keyCode, int scanCode, bool isKeyDown, bool isRepeat, bool isInjected, long timestamp)
        {
            this.keyCode = keyCode;
            this.scanCode = scanCode;
            this.isKeyDown = isKeyDown;
            this.isRepeat = isRepeat;
            this.isInjected = isInjected;
            this.timestamp = timestamp;
        }

        /// <summary>
        /// キーを取得します。
        /// </summary>
        public virtual Keys KeyCode
        {
            get { return keyCode; }
        }

        /// <summary>
        /// スキャン コードを取得します。
        /// </summary>
        public virtual int ScanCode
        {
            get { return scanCode; }
        }

        /// <summary>
        /// キーが押されたかどうかを取得します（離された場合は false）。
        /// </summary>
        public virtual bool IsKeyDown
        {
            get { return isKeyDown; }
        }

        /// <summary>
        /// 押し続けたことによる繰り返しの押下かどうかを取得します。
        /// </summary>
        public virtual bool IsRepeat
        {
            get { return isRepeat; }
        }

        /// <summary>
        /// プログラムから送られた入力かどうかを取得します。
        /// </summary>
        public virtual bool IsInjected
        {
            get { return isInjected; }
        }

        /// <summary>
        /// 経過時間の計算に使うミリ秒単位の値を取得します。
        /// </summary>
        public virtual long Timestamp
        {
            get { return timestamp; }
        }

        /// <summary>
        /// このキーの押下を捨てて、ほかのアプリケーションに渡さないようにするかどうかを取得または設定します。
        /// </summary>
        public virtual bool Handled
        {
            get { return handled; }
            set { handled = value; }
        }
    }

    /// <summary>
    /// <see cref="KeyboardHook"/> に登録する検出条件の基底クラスです。
    /// </summary>
    public abstract class KeyboardHookItem
    {
        private volatile bool isEnabled = true;
        private int detected;

        /// <summary>
        /// 条件に合う入力を検出したときに発生します。
        /// </summary>
        public virtual event EventHandler Detected;

        /// <summary>
        /// 有効かどうかを取得または設定します。
        /// </summary>
        public virtual bool IsEnabled
        {
            get
            {
                return isEnabled;
            }

            set
            {
                isEnabled = value;
                if (!value)
                {
                    Reset();
                }
            }
        }

        /// <summary>
        /// キーの押下・離上を処理します。
        /// </summary>
        /// <param name="e">キーの押下・離上の情報。</param>
        public abstract void HandleKeyEvent(KeyboardHookEventArgs e);

        /// <summary>
        /// 前回の呼び出しの後に検出したかどうかを返し、検出した状態を解除します。
        /// </summary>
        /// <returns>検出していた場合は true。</returns>
        public virtual bool TakeDetected()
        {
            return Interlocked.Exchange(ref detected, 0) != 0;
        }

        /// <summary>
        /// 入力の途中の状態と、検出した状態を消去します。
        /// </summary>
        public virtual void Reset()
        {
            Interlocked.Exchange(ref detected, 0);
        }

        /// <summary>
        /// 検出した状態にして、<see cref="Detected"/> イベントを発生させます。
        /// </summary>
        /// <param name="e">イベントデータ。</param>
        protected virtual void OnDetected(EventArgs e)
        {
            Interlocked.Exchange(ref detected, 1);
            EventHandler handler = Detected;
            if (handler != null)
            {
                handler(this, e);
            }
        }
    }

    /// <summary>
    /// 同じキーの複数回押しや、複数のキーの順次押しを検出する汎用の検出条件です。
    /// </summary>
    public class KeyboardHookSequence : KeyboardHookItem
    {
        /// <summary>
        /// <see cref="MaxInterval"/> の既定値（ミリ秒）です。
        /// </summary>
        protected const int DefaultMaxInterval = 1000;

        private readonly ReadOnlyCollection<Keys> sequence;
        private readonly List<Keys> history = new List<Keys>();
        private Keys pressedKey = Keys.None;
        private long lastTimestamp;
        private int maxInterval;
        private bool detectsOnKeyDown;

        /// <summary>
        /// 順に押すキーを指定して作成します。
        /// </summary>
        /// <param name="keys">順に押すキー。</param>
        public KeyboardHookSequence(params Keys[] keys)
            : this(keys, DefaultMaxInterval)
        {
        }

        /// <summary>
        /// 順に押すキーと、操作の間隔の上限を指定して作成します。
        /// </summary>
        /// <param name="keys">順に押すキー。</param>
        /// <param name="maxInterval">操作の間隔の上限（ミリ秒）。0 の場合は制限なし。</param>
        public KeyboardHookSequence(IEnumerable<Keys> keys, int maxInterval)
        {
            ThrowIfNull(keys, "keys");
            ThrowIfOutOfRange(maxInterval, 0, int.MaxValue, "maxInterval");

            var list = new List<Keys>(keys);
            if (list.Count == 0)
            {
                throw new ArgumentException("キーを 1 つ以上指定してください。", "keys");
            }

            foreach (Keys key in list)
            {
                ThrowIfInvalidKey(key, "keys");
            }

            this.sequence = list.AsReadOnly();
            this.maxInterval = maxInterval;
        }

        /// <summary>
        /// 同じキーを押す回数を指定して作成します。
        /// </summary>
        /// <param name="key">押すキー。</param>
        /// <param name="count">押す回数。</param>
        public KeyboardHookSequence(Keys key, int count)
            : this(key, count, DefaultMaxInterval)
        {
        }

        /// <summary>
        /// 同じキーを押す回数と、操作の間隔の上限を指定して作成します。
        /// </summary>
        /// <param name="key">押すキー。</param>
        /// <param name="count">押す回数。</param>
        /// <param name="maxInterval">操作の間隔の上限（ミリ秒）。0 の場合は制限なし。</param>
        public KeyboardHookSequence(Keys key, int count, int maxInterval)
            : this(RepeatKey(key, count), maxInterval)
        {
        }

        /// <summary>
        /// 順に押すキーを取得します。
        /// </summary>
        public virtual IList<Keys> Sequence
        {
            get { return sequence; }
        }

        /// <summary>
        /// 操作（押下・離上）の間隔の上限（ミリ秒）を取得または設定します。0 の場合は制限しません。
        /// </summary>
        public virtual int MaxInterval
        {
            get
            {
                return maxInterval;
            }

            set
            {
                ThrowIfOutOfRange(value, 0, int.MaxValue, "value");
                maxInterval = value;
            }
        }

        /// <summary>
        /// 最後のキーを離したときではなく、押したときに検出するかどうかを取得または設定します。
        /// </summary>
        public virtual bool DetectsOnKeyDown
        {
            get { return detectsOnKeyDown; }
            set { detectsOnKeyDown = value; }
        }

        /// <summary>
        /// キーの押下・離上を処理します。
        /// </summary>
        /// <param name="e">キーの押下・離上の情報。</param>
        public override void HandleKeyEvent(KeyboardHookEventArgs e)
        {
            ThrowIfNull(e, "e");
            if (e.IsRepeat)
            {
                return;
            }

            if (MaxInterval > 0 && e.Timestamp - lastTimestamp > MaxInterval)
            {
                ClearProgress();
            }

            if (e.IsKeyDown)
            {
                HandleKeyDown(e);
            }
            else if (pressedKey != Keys.None && e.KeyCode == pressedKey)
            {
                history.Add(pressedKey);
                pressedKey = Keys.None;
                lastTimestamp = e.Timestamp;
                if (history.Count >= Sequence.Count)
                {
                    Complete();
                }
            }
        }

        /// <summary>
        /// 入力の途中の状態と、検出した状態を消去します。
        /// </summary>
        public override void Reset()
        {
            ClearProgress();
            base.Reset();
        }

        /// <summary>
        /// 押されたキーが、指定したキーに当たるかどうかを返します。
        /// </summary>
        /// <param name="expected">指定したキー。</param>
        /// <param name="actual">押されたキー。</param>
        /// <returns>当たる場合は true。</returns>
        protected virtual bool IsMatch(Keys expected, Keys actual)
        {
            switch (expected)
            {
                // フックでは左右どちらかのキーとして通知されるため、左右を区別しないキーは両方に一致させる
                case Keys.ControlKey:
                    return actual == Keys.ControlKey || actual == Keys.LControlKey || actual == Keys.RControlKey;
                case Keys.ShiftKey:
                    return actual == Keys.ShiftKey || actual == Keys.LShiftKey || actual == Keys.RShiftKey;
                case Keys.Menu:
                    return actual == Keys.Menu || actual == Keys.LMenu || actual == Keys.RMenu;
                default:
                    return actual == expected;
            }
        }

        private static IEnumerable<Keys> RepeatKey(Keys key, int count)
        {
            ThrowIfInvalidKey(key, "key");
            ThrowIfOutOfRange(count, 1, int.MaxValue, "count");
            var keys = new List<Keys>();
            for (int i = 0; i < count; i++)
            {
                keys.Add(key);
            }

            return keys;
        }

        private void HandleKeyDown(KeyboardHookEventArgs e)
        {
            if (pressedKey != Keys.None)
            {
                // 前のキーを離す前に別のキーが押された場合（同時押し）は、最初からやり直す
                ClearProgress();
            }

            // 途中で違うキーが押されても、直近の入力が先頭部分に一致していれば続きとして扱う
            while (!MatchesNext(e.KeyCode))
            {
                if (history.Count == 0)
                {
                    return;
                }

                history.RemoveAt(0);
            }

            pressedKey = e.KeyCode;
            lastTimestamp = e.Timestamp;
            if (DetectsOnKeyDown && history.Count + 1 >= Sequence.Count)
            {
                Complete();
            }
        }

        private bool MatchesNext(Keys keyCode)
        {
            for (int i = 0; i < history.Count; i++)
            {
                if (!IsMatch(Sequence[i], history[i]))
                {
                    return false;
                }
            }

            return IsMatch(Sequence[history.Count], keyCode);
        }

        private void Complete()
        {
            ClearProgress();
            OnDetected(EventArgs.Empty);
        }

        private void ClearProgress()
        {
            history.Clear();
            pressedKey = Keys.None;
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
        /// 値が範囲外の場合に <see cref="ArgumentOutOfRangeException"/> を投げます。
        /// </summary>
        private static void ThrowIfOutOfRange(int value, int min, int max, string paramName)
        {
            if (value < min || value > max)
            {
                throw new ArgumentOutOfRangeException(
                    paramName,
                    value,
                    string.Format("{0} 以上 {1} 以下の値を指定してください。", min, max));
            }
        }

        /// <summary>
        /// フックで通知されないキー（None や、Keys.Control などの修飾キーの組み合わせ）の場合に例外を投げます。
        /// </summary>
        private static void ThrowIfInvalidKey(Keys key, string paramName)
        {
            if (key == Keys.None || (key & Keys.KeyCode) != key)
            {
                throw new ArgumentException(
                    "単独のキーを指定してください（Keys.Control などではなく Keys.ControlKey などを使います）。", paramName);
            }
        }
    }

    /// <summary>
    /// 押された英字・数字キーを文字列としてためる検出条件です。
    /// </summary>
    public class KeyboardHookTextInput : KeyboardHookItem
    {
        /// <summary>
        /// <see cref="MaxInterval"/> の既定値（ミリ秒）です。
        /// </summary>
        protected const int DefaultMaxInterval = 3000;

        private volatile string text = string.Empty;
        private long lastTimestamp;
        private int maxInterval;

        /// <summary>
        /// 入力の間隔の上限を 3 秒にして作成します。
        /// </summary>
        public KeyboardHookTextInput()
            : this(DefaultMaxInterval)
        {
        }

        /// <summary>
        /// 入力の間隔の上限を指定して作成します。
        /// </summary>
        /// <param name="maxInterval">入力の間隔の上限（ミリ秒）。0 の場合は制限なし。</param>
        public KeyboardHookTextInput(int maxInterval)
        {
            ThrowIfOutOfRange(maxInterval, 0, int.MaxValue, "maxInterval");
            this.maxInterval = maxInterval;
        }

        /// <summary>
        /// 入力された文字列を取得します。
        /// </summary>
        public virtual string Text
        {
            get { return text; }
        }

        /// <summary>
        /// 入力（キーの押下）の間隔の上限（ミリ秒）を取得または設定します。0 の場合は制限しません。
        /// </summary>
        public virtual int MaxInterval
        {
            get
            {
                return maxInterval;
            }

            set
            {
                ThrowIfOutOfRange(value, 0, int.MaxValue, "value");
                maxInterval = value;
            }
        }

        /// <summary>
        /// キーの押下・離上を処理します。
        /// </summary>
        /// <param name="e">キーの押下・離上の情報。</param>
        public override void HandleKeyEvent(KeyboardHookEventArgs e)
        {
            if (e == null)
            {
                throw new ArgumentNullException("e");
            }

            if (!e.IsKeyDown)
            {
                return;
            }

            string current = text;
            if (MaxInterval > 0 && e.Timestamp - lastTimestamp > MaxInterval)
            {
                current = string.Empty;
            }

            lastTimestamp = e.Timestamp;
            if (IsClearKey(e.KeyCode))
            {
                current = string.Empty;
            }
            else if (e.KeyCode == Keys.Back)
            {
                // 空のときの Back は無視する
                current = current.Length > 0 ? current.Substring(0, current.Length - 1) : current;
            }
            else
            {
                current += GetInputText(e.KeyCode);
            }

            text = current;
        }

        /// <summary>
        /// 入力された文字列と、検出した状態を消去します。
        /// </summary>
        public override void Reset()
        {
            text = string.Empty;
            base.Reset();
        }

        /// <summary>
        /// 入力された文字列を消去するキーかどうかを返します。
        /// </summary>
        /// <param name="keyCode">押されたキー。</param>
        /// <returns>消去するキーの場合は true。</returns>
        protected virtual bool IsClearKey(Keys keyCode)
        {
            return keyCode == Keys.Escape || keyCode == Keys.LControlKey || keyCode == Keys.RControlKey;
        }

        /// <summary>
        /// キーに対応する文字列を返します。
        /// </summary>
        /// <param name="keyCode">押されたキー。</param>
        /// <returns>追加する文字列。対象外のキーの場合は空文字列。</returns>
        protected virtual string GetInputText(Keys keyCode)
        {
            if (keyCode >= Keys.A && keyCode <= Keys.Z)
            {
                return keyCode.ToString();
            }

            if (keyCode >= Keys.D0 && keyCode <= Keys.D9)
            {
                return ((char)('0' + (keyCode - Keys.D0))).ToString();
            }

            if (keyCode >= Keys.NumPad0 && keyCode <= Keys.NumPad9)
            {
                return ((char)('0' + (keyCode - Keys.NumPad0))).ToString();
            }

            return string.Empty;
        }

        /// <summary>
        /// 値が範囲外の場合に <see cref="ArgumentOutOfRangeException"/> を投げます。
        /// </summary>
        private static void ThrowIfOutOfRange(int value, int min, int max, string paramName)
        {
            if (value < min || value > max)
            {
                throw new ArgumentOutOfRangeException(
                    paramName,
                    value,
                    string.Format("{0} 以上 {1} 以下の値を指定してください。", min, max));
            }
        }
    }
}
