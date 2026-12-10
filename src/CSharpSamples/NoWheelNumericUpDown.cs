using System.ComponentModel;
using System.Windows.Forms;

namespace CSharpSamples
{
    /// <summary>
    /// マウスホイールで値が変わらない <see cref="NumericUpDown"/> です。
    /// ホイール操作は親コントロールに渡すため、スクロールできるパネルやフォームの上に置いた場合は、
    /// スクロール中に誤って値を変えることなく親がスクロールします。
    /// </summary>
    /// <remarks>
    /// ホイール操作では <see cref="Control.MouseWheel"/> イベントも発生しません。
    /// 上下ボタンとキーボード（上下キー、直接入力）による変更はこれまでどおり行えます。
    /// </remarks>
    [DesignerCategory("Code")]
    public class NoWheelNumericUpDown : NumericUpDown
    {
        /// <summary>
        /// マウスホイールの操作を処理します。値は変更せず、
        /// <see cref="HandledMouseEventArgs.Handled"/> を false のままにして親コントロールに処理を任せます。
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
