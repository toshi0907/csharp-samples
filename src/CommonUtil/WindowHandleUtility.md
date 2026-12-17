# WindowHandleUtility

ウィンドウ ハンドル（HWND）を使って、ウィンドウの列挙、情報（タイトル、プロセス名、位置と大きさ）の取得、移動、アクティブ化、最前面表示の切り替え、最小化を行うメソッドを提供します。ウィンドウの情報は [WindowHandleItem](#windowhandleitem)、位置と大きさは [WindowRect](#windowrect) で返します。

ソース: [WindowHandleUtility.cs](WindowHandleUtility.cs)（`WindowHandleItem` クラスと `WindowRect` クラスも同じファイルに含みます）

バージョン: 1.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## 前提と注意点

- Windows の user32.dll の関数（`EnumWindows`、`GetForegroundWindow`、`GetWindowRect`、`MoveWindow`、`SetWindowPos`、`SetForegroundWindow`、`ShowWindow` など）を呼び出します。
- 他のプロセスのウィンドウも操作できます。ただし、管理者権限で動いているプロセスのウィンドウは、管理者権限で動いていないプロセスからは操作できない場合があります（Windows の UIPI による制限）。
- 座標は画面（仮想画面）上の座標です。DPI 対応を宣言していないアプリケーションでは、表示スケール（125% など）に合わせて変換された座標になります。
- ウィンドウ ハンドルが `IntPtr.Zero` や存在しないウィンドウの場合も例外は投げず、戻り値（false、空の範囲、null など）で知らせます。例外を投げるのは `DebugPrint(TextWriter)` に null を渡した場合だけです。
- 複数のスレッドから同時に呼び出しても、結果が混ざることはありません（列挙の結果は呼び出しごとに新しい一覧で返します）。

## メソッド

すべて `public static` です。

### ウィンドウの情報の取得

| メソッド | 説明 |
| --- | --- |
| `GetActiveWindowHandle()` | 現在アクティブな（フォアグラウンドの）ウィンドウのハンドルを返します。無い場合（ウィンドウの切り替え中など）は `IntPtr.Zero` |
| `GetWindows()` | 表示されていて、タイトルが空でないトップレベル ウィンドウの一覧を、Windows の `EnumWindows` が列挙した順（通常は手前から奥）で返します。呼び出すたびに新しい一覧を作ります。プロセスが終了しているなどでプロセス名を取得できないウィンドウは、`ProcessName` が空文字列になります |
| `GetActiveWindowItem()` | 現在アクティブなウィンドウの情報を返します。アクティブなウィンドウが無い、表示されていない、またはタイトルが空の場合は null（`GetWindows()` の一覧に含まれないウィンドウは null） |
| `GetActiveWindowRect()` | 現在アクティブなウィンドウの位置と大きさを返します。`GetWindowRect(GetActiveWindowHandle())` と同じです |
| `GetWindowRect(IntPtr hWnd)` | ウィンドウの位置と大きさを返します。デスクトップ（クラス名 `Progman`）またはタスク バー（クラス名 `Shell_TrayWnd`）の場合は `IsDesktop` が true です。`hWnd` が `IntPtr.Zero` や存在しないウィンドウの場合は、すべて 0 で `IsDesktop` が false の `WindowRect` を返します（null は返しません） |
| `IsHandleValid(IntPtr hWnd)` | ハンドルが既存のウィンドウを指している場合は true を返します。`IntPtr.Zero` や負の値、閉じたウィンドウのハンドルの場合は false |

### ウィンドウの操作

| メソッド | 説明 |
| --- | --- |
| `MoveWindow(IntPtr hWnd, int x, int y, int width, int height)` | ウィンドウが最小化・最大化されている場合は元に戻してから、位置と大きさを変えます。その後、Z オーダーの先頭に出し（一度最前面にしてから解除する）、アクティブにします。位置と大きさを変えられた場合は true、`hWnd` が `IntPtr.Zero` や存在しないウィンドウの場合は false を返します。アクティブにできたかどうかは戻り値に含みません |
| `ActivateWindow(IntPtr hWnd)` | ウィンドウが最小化されている場合は元に戻し、アクティブ（フォアグラウンド）にします。アクティブにできた場合は true。Windows の制限により、呼び出し元のプロセスがフォアグラウンドでない場合などは、アクティブにならず（タスク バーのボタンが点滅するだけ）false になることがあります |
| `SetTopMost(IntPtr hWnd, bool isTopMost)` | `isTopMost` が true の場合はウィンドウを最前面に表示し、false の場合は解除します。ウィンドウはアクティブにしません。切り替えられた場合は true、`hWnd` が `IntPtr.Zero` の場合は false |
| `MinimizeWindow(IntPtr hWnd)` | ウィンドウを最小化します。`hWnd` が `IntPtr.Zero` の場合は何もしません |

### デバッグ用

| メソッド | 説明 |
| --- | --- |
| `DebugPrint()` | `GetWindows()` の各ウィンドウについて、`ProcName:プロセス名 Title:タイトル` と `X:左, Y:上, W:幅, H:高さ` の行をコンソールに書き出します。位置と大きさを取得できないウィンドウは 2 行目を書きません |
| `DebugPrint(TextWriter writer)` | `DebugPrint()` と同じ内容を指定した書き込み先に書き出します。`writer` が null の場合は `ArgumentNullException` |

## 派生クラス向けのメンバー

すべて `protected static` です。

| メソッド | 説明 |
| --- | --- |
| `CreateWindowHandleItem(IntPtr hWnd)` | ウィンドウの情報（ハンドル、タイトル、プロセス ID、プロセス名）を作ります。`hWnd` が `IntPtr.Zero`、表示されていない、またはタイトルが空の場合は null。`GetWindows()` と `GetActiveWindowItem()` で使います |
| `GetWindowTitle(IntPtr hWnd)` | ウィンドウのタイトルを返します。タイトルが無い場合や `hWnd` が `IntPtr.Zero` の場合は空文字列 |
| `GetWindowClassName(IntPtr hWnd)` | ウィンドウのクラス名を返します。取得できない場合や `hWnd` が `IntPtr.Zero` の場合は空文字列 |
| `IsDesktopWindow(IntPtr hWnd)` | クラス名が `Progman`（デスクトップ）または `Shell_TrayWnd`（タスク バー）の場合は true を返します |
| `GetProcessName(int processId)` | プロセス ID からプロセス名（拡張子なし）を返します。プロセスが終了している、存在しない ID などで取得できない場合は空文字列 |

## 使用例

```csharp
// 表示されているウィンドウの一覧
foreach (WindowHandleItem item in WindowHandleUtility.GetWindows())
{
    Console.WriteLine("{0} {1}", item, WindowHandleUtility.GetWindowRect(item.Handle));
}

// メモ帳のウィンドウを探して、位置と大きさを変えて前面に出す
foreach (WindowHandleItem item in WindowHandleUtility.GetWindows())
{
    if (item.ProcessName == "notepad")
    {
        WindowHandleUtility.MoveWindow(item.Handle, 100, 100, 800, 600);
        break;
    }
}

// アクティブなウィンドウの位置と大きさ（デスクトップやタスク バーは除く）
WindowRect rect = WindowHandleUtility.GetActiveWindowRect();
if (!rect.IsDesktop && rect.Width > 0)
{
    Rectangle bounds = rect.ToRectangle();
}

// 保存しておいたハンドルがまだ有効なら最前面にする
if (WindowHandleUtility.IsHandleValid(savedHandle))
{
    WindowHandleUtility.SetTopMost(savedHandle, true);
}

// デバッグ用にウィンドウの一覧を書き出す
WindowHandleUtility.DebugPrint();
```

## 継承して使う

インスタンスは作れませんが、継承してメソッドを追加できます。派生クラスでは `protected` のメソッドも使えます。

```csharp
public class MyWindowHandleUtility : WindowHandleUtility
{
    protected MyWindowHandleUtility()
    {
    }

    // タイトルが一致するウィンドウを探す
    public static IntPtr FindByTitle(string title)
    {
        foreach (WindowHandleItem item in GetWindows())
        {
            if (item.Title == title)
            {
                return item.Handle;
            }
        }

        return IntPtr.Zero;
    }

    // アクティブなウィンドウのクラス名
    public static string GetActiveWindowClassName()
    {
        return GetWindowClassName(GetActiveWindowHandle());
    }
}
```

## WindowHandleItem

ウィンドウ 1 つ分の情報（ハンドル、タイトル、プロセス）を表すクラスです。`WindowHandleUtility.GetWindows()` と `GetActiveWindowItem()` で取得します。

### プロパティ

すべて `public virtual` で、設定もできます。

| プロパティ | 型 | 説明 |
| --- | --- | --- |
| `Handle` | `IntPtr` | ウィンドウ ハンドル |
| `Title` | `string` | ウィンドウのタイトル |
| `ProcessId` | `int` | ウィンドウを作ったプロセスの ID |
| `ProcessName` | `string` | ウィンドウを作ったプロセスの名前（拡張子なし。例: `notepad`）。取得できない場合は空文字列 |

### メソッド

#### ToString()

プロセス名とタイトルを `"notepad: 無題 - メモ帳"` の形式で返します。

### 使用例

```csharp
WindowHandleItem active = WindowHandleUtility.GetActiveWindowItem();
if (active != null)
{
    Console.WriteLine("{0}（PID {1}）: {2}", active.ProcessName, active.ProcessId, active.Title);
}
```

### 継承して使う

```csharp
public class MyWindowHandleItem : WindowHandleItem
{
    public override string ToString()
    {
        return Title;
    }
}
```

## WindowRect

ウィンドウの位置と大きさ（画面座標の左・上・右・下）を表すクラスです。`WindowHandleUtility.GetWindowRect` と `GetActiveWindowRect()` で取得します。

### プロパティ

すべて `public virtual` です。`Width`・`Height` 以外は設定もできます。

| プロパティ | 型 | 説明 |
| --- | --- | --- |
| `Left` | `int` | 左端の X 座標 |
| `Top` | `int` | 上端の Y 座標 |
| `Right` | `int` | 右端の X 座標（範囲に含まない） |
| `Bottom` | `int` | 下端の Y 座標（範囲に含まない） |
| `IsDesktop` | `bool` | ウィンドウがデスクトップまたはタスク バーの場合は true |
| `Width` | `int` | 幅（`Right - Left`）。取得のみ |
| `Height` | `int` | 高さ（`Bottom - Top`）。取得のみ |

### メソッド

| メソッド | 説明 |
| --- | --- |
| `ToRectangle()` | 位置と大きさが同じ `System.Drawing.Rectangle` を返します（`public virtual`） |
| `ToString()` | `"X:0, Y:0, W:800, H:600"` の形式の文字列を返します |

### 使用例

```csharp
WindowRect rect = WindowHandleUtility.GetWindowRect(handle);
Console.WriteLine(rect); // X:100, Y:100, W:800, H:600

// ScreenUtility などの Rectangle を使うメソッドに渡す
Rectangle bounds = rect.ToRectangle();
```

### 継承して使う

```csharp
public class MyWindowRect : WindowRect
{
    public bool IsLandscape
    {
        get { return Width > Height; }
    }
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 1.0.0 | 2026-12-18 | 新規作成。 |
