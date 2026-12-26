// バージョン: 1.0.1（変更点は doc/src/NoWheelComboBox/index.html の「更新履歴」を参照）

using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CommonUtil
{
    /// <summary>
    /// マウスホイールで選択項目が変わらず、ホイール操作を親コントロールに渡す <see cref="ComboBox"/> です。
    /// </summary>
    [DesignerCategory("Code")]
    public class NoWheelComboBox : ComboBox
    {
        private const int WM_MOUSEWHEEL = 0x020A;

        /// <summary>
        /// マウスホイールの操作を処理します。
        /// </summary>
        /// <param name="e">イベントデータ。</param>
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            // 何もしない（MouseWheel イベントも発生させない）。
        }

        /// <summary>
        /// ウィンドウ メッセージを処理します。
        /// </summary>
        /// <param name="m">処理するメッセージ。</param>
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_MOUSEWHEEL)
            {
                // ComboBox はホイールをネイティブのウィンドウ プロシージャで処理して選択項目を変えるため、
                // 基底クラスに渡さずに親へ転送する。
                ForwardMouseWheel(ref m);
                return;
            }

            base.WndProc(ref m);
        }

        /// <summary>
        /// ホイールのメッセージを親コントロールに送ります。
        /// </summary>
        /// <param name="m">ホイールのメッセージ。</param>
        protected virtual void ForwardMouseWheel(ref Message m)
        {
            Control parent = Parent;
            if (parent == null || !parent.IsHandleCreated)
            {
                return;
            }

            m.Result = SendMessage(parent.Handle, m.Msg, m.WParam, m.LParam);
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    }
}
