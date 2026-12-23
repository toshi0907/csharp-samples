// バージョン: 1.0.0（変更点は KeyboardHook.md の「更新履歴」を参照）

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CommonUtil
{
    /// <summary>
    /// すべてのアプリケーションのキー入力を受け取るグローバル キーボード フックです。
    /// </summary>
    public class KeyboardHook : IDisposable
    {
        /// <summary>
        /// <see cref="RecentInput"/> に残す最大の文字数です。
        /// </summary>
        protected const int MaxRecentInputLength = 50;

        /// <summary>
        /// 低レベル キーボード フックを表す SetWindowsHookEx の値です。
        /// </summary>
        private const int WhKeyboardLowLevel = 13;

        /// <summary>
        /// キーが押されたことを表すメッセージです。
        /// </summary>
        private const int WmKeyDown = 0x0100;

        /// <summary>
        /// キーが離されたことを表すメッセージです。
        /// </summary>
        private const int WmKeyUp = 0x0101;

        /// <summary>
        /// Alt キーと一緒にキーが押されたことを表すメッセージです。
        /// </summary>
        private const int WmSysKeyDown = 0x0104;

        /// <summary>
        /// Alt キーと一緒に押されたキーが離されたことを表すメッセージです。
        /// </summary>
        private const int WmSysKeyUp = 0x0105;

        /// <summary>
        /// 押下が続いたときに、押したままによる自動リピートとみなす最大の間隔（ミリ秒）です。
        /// </summary>
        private const uint MaxRepeatInterval = 2000;

        private readonly List<KeyboardHookItem> items = new List<KeyboardHookItem>();
        private readonly Dictionary<Keys, int> pressedKeys = new Dictionary<Keys, int>();
        private readonly NativeMethods.LowLevelKeyboardProc callback;
        private GCHandle callbackHandle;
        private IntPtr hookHandle = IntPtr.Zero;
        private string recentInput = string.Empty;
        private bool debugMode;
        private bool inputDisabled;
        private bool disposed;

        /// <summary>
        /// キーボード フックを作成します（開始はしません）。
        /// </summary>
        public KeyboardHook()
        {
            callback = OnNativeCallback;
        }

        /// <summary>
        /// キーが押されたときに発生します。
        /// </summary>
        public virtual event EventHandler<KeyboardHookEventArgs> KeyDown;

        /// <summary>
        /// キーが離されたときに発生します。
        /// </summary>
        public virtual event EventHandler<KeyboardHookEventArgs> KeyUp;

        /// <summary>
        /// フックを開始しているかどうかを取得します。
        /// </summary>
        public virtual bool IsRunning
        {
            get { return hookHandle != IntPtr.Zero; }
        }

        /// <summary>
        /// キー入力を捨てて、他のアプリケーションに渡さないかどうかを取得または設定します。
        /// </summary>
        public virtual bool IsInputDisabled
        {
            get { return inputDisabled; }
            set { inputDisabled = value; }
        }

        /// <summary>
        /// 押されたキーを <see cref="RecentInput"/> に記録し、コンソールに出力するかどうかを取得または設定します。
        /// </summary>
        public virtual bool IsDebugMode
        {
            get { return debugMode; }
            set { debugMode = value; }
        }

        /// <summary>
        /// デバッグ モードの間に押されたキーの名前をつなげた文字列（末尾の最大 50 文字）を取得します。
        /// </summary>
        public virtual string RecentInput
        {
            get { return recentInput; }
        }

        /// <summary>
        /// 登録されている検出項目を登録順に取得します。
        /// </summary>
        public virtual IList<KeyboardHookItem> Items
        {
            get { return new ReadOnlyCollection<KeyboardHookItem>(items); }
        }

        /// <summary>
        /// 破棄済みかどうかを取得します。
        /// </summary>
        protected bool IsDisposed
        {
            get { return disposed; }
        }

        /// <summary>
        /// 検出項目を登録します。
        /// </summary>
        /// <param name="item">登録する検出項目。</param>
        public virtual void AddItem(KeyboardHookItem item)
        {
            ThrowIfDisposed();
            ThrowIfNull(item, "item");
            if (items.Contains(item))
            {
                throw new ArgumentException("すでに登録されている検出項目です。", "item");
            }

            items.Add(item);
        }

        /// <summary>
        /// 検出項目の登録を解除します。
        /// </summary>
        /// <param name="item">解除する検出項目。</param>
        /// <returns>解除した場合は true、登録されていない場合は false。</returns>
        public virtual bool RemoveItem(KeyboardHookItem item)
        {
            return items.Remove(item);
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

            // フック中にデリゲートが GC で回収されると、呼び出し時にプロセスが異常終了する
            callbackHandle = GCHandle.Alloc(callback);
            hookHandle = NativeMethods.SetWindowsHookEx(WhKeyboardLowLevel, callback, NativeMethods.GetModuleHandle(null), 0);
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
        /// フックを終了し、検出項目の登録をすべて解除します。
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// 使用しているリソースを解放します。
        /// </summary>
        /// <param name="disposing"><see cref="Dispose()"/> から呼ばれた場合は true。</param>
        protected virtual void Dispose(bool disposing)
        {
            if (disposed)
            {
                return;
            }

            if (disposing)
            {
                StopHook();
                items.Clear();
            }

            disposed = true;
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
        /// フックのメッセージを解析し、キー入力の処理を呼び出します。
        /// </summary>
        /// <param name="wParam">キーボード メッセージの種類。</param>
        /// <param name="lParam">キー入力の情報（KBDLLHOOKSTRUCT）へのポインター。</param>
        /// <returns>キー入力を捨てる場合は true。</returns>
        protected virtual bool ProcessMessage(IntPtr wParam, IntPtr lParam)
        {
            int message = wParam.ToInt32();
            bool isDown = message == WmKeyDown || message == WmSysKeyDown;
            if (!isDown && message != WmKeyUp && message != WmSysKeyUp)
            {
                return false;
            }

            // 構造体の先頭のメンバーが仮想キー コード
            var key = (Keys)Marshal.ReadInt32(lParam);
            return ProcessKey(key, isDown, Environment.TickCount);
        }

        /// <summary>
        /// 1 回のキー入力を処理し、イベントの発生と検出項目への通知を行います。
        /// </summary>
        /// <param name="key">キー。</param>
        /// <param name="isKeyDown">押された場合は true、離された場合は false。</param>
        /// <param name="tickCount">キー入力の時刻（<see cref="Environment.TickCount"/> の値）。</param>
        /// <returns>キー入力を捨てる場合は true。</returns>
        protected virtual bool ProcessKey(Keys key, bool isKeyDown, int tickCount)
        {
            var e = new KeyboardHookEventArgs(key, isKeyDown, UpdatePressedKey(key, isKeyDown, tickCount), tickCount);
            if (isKeyDown && IsDebugMode)
            {
                RecordInput(e);
            }

            try
            {
                if (isKeyDown)
                {
                    OnKeyDown(e);
                }
                else
                {
                    OnKeyUp(e);
                }
            }
            catch (Exception ex)
            {
                OnHookError(ex);
            }

            // イベントの処理中に登録や解除をされてもよいように、コピーに対して通知する
            foreach (KeyboardHookItem item in items.ToArray())
            {
                try
                {
                    if (item.IsEnabled)
                    {
                        item.ProcessKey(e);
                    }
                }
                catch (Exception ex)
                {
                    OnHookError(ex);
                }
            }

            // 離した通知まで捨てると、押されたままの状態が他のアプリケーションに残る
            return isKeyDown && (IsInputDisabled || e.Handled);
        }

        /// <summary>
        /// <see cref="KeyDown"/> イベントを発生させます。
        /// </summary>
        /// <param name="e">キー入力の情報。</param>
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
        /// <param name="e">キー入力の情報。</param>
        protected virtual void OnKeyUp(KeyboardHookEventArgs e)
        {
            EventHandler<KeyboardHookEventArgs> handler = KeyUp;
            if (handler != null)
            {
                handler(this, e);
            }
        }

        /// <summary>
        /// キー入力の処理中に発生した例外を処理します（既定ではコンソールに出力します）。
        /// </summary>
        /// <param name="exception">発生した例外。</param>
        protected virtual void OnHookError(Exception exception)
        {
            Console.WriteLine(exception);
        }

        /// <summary>
        /// 押されたキーを <see cref="RecentInput"/> に記録し、コンソールに出力します。
        /// </summary>
        /// <param name="e">キー入力の情報。</param>
        protected virtual void RecordInput(KeyboardHookEventArgs e)
        {
            string text = recentInput + e.Key;
            recentInput = text.Length > MaxRecentInputLength ? text.Substring(text.Length - MaxRecentInputLength) : text;
            Console.WriteLine("{0} : {1}", (int)e.Key, e.Key);
        }

        private static void ThrowIfNull(object value, string paramName)
        {
            if (value == null)
            {
                throw new ArgumentNullException(paramName);
            }
        }

        /// <summary>
        /// 押されているキーの記録を更新し、自動リピートによる押下かどうかを返します。
        /// </summary>
        private bool UpdatePressedKey(Keys key, bool isKeyDown, int tickCount)
        {
            if (!isKeyDown)
            {
                pressedKeys.Remove(key);
                return false;
            }

            // 画面のロック中などに離されると通知が届かないため、間隔が空いた押下は新しい押下とみなす
            int lastTickCount;
            bool isRepeat = pressedKeys.TryGetValue(key, out lastTickCount)
                && unchecked((uint)(tickCount - lastTickCount)) <= MaxRepeatInterval;
            pressedKeys[key] = tickCount;
            return isRepeat;
        }

        private void StopHook()
        {
            if (hookHandle == IntPtr.Zero)
            {
                return;
            }

            // 失敗するのはすでに解除されている場合なので、結果にかかわらず終了した状態にする
            NativeMethods.UnhookWindowsHookEx(hookHandle);
            hookHandle = IntPtr.Zero;
            callbackHandle.Free();
            pressedKeys.Clear();
        }

        private IntPtr OnNativeCallback(int code, IntPtr wParam, IntPtr lParam)
        {
            // 例外をネイティブ コードに伝えるとプロセスが異常終了する
            try
            {
                if (code >= 0 && ProcessMessage(wParam, lParam))
                {
                    return new IntPtr(1);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
            }

            return NativeMethods.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        }

        /// <summary>
        /// Win32 API の宣言です。
        /// </summary>
        private static class NativeMethods
        {
            public delegate IntPtr LowLevelKeyboardProc(int code, IntPtr wParam, IntPtr lParam);

            [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc callback, IntPtr module, uint threadId);

            [DllImport("user32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool UnhookWindowsHookEx(IntPtr hook);

            [DllImport("user32.dll")]
            public static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            public static extern IntPtr GetModuleHandle(string moduleName);
        }
    }

    /// <summary>
    /// <see cref="KeyboardHook"/> が受け取った 1 回のキー入力の情報です。
    /// </summary>
    public class KeyboardHookEventArgs : EventArgs
    {
        private readonly Keys key;
        private readonly bool isKeyDown;
        private readonly bool isRepeat;
        private readonly int tickCount;
        private bool handled;

        /// <summary>
        /// キー入力の情報を作成します。
        /// </summary>
        /// <param name="key">キー。</param>
        /// <param name="isKeyDown">押された場合は true、離された場合は false。</param>
        /// <param name="isRepeat">押したままによる自動リピートの場合は true。</param>
        /// <param name="tickCount">キー入力の時刻（<see cref="Environment.TickCount"/> の値）。</param>
        public KeyboardHookEventArgs(Keys key, bool isKeyDown, bool isRepeat, int tickCount)
        {
            this.key = key;
            this.isKeyDown = isKeyDown;
            this.isRepeat = isRepeat;
            this.tickCount = tickCount;
        }

        /// <summary>
        /// キーを取得します（修飾キーは左右を区別した値）。
        /// </summary>
        public virtual Keys Key
        {
            get { return key; }
        }

        /// <summary>
        /// 押された場合は true、離された場合は false を取得します。
        /// </summary>
        public virtual bool IsKeyDown
        {
            get { return isKeyDown; }
        }

        /// <summary>
        /// 押したままによる自動リピートかどうかを取得します。
        /// </summary>
        public virtual bool IsRepeat
        {
            get { return isRepeat; }
        }

        /// <summary>
        /// キー入力の時刻（<see cref="Environment.TickCount"/> の値）を取得します。
        /// </summary>
        public virtual int TickCount
        {
            get { return tickCount; }
        }

        /// <summary>
        /// このキーの押下を捨てて、他のアプリケーションに渡さないかどうかを取得または設定します。
        /// </summary>
        public virtual bool Handled
        {
            get { return handled; }
            set { handled = value; }
        }
    }

    /// <summary>
    /// <see cref="KeyboardHook"/> に登録して、特定のキー操作を検出する項目の基底クラスです。
    /// </summary>
    public abstract class KeyboardHookItem
    {
        private bool enabled = true;
        private bool detected;

        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected KeyboardHookItem()
        {
        }

        /// <summary>
        /// キー操作を検出したときに発生します。
        /// </summary>
        public virtual event EventHandler Detected;

        /// <summary>
        /// 検出が有効かどうかを取得または設定します（無効にすると途中の状態を消します）。
        /// </summary>
        public virtual bool IsEnabled
        {
            get
            {
                return enabled;
            }

            set
            {
                enabled = value;
                if (!value)
                {
                    Reset();
                }
            }
        }

        /// <summary>
        /// キー入力を受け取り、検出の状態を更新します。
        /// </summary>
        /// <param name="e">キー入力の情報。</param>
        public abstract void ProcessKey(KeyboardHookEventArgs e);

        /// <summary>
        /// 前回の呼び出しの後に検出したかどうかを返し、検出済みの状態を消します。
        /// </summary>
        /// <returns>検出していた場合は true。</returns>
        public virtual bool TakeDetected()
        {
            bool result = detected;
            detected = false;
            return result;
        }

        /// <summary>
        /// 検出済みの状態と、途中まで進んだ検出の状態を消します。
        /// </summary>
        public virtual void Reset()
        {
            detected = false;
        }

        /// <summary>
        /// 検出済みの状態にして、<see cref="Detected"/> イベントを発生させます。
        /// </summary>
        /// <param name="e">イベントの情報。</param>
        protected virtual void OnDetected(EventArgs e)
        {
            detected = true;
            EventHandler handler = Detected;
            if (handler != null)
            {
                handler(this, e);
            }
        }

        /// <summary>
        /// 前回の時刻から、指定した間隔を超えて経過したかどうかを返します。
        /// </summary>
        /// <param name="lastTickCount">前回の時刻。</param>
        /// <param name="tickCount">現在の時刻。</param>
        /// <param name="interval">間隔（<see cref="TimeSpan.Zero"/> の場合は無制限）。</param>
        /// <returns>間隔を超えた場合は true。</returns>
        protected static bool IsExpired(int lastTickCount, int tickCount, TimeSpan interval)
        {
            // TickCount は約 49.7 日で一周するため、符号なしの差で比べる
            return interval > TimeSpan.Zero && unchecked((uint)(tickCount - lastTickCount)) > interval.TotalMilliseconds;
        }
    }

    /// <summary>
    /// 同じキーの複数回押しや、複数のキーの順次押しを検出する汎用の項目です。
    /// </summary>
    public class KeySequenceHookItem : KeyboardHookItem
    {
        private readonly Keys[] keys;
        private TimeSpan maxInterval = TimeSpan.FromSeconds(1);
        private bool detectOnKeyDown;
        private int matchedCount;
        private bool waitingKeyUp;
        private int lastTickCount;

        /// <summary>
        /// 指定したキーを順に押したことを検出する項目を作成します。
        /// </summary>
        /// <param name="keys">押す順に並べたキー。</param>
        public KeySequenceHookItem(params Keys[] keys)
        {
            ThrowIfNull(keys, "keys");
            if (keys.Length == 0)
            {
                throw new ArgumentException("キーを 1 つ以上指定してください。", "keys");
            }

            foreach (Keys key in keys)
            {
                ThrowIfInvalidKey(key, "keys");
            }

            this.keys = (Keys[])keys.Clone();
        }

        /// <summary>
        /// 同じキーを指定した回数続けて押したことを検出する項目を作成します。
        /// </summary>
        /// <param name="key">キー。</param>
        /// <param name="count">押す回数。</param>
        public KeySequenceHookItem(Keys key, int count)
        {
            ThrowIfInvalidKey(key, "key");
            ThrowIfOutOfRange(count, 1, 100, "count");
            keys = new Keys[count];
            for (int i = 0; i < count; i++)
            {
                keys[i] = key;
            }
        }

        /// <summary>
        /// 検出するキーを、押す順に取得します。
        /// </summary>
        public virtual IList<Keys> KeySequence
        {
            get { return new ReadOnlyCollection<Keys>(keys); }
        }

        /// <summary>
        /// キーを押す・離す操作の間隔の上限を取得または設定します（既定は 1 秒、<see cref="TimeSpan.Zero"/> で無制限）。
        /// </summary>
        public virtual TimeSpan MaxInterval
        {
            get
            {
                return maxInterval;
            }

            set
            {
                if (value < TimeSpan.Zero)
                {
                    throw new ArgumentOutOfRangeException("value", value, "0 以上の時間を指定してください。");
                }

                maxInterval = value;
            }
        }

        /// <summary>
        /// 最後のキーを離したときではなく、押したときに検出するかどうかを取得または設定します。
        /// </summary>
        public virtual bool DetectOnKeyDown
        {
            get { return detectOnKeyDown; }
            set { detectOnKeyDown = value; }
        }

        /// <summary>
        /// キー入力を受け取り、キーの並びと比べて検出の状態を更新します。
        /// </summary>
        /// <param name="e">キー入力の情報。</param>
        public override void ProcessKey(KeyboardHookEventArgs e)
        {
            ThrowIfNull(e, "e");
            if (e.IsRepeat)
            {
                return;
            }

            if (IsExpired(lastTickCount, e.TickCount, MaxInterval))
            {
                ResetProgress();
            }

            if (e.IsKeyDown)
            {
                ProcessKeyDown(e);
            }
            else if (waitingKeyUp && IsSameKey(keys[matchedCount], e.Key))
            {
                waitingKeyUp = false;
                lastTickCount = e.TickCount;
                Advance();
            }
        }

        /// <summary>
        /// 検出済みの状態と、途中まで押したキーの状態を消します。
        /// </summary>
        public override void Reset()
        {
            base.Reset();
            ResetProgress();
        }

        /// <summary>
        /// 入力されたキーが指定したキーに当たるかどうかを返します。
        /// </summary>
        /// <param name="expected">指定したキー（左右を区別しない修飾キーも可）。</param>
        /// <param name="actual">入力されたキー。</param>
        /// <returns>当たる場合は true。</returns>
        protected virtual bool IsSameKey(Keys expected, Keys actual)
        {
            switch (expected)
            {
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

        private static void ThrowIfNull(object value, string paramName)
        {
            if (value == null)
            {
                throw new ArgumentNullException(paramName);
            }
        }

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

        private static void ThrowIfInvalidKey(Keys key, string paramName)
        {
            // Keys.Control などの修飾フラグはフックに届かないため、指定の間違いとして知らせる
            if (key == Keys.None || (key & Keys.Modifiers) != Keys.None)
            {
                throw new ArgumentException(
                    "Keys.None や修飾フラグ（Keys.Control など）は指定できません。修飾キーは Keys.ControlKey などを指定してください。",
                    paramName);
            }
        }

        private void ProcessKeyDown(KeyboardHookEventArgs e)
        {
            if (waitingKeyUp)
            {
                // 前のキーを離す前に別のキーを押した場合（Ctrl+C など）は、最初からやり直す
                ResetProgress();
            }

            while (matchedCount > 0 && !IsSameKey(keys[matchedCount], e.Key))
            {
                matchedCount = GetFallbackCount(matchedCount);
            }

            if (!IsSameKey(keys[matchedCount], e.Key))
            {
                return;
            }

            lastTickCount = e.TickCount;
            if (DetectOnKeyDown && matchedCount == keys.Length - 1)
            {
                Advance();
            }
            else
            {
                waitingKeyUp = true;
            }
        }

        /// <summary>
        /// 一致したキーの末尾が並びの先頭と重なる最大の数を返します（A, A, B の検出中に A を 3 回押した場合など）。
        /// </summary>
        private int GetFallbackCount(int count)
        {
            for (int length = count - 1; length > 0; length--)
            {
                bool matches = true;
                for (int i = 0; i < length && matches; i++)
                {
                    matches = keys[i] == keys[count - length + i];
                }

                if (matches)
                {
                    return length;
                }
            }

            return 0;
        }

        private void Advance()
        {
            matchedCount++;
            if (matchedCount == keys.Length)
            {
                ResetProgress();
                OnDetected(EventArgs.Empty);
            }
        }

        private void ResetProgress()
        {
            matchedCount = 0;
            waitingKeyUp = false;
        }
    }

    /// <summary>
    /// 続けて入力された英数字を文字列として受け取る項目です。
    /// </summary>
    public class TextInputHookItem : KeyboardHookItem
    {
        private TimeSpan maxInterval = TimeSpan.FromSeconds(3);
        private string text = string.Empty;
        private int lastTickCount;

        /// <summary>
        /// 入力された文字列を取得します（英字は大文字）。
        /// </summary>
        public virtual string Text
        {
            get { return text; }
        }

        /// <summary>
        /// 入力の間隔の上限を取得または設定します（既定は 3 秒、<see cref="TimeSpan.Zero"/> で無制限）。
        /// </summary>
        public virtual TimeSpan MaxInterval
        {
            get
            {
                return maxInterval;
            }

            set
            {
                if (value < TimeSpan.Zero)
                {
                    throw new ArgumentOutOfRangeException("value", value, "0 以上の時間を指定してください。");
                }

                maxInterval = value;
            }
        }

        /// <summary>
        /// キー入力を受け取り、文字列を更新します。
        /// </summary>
        /// <param name="e">キー入力の情報。</param>
        public override void ProcessKey(KeyboardHookEventArgs e)
        {
            ThrowIfNull(e, "e");
            if (!e.IsKeyDown)
            {
                return;
            }

            if (IsExpired(lastTickCount, e.TickCount, MaxInterval))
            {
                text = string.Empty;
            }

            lastTickCount = e.TickCount;
            if (IsClearKey(e.Key))
            {
                text = string.Empty;
            }
            else if (e.Key == Keys.Back)
            {
                text = text.Length > 0 ? text.Substring(0, text.Length - 1) : text;
            }
            else
            {
                text += GetKeyText(e.Key);
            }
        }

        /// <summary>
        /// 検出済みの状態と、入力された文字列を消します。
        /// </summary>
        public override void Reset()
        {
            base.Reset();
            text = string.Empty;
        }

        /// <summary>
        /// 入力された文字列を消すキー（Esc、Ctrl）かどうかを返します。
        /// </summary>
        /// <param name="key">キー。</param>
        /// <returns>文字列を消すキーの場合は true。</returns>
        protected virtual bool IsClearKey(Keys key)
        {
            return key == Keys.Escape || key == Keys.LControlKey || key == Keys.RControlKey || key == Keys.ControlKey;
        }

        /// <summary>
        /// キーに対応する文字列を返します。
        /// </summary>
        /// <param name="key">キー。</param>
        /// <returns>英数字の 1 文字。英数字のキーでない場合は空文字列。</returns>
        protected virtual string GetKeyText(Keys key)
        {
            if ((key >= Keys.A && key <= Keys.Z) || (key >= Keys.D0 && key <= Keys.D9))
            {
                // 英数字のキー コードは文字コードと同じ
                return ((char)key).ToString();
            }

            if (key >= Keys.NumPad0 && key <= Keys.NumPad9)
            {
                return ((char)('0' + (key - Keys.NumPad0))).ToString();
            }

            return string.Empty;
        }

        private static void ThrowIfNull(object value, string paramName)
        {
            if (value == null)
            {
                throw new ArgumentNullException(paramName);
            }
        }
    }
}
