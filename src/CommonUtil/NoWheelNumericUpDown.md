# NoWheelNumericUpDown

マウスホイールで値が変わらない `NumericUpDown`（Windows フォームのコントロール）です。

スクロールできるパネルやフォームの上に置いた `NumericUpDown` は、ホイールでスクロールしている途中にカーソルが重なると値が変わってしまいます。このコントロールはホイール操作を親コントロールに渡すため、値を変えずに親がスクロールします。

ソース: [NoWheelNumericUpDown.cs](NoWheelNumericUpDown.cs)

バージョン: 2.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## 動作

- ホイール操作では値が変わらず、`MouseWheel` イベントも発生しません。
- 上下ボタンとキーボード（上下キー、直接入力）による変更はこれまでどおり行えます。
- それ以外のプロパティ・イベントは `NumericUpDown` と同じです。

## メンバー

| メンバー | 説明 |
| --- | --- |
| `protected override void OnMouseWheel(MouseEventArgs e)` | 何もしません。基底クラスを呼ぶと値が増減して `Handled` が true になるため呼ばず、`Handled` を false のままにして Windows が親ウィンドウへメッセージを転送するようにします |

## 使用例

デザイナーのツールボックスから配置するか、コードで作成します。

```csharp
var quantity = new NoWheelNumericUpDown();
quantity.Minimum = 0;
quantity.Maximum = 100;
quantity.Location = new Point(12, 12);
panel1.Controls.Add(quantity); // panel1.AutoScroll = true でもスクロール中に値が変わらない
```

既存の `NumericUpDown` を置き換える場合は、フォームの `Designer.cs` で型名を `System.Windows.Forms.NumericUpDown` から `CommonUtil.NoWheelNumericUpDown` に変更します。

## 継承して使う

```csharp
public class MyNumericUpDown : NoWheelNumericUpDown
{
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        // Ctrl キーを押しているときだけホイールで値を変える
        if ((ModifierKeys & Keys.Control) == Keys.Control)
        {
            Value = Math.Max(Minimum, Math.Min(Maximum, Value + (e.Delta > 0 ? Increment : -Increment)));
            return;
        }

        base.OnMouseWheel(e);
    }
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 2.0.0 | 2026-12-18 | 仕様変更: 名前空間を `CSharpSamples` から `CommonUtil` に変更（型名・メンバーは変更なし）。`using CSharpSamples;` や `CSharpSamples.NoWheelNumericUpDown` のような完全修飾名で参照している箇所は、そのままではビルドエラーになるため `CommonUtil` に書き換える。 |
| 1.0.0 | 2026-12-17 | 更新履歴の記録を開始（この時点の内容を 1.0.0 とする）。 |
