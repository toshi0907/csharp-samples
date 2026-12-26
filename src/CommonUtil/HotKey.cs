// バージョン: 1.0.1（変更点は doc/src/HotKey/index.html の「更新履歴」を参照）

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace CommonUtil
{
    /// <summary>
    /// アプリケーションがアクティブでないときも含めて、登録したキーの組み合わせが押されたことを通知するグローバル ホットキーです。
    /// </summary>
    public class HotKey : IDisposable
    {
        private const int WM_HOTKEY = 0x0312;
        private const uint MOD_NOREPEAT = 0x4000;
        private const int ERROR_HOTKEY_ALREADY_REGISTERED = 1409;

        private readonly HashSet<int> registeredIds = new HashSet<int>();
        private MessageWindow window;
        private int ownerThreadId;
        private bool disposed;

        /// <summary>
        /// ホットキーの管理を開始します（ホットキーは登録しません）。
        /// </summary>
        public HotKey()
        {
        }

        /// <summary>
        /// 登録したホットキーが押されたときに発生します。
        /// </summary>
        public virtual event EventHandler<HotKeyEventArgs> Pressed;

        /// <summary>
        /// 破棄済みかどうかを返します。
        /// </summary>
        protected bool IsDisposed
        {
            get { return disposed; }
        }

        /// <summary>
        /// ホットキーを登録し、登録できない場合は例外を投げます。
        /// </summary>
        /// <param name="modifiers">一緒に押す修飾キー。</param>
        /// <param name="key">修飾キー以外のキー。</param>
        public virtual void Register(HotKeyModifiers modifiers, Keys key)
        {
            int error = RegisterCore(modifiers, key);
            if (error != 0)
            {
                throw new Win32Exception(error);
            }
        }

        /// <summary>
        /// ホットキーを登録し、登録できたかどうかを返します。
        /// </summary>
        /// <param name="modifiers">一緒に押す修飾キー。</param>
        /// <param name="key">修飾キー以外のキー。</param>
        /// <returns>登録できた場合は true、他のアプリが使用中などで登録できない場合は false。</returns>
        public virtual bool TryRegister(HotKeyModifiers modifiers, Keys key)
        {
            return RegisterCore(modifiers, key) == 0;
        }

        /// <summary>
        /// ホットキーの登録を解除します。
        /// </summary>
        /// <param name="modifiers">登録したときの修飾キー。</param>
        /// <param name="key">登録したときのキー。</param>
        /// <returns>解除した場合は true、登録されていなかった場合は false。</returns>
        public virtual bool Unregister(HotKeyModifiers modifiers, Keys key)
        {
            int id = GetId(modifiers, key);
            ThrowIfDisposed();
            ThrowIfOtherThread();
            if (!registeredIds.Remove(id))
            {
                return false;
            }

            UnregisterHotKey(window.Handle, id);
            return true;
        }

        /// <summary>
        /// すべてのホットキーの登録を解除します。
        /// </summary>
        public virtual void UnregisterAll()
        {
            ThrowIfDisposed();
            ThrowIfOtherThread();
            UnregisterAllIds();
        }

        /// <summary>
        /// すべてのホットキーの登録を解除して破棄します。
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// すべてのホットキーの登録を解除します。
        /// </summary>
        /// <param name="disposing"><see cref="Dispose()"/> から呼ばれた場合は true、ファイナライザーから呼ばれた場合は false。</param>
        protected virtual void Dispose(bool disposing)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            if (disposing && window != null)
            {
                if (Thread.CurrentThread.ManagedThreadId == ownerThreadId)
                {
                    UnregisterAllIds();
                }

                // 別のスレッドの場合は、登録したスレッドがメッセージを処理したときにウィンドウが破棄され、登録も解除される
                window.DestroyHandle();
            }
        }

        /// <summary>
        /// ホットキーを登録し、結果のエラー コードを返します。
        /// </summary>
        /// <param name="modifiers">一緒に押す修飾キー。</param>
        /// <param name="key">修飾キー以外のキー。</param>
        /// <returns>登録できた場合は 0、登録できない場合は Win32 のエラー コード。</returns>
        protected virtual int RegisterCore(HotKeyModifiers modifiers, Keys key)
        {
            int id = GetId(modifiers, key);
            ThrowIfDisposed();
            ThrowIfOtherThread();
            if (registeredIds.Contains(id))
            {
                return ERROR_HOTKEY_ALREADY_REGISTERED;
            }

            if (window == null)
            {
                window = new MessageWindow(this);
                ownerThreadId = Thread.CurrentThread.ManagedThreadId;
            }

            if (!RegisterHotKey(window.Handle, id, (uint)modifiers | MOD_NOREPEAT, (uint)key))
            {
                return Marshal.GetLastWin32Error();
            }

            registeredIds.Add(id);
            return 0;
        }

        /// <summary>
        /// <see cref="Pressed"/> イベントを発生させます。
        /// </summary>
        /// <param name="e">イベントデータ。</param>
        protected virtual void OnPressed(HotKeyEventArgs e)
        {
            EventHandler<HotKeyEventArgs> handler = Pressed;
            if (handler != null)
            {
                handler(this, e);
            }
        }

        /// <summary>
        /// 破棄済みの場合に <see cref="ObjectDisposedException"/> を投げます。
        /// </summary>
        protected void ThrowIfDisposed()
        {
            if (disposed)
            {
                throw new ObjectDisposedException(GetType().FullName);
            }
        }

        private static int GetId(HotKeyModifiers modifiers, Keys key)
        {
            const HotKeyModifiers All = HotKeyModifiers.Alt | HotKeyModifiers.Control | HotKeyModifiers.Shift | HotKeyModifiers.Win;
            ThrowIfOutOfRange((int)modifiers, 0, (int)All, "modifiers");
            ThrowIfOutOfRange((int)key, 1, 254, "key");

            // 組み合わせごとに決まる値にして、解除と登録を繰り返しても別の組み合わせと取り違えないようにする
            return ((int)modifiers << 8) | (int)key;
        }

        private void HandleHotKey(int id)
        {
            // 解除する前に送られたメッセージが、解除した後に届くことがある
            if (!disposed && registeredIds.Contains(id))
            {
                OnPressed(new HotKeyEventArgs((HotKeyModifiers)(id >> 8), (Keys)(id & 0xFF)));
            }
        }

        private void UnregisterAllIds()
        {
            foreach (int id in registeredIds)
            {
                UnregisterHotKey(window.Handle, id);
            }

            registeredIds.Clear();
        }

        private void ThrowIfOtherThread()
        {
            // ホットキーの登録と解除は、メッセージを受け取るウィンドウを作成したスレッドでしかできない
            if (window != null && Thread.CurrentThread.ManagedThreadId != ownerThreadId)
            {
                throw new InvalidOperationException("最初にホットキーを登録したスレッドで呼び出してください。");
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

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        /// <summary>
        /// ホットキーのメッセージを受け取る、画面に表示されないウィンドウです。
        /// </summary>
        private class MessageWindow : NativeWindow
        {
            private static readonly IntPtr HWND_MESSAGE = new IntPtr(-3);

            private readonly HotKey owner;

            public MessageWindow(HotKey owner)
            {
                this.owner = owner;
                CreateHandle(new CreateParams { Parent = HWND_MESSAGE });
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_HOTKEY)
                {
                    owner.HandleHotKey(m.WParam.ToInt32());
                    return;
                }

                base.WndProc(ref m);
            }

            protected override void OnThreadException(Exception e)
            {
                // 既定では例外が無視されるので、フォームのイベントと同じ扱いにする
                Application.OnThreadException(e);
            }
        }
    }

    /// <summary>
    /// ホットキーの修飾キーを表します。
    /// </summary>
    [Flags]
    public enum HotKeyModifiers
    {
        /// <summary>
        /// 修飾キーなしです。
        /// </summary>
        None = 0,

        /// <summary>
        /// Alt キーです。
        /// </summary>
        Alt = 1,

        /// <summary>
        /// Ctrl キーです。
        /// </summary>
        Control = 2,

        /// <summary>
        /// Shift キーです。
        /// </summary>
        Shift = 4,

        /// <summary>
        /// Windows キーです。
        /// </summary>
        Win = 8
    }

    /// <summary>
    /// 押されたホットキーの情報を表します。
    /// </summary>
    public class HotKeyEventArgs : EventArgs
    {
        private readonly HotKeyModifiers modifiers;
        private readonly Keys key;

        /// <summary>
        /// 押されたホットキーの情報を作成します。
        /// </summary>
        /// <param name="modifiers">登録したときの修飾キー。</param>
        /// <param name="key">登録したときのキー。</param>
        public HotKeyEventArgs(HotKeyModifiers modifiers, Keys key)
        {
            this.modifiers = modifiers;
            this.key = key;
        }

        /// <summary>
        /// 登録したときの修飾キーを取得します。
        /// </summary>
        public virtual HotKeyModifiers Modifiers
        {
            get { return modifiers; }
        }

        /// <summary>
        /// 登録したときのキーを取得します。
        /// </summary>
        public virtual Keys Key
        {
            get { return key; }
        }
    }
}
