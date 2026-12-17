# SingleSelectCheckBoxGroup

登録した複数の `CheckBox`（Windows フォーム）のうち、1 つだけをチェックできるようにするクラスです。ラジオボタンのように使えますが、設定によってはチェックを外して「どれも選ばない」状態にもできます。

いずれかのチェックボックスがチェックされると、ほかにチェックされているチェックボックスのチェックを外します。チェックされているものを外して 1 つもチェックされない状態にできるかどうかは `AllowNone` で切り替えます。

ソース: [SingleSelectCheckBoxGroup.cs](SingleSelectCheckBoxGroup.cs)

バージョン: 2.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## 動作

- 登録したチェックボックスの `CheckedChanged` イベントを購読して制御します。ユーザーの操作でもコードからの `Checked` の変更でも同じように動作します。
- チェックボックスがチェックされると、同じグループのほかのチェックボックスのチェックを外します。
- `AllowNone` が false の場合、チェックを外して 1 つもチェックされない状態になると、外したチェックを元に戻します（そのチェックボックスの `CheckedChanged` は、外れたときと戻ったときの 2 回発生します）。
- `AllowNone` が false でも、登録した時点で 1 つもチェックされていない状態は許容します（自動ではチェックしません）。最初に選択させたい場合は `CheckedCheckBox` で設定します。
- チェックされている状態は `CheckBox.Checked` で判定します。`ThreeState` のチェックボックスの `Indeterminate`（中間状態）もチェックされているものとして扱います。
- グループはチェックボックスを破棄しません。フォームより先にグループを使い終える場合は `Dispose`（または `Clear`）で登録を解除してください。

## コンストラクター

| コンストラクター | 説明 |
| --- | --- |
| `SingleSelectCheckBoxGroup()` | 1 つもチェックされない状態を許容する（`AllowNone` が true の）グループを作成します |
| `SingleSelectCheckBoxGroup(bool allowNone)` | `AllowNone` を指定してグループを作成します |

## プロパティ

| プロパティ | 説明 |
| --- | --- |
| `bool AllowNone` | チェックを外して 1 つもチェックされない状態を許容するかどうか。変更しても、その時点のチェック状態は変わりません |
| `IList<CheckBox> CheckBoxes` | 登録されているチェックボックス（登録順、読み取り専用） |
| `CheckBox CheckedCheckBox` | チェックされているチェックボックス。無い場合は null。設定すると、そのチェックボックスだけをチェックします。null を設定するとすべてのチェックを外します（`AllowNone` が false でも外します）。登録されていないチェックボックスを設定すると `ArgumentException` |

## メソッド

| メソッド | 説明 |
| --- | --- |
| `void Add(CheckBox checkBox)` | チェックボックスを登録します。null の場合は `ArgumentNullException`、登録済みの場合は `ArgumentException`。チェックされたチェックボックスを登録すると、ほかのチェックを外します（後から登録したものを優先） |
| `void AddRange(params CheckBox[] checkBoxes)` | 複数のチェックボックスを順に `Add` します。配列が null の場合は `ArgumentNullException` |
| `bool Remove(CheckBox checkBox)` | 登録を解除します。解除した場合は true、登録されていない（null を含む）場合は false。チェック状態は変えません |
| `void Clear()` | すべての登録を解除します。チェック状態は変えません |
| `bool Contains(CheckBox checkBox)` | 登録されているかどうかを返します。null の場合は false |
| `void Dispose()` | すべての登録を解除します。破棄後に `Dispose`・`AllowNone` 以外のメンバーを使うと `ObjectDisposedException` |

## イベント

| イベント | 説明 |
| --- | --- |
| `CheckedChanged` | チェックされているチェックボックス（`CheckedCheckBox`）が変わったときに発生します。チェックの切り替え中には発生せず、切り替えが終わってから 1 回だけ発生します。`AllowNone` が false で外したチェックが戻された場合のように、結果が変わらないときは発生しません |

## 派生クラスで使えるメンバー

| メンバー | 説明 |
| --- | --- |
| `protected virtual void OnCheckBoxCheckedChanged(CheckBox checkBox)` | 登録したチェックボックスの `CheckedChanged` で呼ばれ、ほかのチェックを外す・外したチェックを戻す処理を行います。グループ自身がチェックを変更している最中（`IsUpdating` が true）は何もしません |
| `protected virtual void SetCheckedCheckBox(CheckBox checkBox)` | 指定したチェックボックスだけをチェックします（null ならすべて外す）。`CheckedCheckBox` の設定で使います |
| `protected virtual void UncheckOthers(CheckBox checkBox)` | 指定したもの以外のチェックを外します |
| `protected virtual CheckBox FindCheckedCheckBox()` | 登録順で最初にチェックされているチェックボックスを返します（無い場合は null） |
| `protected virtual void OnCheckedChanged(EventArgs e)` | `CheckedChanged` イベントを発生させます |
| `protected virtual void Dispose(bool disposing)` | 登録を解除します。override する場合は最後に `base.Dispose(disposing)` を呼びます |
| `protected List<CheckBox> Items` | 登録されているチェックボックスの一覧（内部のリスト）。追加・削除は `Add`・`Remove` で行ってください |
| `protected bool IsUpdating` | グループがチェック状態を変更している最中かどうか |
| `protected bool IsDisposed` / `protected void ThrowIfDisposed()` | 破棄済みかどうかの確認 |

## 使用例

```csharp
public partial class MainForm : Form
{
    private readonly SingleSelectCheckBoxGroup sizeGroup = new SingleSelectCheckBoxGroup(false);

    public MainForm()
    {
        InitializeComponent();

        sizeGroup.AddRange(smallCheckBox, mediumCheckBox, largeCheckBox);
        sizeGroup.CheckedCheckBox = mediumCheckBox; // 最初の選択
        sizeGroup.CheckedChanged += (sender, e) =>
        {
            statusLabel.Text = sizeGroup.CheckedCheckBox.Text + " を選択しました";
        };
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        sizeGroup.Dispose();
        base.OnFormClosed(e);
    }
}
```

どれも選ばない状態を許容する場合は `new SingleSelectCheckBoxGroup()`（または `AllowNone = true`）にします。このとき `CheckedCheckBox` は null になることがあります。

## 継承して使う

```csharp
public class HighlightCheckBoxGroup : SingleSelectCheckBoxGroup
{
    public HighlightCheckBoxGroup()
        : base(false)
    {
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        // チェックされているチェックボックスの文字色を変える
        foreach (CheckBox item in Items)
        {
            item.ForeColor = item.Checked ? Color.Blue : SystemColors.ControlText;
        }

        base.OnCheckedChanged(e);
    }
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 2.0.0 | 2026-12-18 | 仕様変更: 名前空間を `CSharpSamples` から `CommonUtil` に変更（型名・メンバーは変更なし）。`using CSharpSamples;` や `CSharpSamples.SingleSelectCheckBoxGroup` のような完全修飾名で参照している箇所は、そのままではビルドエラーになるため `CommonUtil` に書き換える。 |
| 1.0.0 | 2026-12-17 | 更新履歴の記録を開始（この時点の内容を 1.0.0 とする）。 |
