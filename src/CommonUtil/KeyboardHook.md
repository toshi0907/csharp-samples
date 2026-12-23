# KeyboardHook

すべてのアプリケーションのキー入力を受け取る、グローバル キーボード フック（Win32 の低レベル キーボード フック）です。自分のアプリケーションがアクティブでないときも、キーの押下・離上を検出できます。

「Pause キーを 5 回押す」「Ctrl → Shift の順に押す」のような操作は、[KeySequenceHookItem](#keysequencehookitem) にキー・回数・制限時間を指定して登録するだけで検出できます。操作ごとにクラスを作る必要はありません。

ソース: [KeyboardHook.cs](KeyboardHook.cs)（`KeyboardHookEventArgs`・`KeyboardHookItem`・`KeySequenceHookItem`・`TextInputHookItem` クラスも同じファイルに含みます）

バージョン: 1.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## 動作と注意点

- **メッセージ ループが必要です。** `Start` を呼んだスレッドにメッセージ ループが無いと、キー入力は届きません。Windows フォームの UI スレッドで使ってください（コンソール アプリでは `Application.Run()` などが必要です）。
- イベントと検出項目の処理は、`Start` を呼んだスレッドで実行されます。スレッドセーフではないので、開始・終了や項目の登録、`TakeDetected` の呼び出しも同じスレッドで行ってください。
- **イベントの処理は短時間で終えてください。** 処理が終わるまで、パソコン全体のキー入力が待たされます。時間がかかると Windows がフックを解除することもあります。時間のかかる処理やダイアログの表示は、`BeginInvoke` やタイマーで後から実行してください。
- イベントや検出項目で発生した例外は `OnHookError` に渡し、残りの項目の処理を続けます。
- 使い終わったら `Stop` または `Dispose` を呼んでください。呼ばないと、参照が無くなってもフックが続きます（プロセスの終了時には解除されます）。
- 管理者権限で動くアプリケーションの操作中は、このアプリケーションも管理者権限で動いていないとキー入力が届きません。Ctrl+Alt+Del などは検出できません。
- 他のアプリケーションに入力したパスワードなども受け取ります。必要なキーだけを検出し、入力の内容を保存・送信しないでください。

## コンストラクター

| コンストラクター | 説明 |
| --- | --- |
| `KeyboardHook()` | キーボード フックを作成します。`Start` を呼ぶまでフックは開始しません |

## プロパティ

| プロパティ | 説明 |
| --- | --- |
| `bool IsRunning` | フックを開始しているかどうか |
| `bool IsInputDisabled` | true にすると、キーの押下を捨てて他のアプリケーション（自分も含む）に渡しません。イベントと検出項目には通知します。離した通知は、キーが押されたままにならないように常に渡します。既定は false |
| `bool IsDebugMode` | true にすると、押されたキーを `RecentInput` に記録し、`コード : 名前` の形式でコンソールに出力します。既定は false |
| `string RecentInput` | デバッグ モードの間に押されたキーの名前をつなげた文字列（末尾の最大 50 文字）。デバッグ モードでない間の入力は記録しません |
| `IList<KeyboardHookItem> Items` | 登録されている検出項目（登録順、読み取り専用） |

## メソッド

| メソッド | 説明 |
| --- | --- |
| `void Start()` | フックを開始します。開始済みの場合は何もしません。開始できない場合は `Win32Exception`、破棄済みの場合は `ObjectDisposedException` |
| `void Stop()` | フックを終了します。開始していない場合は何もしません。`Start` で再開できます |
| `void AddItem(KeyboardHookItem item)` | 検出項目を登録します。null の場合は `ArgumentNullException`、登録済みの場合は `ArgumentException`、破棄済みの場合は `ObjectDisposedException` |
| `bool RemoveItem(KeyboardHookItem item)` | 検出項目の登録を解除します。解除した場合は true、登録されていない（null を含む）場合は false |
| `void Dispose()` | フックを終了し、検出項目の登録をすべて解除します |

## イベント

| イベント | 説明 |
| --- | --- |
| `EventHandler<KeyboardHookEventArgs> KeyDown` | キーが押されたときに発生します。押したままの間は自動リピートで繰り返し発生します |
| `EventHandler<KeyboardHookEventArgs> KeyUp` | キーが離されたときに発生します |

## 派生クラスで使えるメンバー

| メンバー | 説明 |
| --- | --- |
| `protected virtual bool ProcessMessage(IntPtr wParam, IntPtr lParam)` | フックのメッセージを解析して `ProcessKey` を呼びます。Alt キーと一緒に押されたキー（`WM_SYSKEYDOWN`・`WM_SYSKEYUP`）も扱います。true を返すとキー入力を捨てます |
| `protected virtual bool ProcessKey(Keys key, bool isKeyDown, int tickCount)` | 1 回のキー入力を処理します（イベント、検出項目の順に通知）。true を返すとキー入力を捨てます。フックを開始せずに動作を確認するときにも使えます |
| `protected virtual void OnKeyDown(KeyboardHookEventArgs e)` / `OnKeyUp(KeyboardHookEventArgs e)` | イベントを発生させます |
| `protected virtual void OnHookError(Exception exception)` | 処理中に発生した例外を受け取ります。既定ではコンソールに出力します |
| `protected virtual void RecordInput(KeyboardHookEventArgs e)` | デバッグ モードのときに、押されたキーを記録・出力します |
| `protected virtual void Dispose(bool disposing)` | リソースを解放します。override する場合は最後に `base.Dispose(disposing)` を呼びます |
| `protected const int MaxRecentInputLength` | `RecentInput` の最大の文字数（50） |
| `protected bool IsDisposed` / `protected void ThrowIfDisposed()` | 破棄済みかどうかの確認 |

## 使用例

```csharp
public partial class MainForm : Form
{
    private readonly KeyboardHook hook = new KeyboardHook();

    public MainForm()
    {
        InitializeComponent();

        // 左 Ctrl キーを 3 回押す（操作の間隔は 1 秒以内）
        var ctrl = new KeySequenceHookItem(Keys.LControlKey, 3);
        ctrl.Detected += (sender, e) => BeginInvoke(new Action(Activate));
        hook.AddItem(ctrl);

        // Pause キーを 5 回押す（操作の間隔は 0.5 秒以内）
        var pause = new KeySequenceHookItem(Keys.Pause, 5) { MaxInterval = TimeSpan.FromSeconds(0.5) };
        pause.Detected += (sender, e) => hook.IsInputDisabled = !hook.IsInputDisabled;
        hook.AddItem(pause);

        // Ctrl → Shift の順に押す（左右どちらのキーでもよい）
        var ctrlShift = new KeySequenceHookItem(Keys.ControlKey, Keys.ShiftKey);
        ctrlShift.Detected += (sender, e) => statusLabel.Text = "Ctrl → Shift";
        hook.AddItem(ctrlShift);

        // Esc キーを押した時点で検出する
        var escape = new KeySequenceHookItem(Keys.Escape) { DetectOnKeyDown = true };
        escape.Detected += (sender, e) => statusLabel.Text = "Esc";
        hook.AddItem(escape);

        // 項目を作らずに、キー入力を直接受け取る
        hook.KeyDown += (sender, e) =>
        {
            if (e.Key == Keys.CapsLock)
            {
                e.Handled = true; // CapsLock キーを無効にする
            }
        };

        hook.Start();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        hook.Dispose();
        base.OnFormClosed(e);
    }
}
```

イベントを使わずに、タイマーなどで確認することもできます。

```csharp
private void timer_Tick(object sender, EventArgs e)
{
    if (escapeItem.TakeDetected())
    {
        // 前回の確認の後に Esc キーが押された
    }
}
```

## 継承して使う

```csharp
public class LoggingKeyboardHook : KeyboardHook
{
    protected override void OnHookError(Exception exception)
    {
        Trace.WriteLine(exception);
    }
}
```

## KeyboardHookEventArgs

1 回のキー入力の情報です。

`KeyboardHookEventArgs(Keys key, bool isKeyDown, bool isRepeat, int tickCount)` で作成します（通常は `KeyboardHook` が作成します）。

| プロパティ | 説明 |
| --- | --- |
| `Keys Key` | キー。修飾キーは左右を区別した値（`Keys.LControlKey`・`Keys.RShiftKey`・`Keys.LMenu` など）になります。番号は `(int)e.Key`、名前は `e.Key.ToString()` で取得できます |
| `bool IsKeyDown` | 押された場合は true、離された場合は false |
| `bool IsRepeat` | 押したままによる自動リピートの場合は true。離した通知が届かなかった場合に備え、前回の押下から 2 秒を超えていれば新しい押下とみなします |
| `int TickCount` | キー入力を受け取った時刻（`Environment.TickCount` の値） |
| `bool Handled` | true を設定すると、このキーの押下を捨てて他のアプリケーションに渡しません。離されたときは設定しても無視します |

## KeyboardHookItem

`KeyboardHook` に登録して、特定のキー操作を検出する項目の抽象クラスです。`KeySequenceHookItem` で表せない操作を検出したい場合に継承します。

| メンバー | 説明 |
| --- | --- |
| `bool IsEnabled` | 検出が有効かどうか。既定は true。false の間はキー入力が通知されません。false を設定すると `Reset` を呼びます |
| `event EventHandler Detected` | キー操作を検出したときに発生します |
| `abstract void ProcessKey(KeyboardHookEventArgs e)` | キー入力を受け取ります。派生クラスで実装し、検出したら `OnDetected` を呼びます |
| `bool TakeDetected()` | 前回の呼び出しの後に検出したかどうかを返し、検出済みの状態を消します |
| `void Reset()` | 検出済みの状態と、途中まで進んだ検出の状態を消します |
| `protected virtual void OnDetected(EventArgs e)` | 検出済みの状態にして `Detected` イベントを発生させます |
| `protected static bool IsExpired(int lastTickCount, int tickCount, TimeSpan interval)` | 前回の時刻から `interval` を超えて経過したかどうかを返します。`interval` が 0 以下の場合は常に false |

```csharp
// 複数のキー（Ctrl と Space）を同時に押したことを検出する項目
public class CtrlSpaceHookItem : KeyboardHookItem
{
    private bool controlPressed;

    public override void ProcessKey(KeyboardHookEventArgs e)
    {
        if (e.Key == Keys.LControlKey)
        {
            controlPressed = e.IsKeyDown;
        }
        else if (e.Key == Keys.Space && e.IsKeyDown && !e.IsRepeat && controlPressed)
        {
            OnDetected(EventArgs.Empty);
        }
    }

    public override void Reset()
    {
        base.Reset();
        controlPressed = false;
    }
}
```

## KeySequenceHookItem

同じキーの複数回押しや、複数のキーの順次押しを検出する汎用の項目です。

### 検出の条件

- 指定したキーを 1 つずつ「押して離す」操作を、順に行うと検出します。最後のキーは離したときに検出します（`DetectOnKeyDown` が true の場合は押したとき）。
- 押す・離すの各操作の間隔が `MaxInterval` を超えると、最初からやり直しになります。全体の時間ではなく、直前の操作からの時間です。キーを長く押したままにした場合もやり直しになります。
- 途中で別のキーを押すと、やり直しになります。前のキーを離す前に次のキーを押した場合（Ctrl+C など）も同じです。そのため、Ctrl+C を続けて押しても「Ctrl を 3 回」とは検出しません。
- 押したままによる自動リピートは、押した回数に数えません。
- 検出した後は、次の検出を最初から始めます。

### コンストラクター

| コンストラクター | 説明 |
| --- | --- |
| `KeySequenceHookItem(params Keys[] keys)` | 指定したキーを順に押したことを検出します。null の場合は `ArgumentNullException`、空の場合は `ArgumentException` |
| `KeySequenceHookItem(Keys key, int count)` | 同じキーを `count` 回続けて押したことを検出します。`count` が 1 ～ 100 でない場合は `ArgumentOutOfRangeException` |

- `Keys.ControlKey`・`Keys.ShiftKey`・`Keys.Menu`（Alt）を指定すると、左右どちらのキーでも検出します。左右を区別する場合は `Keys.LControlKey` などを指定します。
- `Keys.None` と修飾フラグ（`Keys.Control`・`Keys.Shift`・`Keys.Alt`）を指定すると `ArgumentException` を投げます。

### メンバー

| メンバー | 説明 |
| --- | --- |
| `IList<Keys> KeySequence` | 検出するキー（押す順、読み取り専用） |
| `TimeSpan MaxInterval` | 操作の間隔の上限。既定は 1 秒。`TimeSpan.Zero` にすると無制限。負の値の場合は `ArgumentOutOfRangeException` |
| `bool DetectOnKeyDown` | 最後のキーを離したときではなく、押したときに検出するかどうか。既定は false |
| `void ProcessKey(KeyboardHookEventArgs e)` | キー入力を受け取ります。null の場合は `ArgumentNullException` |
| `void Reset()` | 検出済みの状態と、途中まで押したキーの状態を消します |
| `protected virtual bool IsSameKey(Keys expected, Keys actual)` | 入力されたキーが指定したキーに当たるかどうかを返します。override すると、複数のキーを同じキーとして扱えます |

## TextInputHookItem

続けて入力された英数字を文字列として受け取る項目です。

- 英字は大文字、数字は `0`～`9`（テンキーを含む）になります。Shift や CapsLock の状態、日本語入力は反映しません。記号などの他のキーは無視します。
- Back キーで末尾の 1 文字を消します（空の場合は何もしません）。Esc キーと Ctrl キーですべて消します。
- 前のキーの押下から `MaxInterval` を超えてから次のキーを押すと、それまでの文字列を消します。時間が過ぎただけでは消えません。
- 自分では検出を行わないので、`Detected` は発生しません。特定の文字列を検出したい場合は、下の例のように継承します。

| メンバー | 説明 |
| --- | --- |
| `string Text` | 入力された文字列。無い場合は空文字列 |
| `TimeSpan MaxInterval` | 入力の間隔の上限。既定は 3 秒。`TimeSpan.Zero` にすると無制限。負の値の場合は `ArgumentOutOfRangeException` |
| `void ProcessKey(KeyboardHookEventArgs e)` | キー入力を受け取ります。null の場合は `ArgumentNullException` |
| `void Reset()` | 入力された文字列を消します |
| `protected virtual bool IsClearKey(Keys key)` | 文字列を消すキーかどうかを返します |
| `protected virtual string GetKeyText(Keys key)` | キーに対応する文字列を返します。対応する文字が無い場合は空文字列 |

```csharp
// 「GO」と入力されたことを検出する項目
public class CommandHookItem : TextInputHookItem
{
    public override void ProcessKey(KeyboardHookEventArgs e)
    {
        base.ProcessKey(e);
        if (e.IsKeyDown && Text == "GO")
        {
            Reset();
            OnDetected(EventArgs.Empty);
        }
    }
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 1.0.0 | 2026-12-23 | 新規作成。 |
