# HotKey

アプリケーションがアクティブでないときも含めて、登録したキーの組み合わせ（Ctrl+Alt+V など）が押されたことを通知するグローバル ホットキー（`RegisterHotKey`）です。同じファイルに次の型があります。

| 型 | 内容 |
| --- | --- |
| `HotKey` | ホットキーの登録・解除、イベントでの通知 |
| [`HotKeyModifiers`](#hotkeymodifiers) | 修飾キー（Ctrl・Alt・Shift・Win）を表す列挙型 |
| [`HotKeyEventArgs`](#hotkeyeventargs) | 押されたホットキーの情報 |

すべてのキー入力を監視する [`KeyboardHook`](KeyboardHook.md) と違い、登録した組み合わせだけが通知されます。同じキーの複数回押し、キーの順次押し、修飾キーだけの検出には `KeyboardHook` を使ってください。

ソース: [HotKey.cs](HotKey.cs)

バージョン: 1.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## 使用例

```csharp
public partial class MainForm : Form
{
    private readonly HotKey hotKey = new HotKey();

    public MainForm()
    {
        InitializeComponent();
        hotKey.Pressed += hotKey_Pressed;

        // 登録できない場合は false が返る
        if (!hotKey.TryRegister(HotKeyModifiers.Control | HotKeyModifiers.Alt, Keys.V))
        {
            MessageBox.Show("Ctrl+Alt+V は他のアプリが使用しています。");
        }

        hotKey.TryRegister(HotKeyModifiers.Control | HotKeyModifiers.Shift, Keys.F9);
    }

    private void hotKey_Pressed(object sender, HotKeyEventArgs e)
    {
        // 複数登録した場合は、Key と Modifiers で区別する
        if (e.Key == Keys.V)
        {
            Activate();
        }
        else
        {
            statusLabel.Text = e.Modifiers + "+" + e.Key;
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        hotKey.Dispose();
        base.OnFormClosed(e);
    }
}
```

登録できない理由が必要な場合は、例外を投げる `Register` を使います。

```csharp
try
{
    hotKey.Register(HotKeyModifiers.Control | HotKeyModifiers.Alt, Keys.V);
}
catch (Win32Exception ex)
{
    // 他のアプリが使用中の場合、NativeErrorCode は 1409
    MessageBox.Show(ex.Message);
}
```

## 動作

- 登録した組み合わせが押されると `Pressed` が 1 回発生します。キーを押し続けている間の連続通知（リピート）はありません。離して押し直すと、また発生します。
- 修飾キーは完全に一致する必要があります。Ctrl+V を登録しても、Ctrl+Shift+V では発生しません。左右の修飾キーは区別しません。
- 解除・破棄した後は、解除する前に押されて通知を待っていた分も含めて発生しません。
- `Pressed` の処理で発生した例外は、フォームのイベントと同じ扱い（`Application.ThreadException`、無ければ Windows フォームの例外ダイアログ）になります。

## 注意点

- **メッセージ ループが必要です**。通知は最初に登録したスレッドで行われるため、Windows フォームの UI スレッドなど、メッセージを処理しているスレッドで登録してください（コンソール アプリでは `Application.Run()` などが必要）。
- 登録と解除は、最初に登録したスレッドで呼んでください。別のスレッドから呼ぶと `InvalidOperationException` になります。
- 使っている間はフィールドなどに保持してください。どこからも参照されなくなると、ガベージ コレクションで登録が解除されることがあります。
- 登録した組み合わせは、ほかのアプリケーション（自分のアプリケーションも含む）には渡りません。`HotKeyModifiers.None` で通常のキーを登録すると、そのキーを入力できなくなります。
- Windows が使う組み合わせ（Win+L など）は登録できないことがあります。F12 はデバッガー用に予約されているため、使わないでください。
- リピートの抑止には Windows 7 以降が必要です。

## メソッド・イベント

| メンバー | 説明 |
| --- | --- |
| `HotKey()` | 作成します。ホットキーは登録しません |
| `event EventHandler<HotKeyEventArgs> Pressed` | 登録したホットキーが押されたときに発生します |
| `void Register(HotKeyModifiers modifiers, Keys key)` | 登録します。登録できない場合は `Win32Exception`（`NativeErrorCode` にエラー コード） |
| `bool TryRegister(HotKeyModifiers modifiers, Keys key)` | 登録します。登録できた場合は true、登録できない場合は false |
| `bool Unregister(HotKeyModifiers modifiers, Keys key)` | 登録を解除します。解除した場合は true、このインスタンスで登録していない場合は false |
| `void UnregisterAll()` | このインスタンスで登録したものをすべて解除します。解除した後に、また登録できます |
| `void Dispose()` | すべて解除して破棄します。2 回以上呼んでもかまいません。別のスレッドから呼んだ場合、イベントはすぐに発生しなくなりますが、登録の解除は最初に登録したスレッドがメッセージを処理したときになります |

「登録できない場合」は、他のアプリや別の `HotKey` が使用中の場合と、同じインスタンスで登録済みの場合（元の登録はそのまま残ります）です。どちらもエラー コードは 1409 です。

次の場合は、`TryRegister` でも例外を投げます。

| 例外 | 条件 |
| --- | --- |
| `ArgumentOutOfRangeException` | `modifiers` が定義されていない値を含む、`key` が 1～254 の範囲外（`Keys.None`、`Keys.Control \| Keys.V` のように修飾キーを含めた値など） |
| `ObjectDisposedException` | 破棄済み（`Register`・`TryRegister`・`Unregister`・`UnregisterAll`） |
| `InvalidOperationException` | 最初に登録したスレッドと別のスレッドから呼んだ（`Register`・`TryRegister`・`Unregister`・`UnregisterAll`） |

## HotKeyModifiers

組み合わせて指定できます（例: `HotKeyModifiers.Control | HotKeyModifiers.Alt`）。

| 値 | 説明 |
| --- | --- |
| `None` | 修飾キーなし |
| `Alt` | Alt キー |
| `Control` | Ctrl キー |
| `Shift` | Shift キー |
| `Win` | Windows キー |

## HotKeyEventArgs

| メンバー | 説明 |
| --- | --- |
| `HotKeyEventArgs(HotKeyModifiers modifiers, Keys key)` | 作成します |
| `HotKeyModifiers Modifiers` | 登録したときの修飾キー |
| `Keys Key` | 登録したときのキー（修飾キーは含みません） |

## 派生クラス向けのメンバー

| メンバー | 説明 |
| --- | --- |
| `protected virtual int RegisterCore(HotKeyModifiers modifiers, Keys key)` | 登録します。`Register` と `TryRegister` から呼ばれ、登録できた場合は 0、登録できない場合は Win32 のエラー コードを返します |
| `protected virtual void OnPressed(HotKeyEventArgs e)` | `Pressed` を発生させます |
| `protected virtual void Dispose(bool disposing)` | すべて解除します。override した場合は最後に `base.Dispose(disposing)` を呼びます |
| `protected bool IsDisposed` | 破棄済みかどうか |
| `protected void ThrowIfDisposed()` | 破棄済みの場合に `ObjectDisposedException` を投げます |

## 継承して使う

```csharp
// 一時的に通知を止められるようにする
public class PausableHotKey : HotKey
{
    public bool IsPaused { get; set; }

    protected override void OnPressed(HotKeyEventArgs e)
    {
        if (!IsPaused)
        {
            base.OnPressed(e);
        }
    }
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 1.0.0 | 2026-12-25 | 新規作成。 |
