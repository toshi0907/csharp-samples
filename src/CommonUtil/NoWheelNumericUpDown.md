# NoWheelNumericUpDown

マウスホイールで値が変わらない `NumericUpDown`（Windows フォームのコントロール）です。

スクロールできるパネルやフォームの上に置いた `NumericUpDown` は、ホイールでスクロールしている途中にカーソルが重なると値が変わってしまいます。このコントロールはホイールのウィンドウ メッセージ（`WM_MOUSEWHEEL`）を `WndProc` で受け取った時点で親コントロールへ転送するため、値を変えずに親がスクロールします。

ソース: [NoWheelNumericUpDown.cs](NoWheelNumericUpDown.cs)

バージョン: 3.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## 動作

- ホイール操作では値が変わらず、`MouseWheel` イベントも発生しません。
- ホイールのメッセージは、受け取った時点で `SendMessage` により親コントロール（`Parent`）へそのまま送ります（入力欄にフォーカスがある場合も同じです）。親が無い場合や、親のウィンドウ ハンドルがまだ作られていない場合は何もしません。
- 上下ボタンとキーボード（上下キー、直接入力）による変更はこれまでどおり行えます。
- それ以外のプロパティ・イベントは `NumericUpDown` と同じです。

## メンバー

| メンバー | 説明 |
| --- | --- |
| `protected const int WM_MOUSEWHEEL` | マウスホイールのウィンドウ メッセージ（`0x020A`） |
| `protected override void WndProc(ref Message m)` | `WM_MOUSEWHEEL` を受け取ったら基底クラスに渡さず `ForwardMouseWheel` を呼びます。それ以外のメッセージは基底クラスで処理します |
| `protected virtual void ForwardMouseWheel(ref Message m)` | ホイールのメッセージを親コントロールへ送り、戻り値を `m.Result` に設定します。`Parent` が null の場合や、親のハンドルがまだ作られていない（`IsHandleCreated` が false の）場合は何もしません。派生クラスで転送先や動作を変えられます |
| `protected override void OnMouseWheel(MouseEventArgs e)` | 何もしません（値を変えず、`Handled` も false のまま）。ホイールのメッセージは `WndProc` で転送するため、通常は呼ばれません |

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

ホイール操作の扱いを変える場合は `ForwardMouseWheel` を `override` します（`OnMouseWheel` はホイール操作では呼ばれません）。

```csharp
public class MyNumericUpDown : NoWheelNumericUpDown
{
    protected override void ForwardMouseWheel(ref Message m)
    {
        // Ctrl キーを押しているときだけホイールで値を変える
        if ((ModifierKeys & Keys.Control) == Keys.Control)
        {
            // wParam の上位ワードがホイールの回転量
            int delta = (short)(((long)m.WParam >> 16) & 0xFFFF);
            Value = Math.Max(Minimum, Math.Min(Maximum, Value + (delta > 0 ? Increment : -Increment)));
            return;
        }

        base.ForwardMouseWheel(ref m);
    }
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 3.0.0 | 2026-12-18 | 仕様変更: ホイール操作を `WndProc` で受け取り、`SendMessage` で親コントロールへ転送する実装に変更。`protected const int WM_MOUSEWHEEL`、`protected override void WndProc(ref Message m)`、`protected virtual void ForwardMouseWheel(ref Message m)` を追加。変更前は `WM_MOUSEWHEEL` が基底クラスに渡って `OnMouseWheel` が呼ばれ、`Handled` が false のままなので Windows が親ウィンドウへ転送していた。変更後は `WndProc` で基底クラスに渡さずに転送するため、ホイール操作では `OnMouseWheel` が呼ばれない（`OnMouseWheel` を `override` してホイール操作を変えていた派生クラスは、`ForwardMouseWheel` の `override` に移す必要がある）。`OnMouseWheel` を直接呼んだときの動作（値を変えない）は変わらない。名前を変えずに動作が変わる（ビルドエラーにならない）ため注意。 |
| 2.0.0 | 2026-12-18 | 仕様変更: 名前空間を `CSharpSamples` から `CommonUtil` に変更（型名・メンバーは変更なし）。`using CSharpSamples;` や `CSharpSamples.NoWheelNumericUpDown` のような完全修飾名で参照している箇所は、そのままではビルドエラーになるため `CommonUtil` に書き換える。 |
| 1.0.0 | 2026-12-17 | 更新履歴の記録を開始（この時点の内容を 1.0.0 とする）。 |
