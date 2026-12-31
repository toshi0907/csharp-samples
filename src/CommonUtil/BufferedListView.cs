// バージョン: 1.0.0（変更点は doc/src/BufferedListView/index.html の「更新履歴」を参照）

using System.ComponentModel;
using System.Windows.Forms;

namespace CommonUtil
{
    /// <summary>
    /// 項目の追加や更新のたびにちらつかないようにした <see cref="ListView"/> です。
    /// </summary>
    [DesignerCategory("Code")]
    public class BufferedListView : ListView
    {
        /// <summary>
        /// ダブル バッファリングを有効にした一覧を作成します。
        /// </summary>
        public BufferedListView()
        {
            // DoubleBuffered は virtual なのでコンストラクターから使わず、同じ設定を直接行う
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        }
    }
}
