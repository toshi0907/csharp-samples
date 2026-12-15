# SingleCheckGroup

登録した複数の `CheckBox` のうち、チェックできるものを 1 つだけにするクラスです（Windows フォーム）。

ソース: [SingleCheckGroup.cs](SingleCheckGroup.cs)

## 動作

- いずれかにチェックを付けると、他の登録済みのチェックボックスのチェックを外します。クリックでもコードから `Checked` を変えた場合でも同じです。
- `AllowNone` が true（既定）の場合は、チェックを外して 1 つもチェックされていない状態にできます。
- `AllowNone` が false の場合は、唯一のチェックを外そうとすると、すぐにチェックを付け直します。このとき、そのチェックボックスの `CheckedChanged` イベントは、外れたときと戻ったときの 2 回発生します。
- `AllowNone` が false でも、登録や `AllowNone` の変更のときに自動でチェックを付けることはありません。最初から 1 つ選んでおく場合は、`Checked` を true にしてください。
- 登録した時点ですでに別のチェックがある場合は、追加する側のチェックを外します（先に登録したものを優先します）。
- 登録を解除してもチェックの状態は変わりません。
- `ThreeState` が true のチェックボックスでは、不確定（`Indeterminate`）もチェックされている状態として扱います。
- `Add` より前に `CheckedChanged` に登録したイベント ハンドラーは、他のチェックが外れる前に呼ばれます。

## メンバー

| メンバー | 説明 |
| --- | --- |
| `SingleCheckGroup()` | `AllowNone` が true のグループを作成します |
| `SingleCheckGroup(bool allowNone)` | `AllowNone` を指定してグループを作成します |
| `bool AllowNone` | 1 つもチェックされていない状態を許可するかどうか |
| `ReadOnlyCollection<CheckBox> CheckBoxes` | 登録されているチェックボックス（登録順のコピー） |
| `CheckBox CheckedCheckBox` | チェックされているチェックボックス。無い場合は null |
| `void Add(CheckBox checkBox)` | 登録します。null は `ArgumentNullException`、登録済みは `ArgumentException` |
| `void AddRange(params CheckBox[] items)` | 順に登録します。null は `ArgumentNullException`。途中で例外になった場合、それより前のものは登録されたままです |
| `bool Remove(CheckBox checkBox)` | 登録を解除します。登録されていない場合（null を含む）は false |
| `void Clear()` | すべての登録を解除します |
| `protected virtual void OnCheckBoxCheckedChanged(CheckBox checkBox)` | チェックが変わったときに呼ばれ、他のチェックを外す、または付け直す処理を行います |

## 使用例

```csharp
// 1 つは必ずチェックされた状態にする
var group = new SingleCheckGroup(false);
group.AddRange(checkBoxSmall, checkBoxMedium, checkBoxLarge);
checkBoxMedium.Checked = true;

CheckBox selected = group.CheckedCheckBox; // checkBoxMedium
```

## 継承して使う

```csharp
public class NotifyingCheckGroup : SingleCheckGroup
{
    public event EventHandler SelectionChanged;

    protected override void OnCheckBoxCheckedChanged(CheckBox checkBox)
    {
        base.OnCheckBoxCheckedChanged(checkBox);

        // AllowNone が false で付け直した場合など、複数回呼ばれることがあります
        if (SelectionChanged != null)
        {
            SelectionChanged(this, EventArgs.Empty);
        }
    }
}
```
