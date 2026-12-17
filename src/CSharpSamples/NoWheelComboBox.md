# NoWheelComboBox

マウスホイールで選択項目が変わらない `ComboBox`（Windows フォームのコントロール）です。

スクロールできるパネルやフォームの上に置いた `ComboBox` は、ホイールでスクロールしている途中にカーソルが重なると選択項目が変わってしまいます。このコントロールはホイール操作を親コントロールに渡すため、選択を変えずに親がスクロールします。

ソース: [NoWheelComboBox.cs](NoWheelComboBox.cs)

バージョン: 1.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## 動作

- ホイール操作では選択項目（`SelectedIndex`・`Text`）が変わらず、`SelectedIndexChanged` イベントも `MouseWheel` イベントも発生しません。
- ホイールのメッセージ（`WM_MOUSEWHEEL`）は、そのまま親コントロールに送ります。親が `AutoScroll` のパネルなどであれば、親がスクロールします。
- 親コントロールが無い場合や、親のウィンドウ ハンドルがまだ作られていない場合は、何もしません（例外も発生しません）。
- ドロップダウン リストを開いているときも、ホイールでリストはスクロールせず、親に送ります。
- マウスのクリックとキーボード（上下キー、直接入力）による選択はこれまでどおり行えます。
- それ以外のプロパティ・イベントは `ComboBox` と同じです。

`ComboBox` はホイールを Windows の標準のコンボボックス（ネイティブのウィンドウ プロシージャ）で処理して選択項目を変えるため、`OnMouseWheel` を差し替えるだけでは止められません。そのため `WndProc` で `WM_MOUSEWHEEL` を受け取った時点で基底クラスに渡さず、親に転送します。

## メンバー

| メンバー | 説明 |
| --- | --- |
| `protected override void OnMouseWheel(MouseEventArgs e)` | 何もしません（`MouseWheel` イベントを発生させません） |
| `protected override void WndProc(ref Message m)` | `WM_MOUSEWHEEL` を受け取ったら `ForwardMouseWheel` を呼び、基底クラスには渡しません。それ以外のメッセージは基底クラスで処理します |
| `protected virtual void ForwardMouseWheel(ref Message m)` | ホイールのメッセージを `SendMessage` で親コントロールのウィンドウに送り、その戻り値を `m.Result` に設定します。親が無い、または親のハンドルが作られていない場合は何もしません。転送先や条件を変えたい場合は派生クラスで差し替えます |

## 使用例

デザイナーのツールボックスから配置するか、コードで作成します。

```csharp
var category = new NoWheelComboBox();
category.DropDownStyle = ComboBoxStyle.DropDownList;
category.Items.AddRange(new object[] { "食品", "日用品", "家電" });
category.SelectedIndex = 0;
category.Location = new Point(12, 12);
panel1.Controls.Add(category); // panel1.AutoScroll = true でもスクロール中に選択が変わらない
```

既存の `ComboBox` を置き換える場合は、フォームの `Designer.cs` で型名を `System.Windows.Forms.ComboBox` から `CSharpSamples.NoWheelComboBox` に変更します。

## 継承して使う

ドロップダウン リストを開いているときだけ、ホイールでリストをスクロールできるようにする例です。

```csharp
public class MyComboBox : NoWheelComboBox
{
    private const int WM_MOUSEWHEEL = 0x020A;

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_MOUSEWHEEL && DroppedDown)
        {
            // NoWheelComboBox の処理を飛ばし、ComboBox 本来のホイールの処理（ネイティブのコンボボックスの処理）を行う
            DefWndProc(ref m);
            return;
        }

        base.WndProc(ref m);
    }
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 1.0.0 | 2026-12-18 | 新規作成。 |
