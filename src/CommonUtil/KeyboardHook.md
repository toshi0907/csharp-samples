# KeyboardHook

アプリケーションがアクティブでないときも含めて、キーの押下・離上を検出するグローバル キーボード フック（`WH_KEYBOARD_LL`）です。同じファイルに次の型があります。

| 型 | 内容 |
| --- | --- |
| `KeyboardHook` | フックの開始・終了、イベントでの通知、検出条件の登録、キー入力を捨てる設定 |
| [`KeyboardHookEventArgs`](#keyboardhookeventargs) | 押された・離されたキーの情報 |
| [`KeyboardHookItem`](#keyboardhookitem) | 検出条件の基底クラス（抽象クラス） |
| [`KeyboardHookSequence`](#keyboardhooksequence) | **汎用の検出条件**。「同じキーの N 回押し」「Ctrl → Shift のような順次押し」「Esc の単押し」を、クラスを作らずに設定だけで検出する |
| [`KeyboardHookTextInput`](#keyboardhooktextinput) | 押された英字・数字キーを文字列としてためる |

ソース: [KeyboardHook.cs](KeyboardHook.cs)

バージョン: 1.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## 使用例

```csharp
public partial class MainForm : Form
{
    private readonly KeyboardHook hook = new KeyboardHook();

    public MainForm()
    {
        InitializeComponent();

        // Ctrl を 3 回押す（左右どちらでもよい）
        var ctrlTriple = new KeyboardHookSequence(Keys.ControlKey, 3);
        ctrlTriple.Detected += (sender, e) => Activate();
        hook.AddItem(ctrlTriple);

        // 左 Ctrl → 左 Shift の順に押す
        var ctrlShift = new KeyboardHookSequence(Keys.LControlKey, Keys.LShiftKey);
        ctrlShift.Detected += (sender, e) => statusLabel.Text = "Ctrl → Shift";
        hook.AddItem(ctrlShift);

        // Pause を 5 回押す（操作の間隔は 0.5 秒以内）
        var pause = new KeyboardHookSequence(Keys.Pause, 5, 500);
        pause.Detected += (sender, e) => Close();
        hook.AddItem(pause);

        hook.Start();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        hook.Dispose();
        base.OnFormClosed(e);
    }
}
```

イベントを使わず、タイマーなどから定期的に確認することもできます。

```csharp
private readonly KeyboardHookSequence escape = new KeyboardHookSequence(Keys.Escape) { DetectsOnKeyDown = true };

private void timer_Tick(object sender, EventArgs e)
{
    if (escape.TakeDetected())
    {
        CancelWork();
    }
}
```

## 注意点

- **メッセージ ループが必要です**。通知は `Start` を呼んだスレッドで行われるため、Windows フォームの UI スレッドなど、メッセージを処理しているスレッドで `Start` を呼んでください（コンソール アプリでは `Application.Run()` などが必要）。`Stop`・`Dispose` も同じスレッドで呼んでください。
- **イベントの処理は短くしてください**。処理が終わるまでほかのアプリケーションへのキー入力も止まります。時間がかかると、Windows がフックを無視したり解除したりします（解除されたことは `IsRunning` では分かりません）。時間のかかる処理は `BeginInvoke` などで後から実行してください。
- 管理者権限で動いているアプリケーションがアクティブな間は、通常の権限のアプリケーションにはキーが通知されません。ロック画面などの間も通知されません。
- 押したキーは `RecentInput` と `KeyboardHookTextInput.Text` に**パスワードなども含めて**残ります（メモリ上だけで、ファイルなどには保存しません）。内容の扱いに注意し、不要になったら `ClearRecentInput`・`Reset` で消去してください。
- 修飾キーは `Keys.LControlKey`・`Keys.RShiftKey` のように左右を区別した値で通知されます。

## プロパティ

| プロパティ | 説明 |
| --- | --- |
| `bool IsRunning` | フックを開始しているかどうか |
| `bool IsInputDisabled` | true にすると、すべてのキーの押下を捨てて、ほかのアプリケーション（自分のアプリケーションも含む）に渡しません。検出とイベントの通知は続きます。離上は捨てません（押されたままの状態が残るのを防ぐため）。既定値は false |
| `bool IsDebugMode` | true にすると、押されたキーを `番号 : 名前` の形でコンソールに出力します。既定値は false |
| `string RecentInput` | 直近に押されたキーの名前をつなげた文字列。最大 50 文字で、古いものから消えます |
| `IList<KeyboardHookItem> Items` | 登録されている検出条件（登録順、読み取り専用。取得した時点の内容） |

## メソッド

| メソッド | 説明 |
| --- | --- |
| `void Start()` | フックを開始します。開始済みの場合は何もしません。開始できない場合は `Win32Exception`、破棄済みの場合は `ObjectDisposedException` |
| `void Stop()` | フックを終了します。開始していない場合は何もしません。`Start` で再開できます |
| `void AddItem(KeyboardHookItem item)` | 検出条件を登録します。null の場合は `ArgumentNullException`、登録済みの場合は `ArgumentException` |
| `bool RemoveItem(KeyboardHookItem item)` | 登録を解除します。解除した場合は true、登録されていない（null を含む）場合は false |
| `void ClearItems()` | すべての登録を解除します |
| `void ClearRecentInput()` | `RecentInput` を空にします |
| `void Dispose()` | フックを終了します |

## イベント

| イベント | 説明 |
| --- | --- |
| `KeyDown` | キーが押されたとき（押し続けたときの繰り返しも含む）に発生します |
| `KeyUp` | キーが離されたときに発生します |
| `ErrorOccurred` | 検出条件やイベントの処理で例外が発生したときに発生します。例外は `e.Exception` で取得できます。例外が発生しても、ほかの検出条件とイベントの処理は続けます。イベントを登録していない場合は `Trace` に出力します |

1 回のキー入力につき、検出条件（登録順）、`KeyDown`・`KeyUp` の順に通知します。

## 派生クラスで使えるメンバー

| メンバー | 説明 |
| --- | --- |
| `protected virtual bool ProcessKeyEvent(Keys keyCode, int scanCode, bool isKeyDown, bool isInjected)` | キーの押下・離上ごとに呼ばれ、検出条件とイベントに通知します。true を返すとキー入力を捨てます。テストなどで実際のキー入力の代わりに呼ぶこともできます |
| `protected virtual long GetTimestamp()` | 入力の時刻として使うミリ秒単位の値を返します |
| `protected virtual void OnKeyDown(...)` / `OnKeyUp(...)` / `OnErrorOccurred(...)` | それぞれのイベントを発生させます |
| `protected virtual void Dispose(bool disposing)` | フックを終了します。override する場合は最後に `base.Dispose(disposing)` を呼びます |
| `protected const int RecentInputMaxLength` | `RecentInput` の最大の文字数（50） |
| `protected bool IsDisposed` / `protected void ThrowIfDisposed()` | 破棄済みかどうかの確認 |

## KeyboardHookEventArgs

| プロパティ | 説明 |
| --- | --- |
| `Keys KeyCode` | キー。番号が必要な場合は `(int)e.KeyCode`、名前が必要な場合は `e.KeyCode.ToString()` を使います |
| `int ScanCode` | スキャン コード |
| `bool IsKeyDown` | 押された場合は true、離された場合は false。Alt を押しながらの入力も含みます |
| `bool IsRepeat` | 押し続けたことによる繰り返しの場合は true。ロック画面の間に離すなどして離上が通知されなかったキーは、次の 1 回目の押下も true になります |
| `bool IsInjected` | プログラムから送られた入力（`SendInput` など）の場合は true |
| `long Timestamp` | 経過時間の計算に使うミリ秒単位の値（日時ではありません） |
| `bool Handled` | true にすると、このキーの押下を捨てて、ほかのアプリケーションに渡しません。離上のときは無視します |

コンストラクターは `KeyboardHookEventArgs(Keys keyCode, int scanCode, bool isKeyDown, bool isRepeat, bool isInjected, long timestamp)` です。

## KeyboardHookItem

検出条件の基底クラスです。`KeyboardHookSequence` で表せない条件は、このクラスを継承して作ります。

| メンバー | 説明 |
| --- | --- |
| `event EventHandler Detected` | 条件に合う入力を検出したときに発生します |
| `bool TakeDetected()` | 前回の呼び出しの後に検出していれば true を返し、検出した状態を解除します。その間に複数回検出していても true になるのは 1 回だけです。別のスレッドからも呼べます |
| `bool IsEnabled` | false にすると `KeyboardHook` から通知されなくなります。false にしたときに `Reset` を呼びます。既定値は true |
| `void Reset()` | 入力の途中の状態と、検出した状態を消去します |
| `abstract void HandleKeyEvent(KeyboardHookEventArgs e)` | キーの押下・離上ごとに `KeyboardHook` から呼ばれます |
| `protected virtual void OnDetected(EventArgs e)` | 検出した状態にして `Detected` を発生させます。派生クラスで条件に合ったときに呼びます |

```csharp
// いずれかのファンクション キーが押されたら検出する
public class AnyFunctionKeyItem : KeyboardHookItem
{
    public override void HandleKeyEvent(KeyboardHookEventArgs e)
    {
        if (e.IsKeyDown && !e.IsRepeat && e.KeyCode >= Keys.F1 && e.KeyCode <= Keys.F24)
        {
            OnDetected(EventArgs.Empty);
        }
    }
}
```

## KeyboardHookSequence

指定したキーを、順に 1 つずつ「押して離す」操作を検出します。

| コンストラクター | 説明 |
| --- | --- |
| `KeyboardHookSequence(params Keys[] keys)` | 順に押すキーを指定します。1 つだけ指定すると単押しになります |
| `KeyboardHookSequence(IEnumerable<Keys> keys, int maxInterval)` | 順に押すキーと `MaxInterval` を指定します |
| `KeyboardHookSequence(Keys key, int count)` | 同じキーを押す回数を指定します |
| `KeyboardHookSequence(Keys key, int count, int maxInterval)` | 同じキーを押す回数と `MaxInterval` を指定します |

`keys` が null の場合は `ArgumentNullException`、空の場合や、`Keys.None`・`Keys.Control` のような単独のキーではない値を含む場合は `ArgumentException`、`count` が 1 未満・`maxInterval` が負の場合は `ArgumentOutOfRangeException` を投げます。

| プロパティ | 説明 |
| --- | --- |
| `IList<Keys> Sequence` | 順に押すキー（読み取り専用） |
| `int MaxInterval` | 操作（押下・離上）の間隔の上限（ミリ秒）。既定値は 1000。0 にすると制限しません。負の値は `ArgumentOutOfRangeException` |
| `bool DetectsOnKeyDown` | true にすると、最後のキーを離したときではなく、押したときに検出します。既定値は false |

### 動作

- `Keys.ControlKey`・`Keys.ShiftKey`・`Keys.Menu`（Alt）は左右どちらのキーにも一致します。片方だけにする場合は `Keys.LControlKey` などを使います。
- `MaxInterval` は全体の時間ではなく、直前の操作からの時間です。押してから離すまでの時間も含むので、長押しは数えません。時間切れの後の入力は 1 回目として数えます。
- 途中で違うキーを押すとやり直しになります。ただし、直近の入力が先頭部分に一致していれば続きとして扱います（`A, A, B` の検出で `A, A, A, B` と押した場合も検出します）。
- キーを離す前に別のキーを押した場合（Ctrl+C や Ctrl+Shift の同時押し）もやり直しになります。同時押しの検出には使えません。ほかのキーを押したまま、指定したキーだけを押して離した場合は検出します。
- 押し続けたときの繰り返しは数えません。
- 検出した後は最初からやり直します。

| 派生クラスで使えるメンバー | 説明 |
| --- | --- |
| `protected virtual bool IsMatch(Keys expected, Keys actual)` | 押されたキーが指定したキーに当たるかどうかを返します。override すると、テンキーと数字キーを同じものとして扱うなどの変更ができます |
| `protected const int DefaultMaxInterval` | `MaxInterval` の既定値（1000） |

## KeyboardHookTextInput

押された英字（A～Z）と数字（テンキーを含む）のキーを文字列としてためます。英字は Shift や CapsLock に関係なく大文字です。IME での変換結果や記号は扱いません。検出（`Detected`・`TakeDetected`）は行わないので、`Text` を参照して使います。

```csharp
var input = new KeyboardHookTextInput();
hook.AddItem(input);
hook.KeyUp += (sender, e) =>
{
    if (input.Text == "HELP")
    {
        input.Reset();
        helpPanel.Visible = true;
    }
};
```

| メンバー | 説明 |
| --- | --- |
| `KeyboardHookTextInput()` / `KeyboardHookTextInput(int maxInterval)` | 作成します。`maxInterval` が負の場合は `ArgumentOutOfRangeException` |
| `string Text` | 入力された文字列。無い場合は空文字列 |
| `int MaxInterval` | キーの押下の間隔の上限（ミリ秒）。超えた場合は、次にキーが押されたときにそれまでの文字列を消去します。既定値は 3000。0 にすると制限しません |
| `void Reset()` | 文字列を消去します |
| `protected virtual bool IsClearKey(Keys keyCode)` | 文字列を消去するキーかどうか（既定は Esc と左右の Ctrl） |
| `protected virtual string GetInputText(Keys keyCode)` | キーに対応する文字列（対象外のキーは空文字列） |
| `protected const int DefaultMaxInterval` | `MaxInterval` の既定値（3000） |

Back キーを押すと末尾の 1 文字を消します（空の場合は何もしません）。

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 1.0.0 | 2026-12-23 | 新規作成。 |
