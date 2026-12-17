// バージョン: 1.0.0（変更点は NoWheelNumericUpDown.md の「更新履歴」を参照）

using System.ComponentModel;
using System.Windows.Forms;

namespace CSharpSamples
{
    /// <summary>
    /// マウスホイールで値が変わらない <see cref="NumericUpDown"/> です。
    /// </summary>
    [DesignerCategory("Code")]
    public class NoWheelNumericUpDown : NumericUpDown
    {
        /// <summary>
        /// マウスホイールの操作を処理します。
        /// </summary>
        /// <param name="e">イベントデータ。</param>
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            // 基底クラス（UpDownBase）を呼ぶと値が増減し Handled が true になるため呼ばない。
            // Handled が false のままだと、Control が WM_MOUSEWHEEL を DefWndProc に回し、
            // Windows がメッセージを親ウィンドウへ転送する。
        }
    }
}
