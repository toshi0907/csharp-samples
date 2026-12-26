// バージョン: 3.0.1（変更点は doc/src/NoWheelNumericUpDown/index.html の「更新履歴」を参照）

using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CommonUtil
{
    /// <summary>
    /// マウスホイールで値が変わらず、ホイール操作を親コントロールへ転送する <see cref="NumericUpDown"/> です。
    /// </summary>
    [DesignerCategory("Code")]
    public class NoWheelNumericUpDown : NumericUpDown
    {
        /// <summary>
        /// マウスホイールのウィンドウ メッセージです。
        /// </summary>
        protected const int WM_MOUSEWHEEL = 0x020A;

        /// <summary>
        /// ウィンドウ メッセージを処理し、マウスホイールのメッセージを親コントロールへ転送します。
        /// </summary>
        /// <param name="m">処理するウィンドウ メッセージ。</param>
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_MOUSEWHEEL)
            {
                // 基底クラスに渡すと値が増減するため、自分では処理せずに転送する
                ForwardMouseWheel(ref m);
                return;
            }

            base.WndProc(ref m);
        }

        /// <summary>
        /// マウスホイールのメッセージを親コントロールへ送ります。
        /// </summary>
        /// <param name="m">マウスホイールのウィンドウ メッセージ。</param>
        protected virtual void ForwardMouseWheel(ref Message m)
        {
            Control parent = Parent;
            if (parent == null || !parent.IsHandleCreated)
            {
                // 親のハンドルをここで作らないよう、ハンドルがまだ無い場合は転送しない
                return;
            }

            m.Result = SendMessage(parent.Handle, m.Msg, m.WParam, m.LParam);
        }

        /// <summary>
        /// マウスホイールの操作を処理します（値は変えません）。
        /// </summary>
        /// <param name="e">イベントデータ。</param>
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            // WndProc で転送するため通常は呼ばれない。直接呼ばれても値を変えないよう、基底クラスは呼ばない
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    }
}
