# ScreenInfo

モニター 1 台分の情報（デバイス名、解像度、作業領域、色数、リフレッシュレートなど）を表すクラスです。[ScreenUtility](ScreenUtility.md) で取得します。

ソース: [ScreenInfo.cs](ScreenInfo.cs)

## 座標と大きさ

- `Bounds` と `WorkingArea` は、複数のモニターを並べた仮想画面上の座標です。プライマリ モニターの左上が (0, 0) で、その左や上にあるモニターは座標が負になります。
- DPI 対応を宣言していないアプリケーションでは、`Bounds`・`WorkingArea`・`Width`・`Height` は表示スケール（125% など）を掛けた後の論理的な大きさになります。実際の画素数は `PhysicalWidth` と `PhysicalHeight` で確認できます。

## プロパティ

すべて `public virtual` です。テストや保存しておいた情報から作れるように、`Width`・`Height` 以外は設定もできます。

| プロパティ | 型 | 説明 |
| --- | --- | --- |
| `Index` | `int` | `ScreenUtility.GetScreens()` が返した一覧での位置（0 始まり） |
| `DeviceName` | `string` | モニターのデバイス名（例: `\\.\DISPLAY1`） |
| `IsPrimary` | `bool` | プライマリ モニターかどうか |
| `Bounds` | `Rectangle` | モニター全体の範囲（仮想画面上の座標） |
| `WorkingArea` | `Rectangle` | タスク バーなどを除いた作業領域（仮想画面上の座標） |
| `Width` | `int` | 横の解像度（`Bounds` の幅）。取得のみ |
| `Height` | `int` | 縦の解像度（`Bounds` の高さ）。取得のみ |
| `BitsPerPixel` | `int` | 1 画素あたりのビット数（色数） |
| `PhysicalWidth` | `int` | 表示設定の横の画素数。表示スケールの影響を受けない。取得できない場合は 0 |
| `PhysicalHeight` | `int` | 表示設定の縦の画素数。表示スケールの影響を受けない。取得できない場合は 0 |
| `RefreshRate` | `int` | リフレッシュレート（Hz）。取得できない場合は 0 |

## メソッド

### ToString()

位置、デバイス名、解像度を `"0: \\.\DISPLAY1 1920x1080 (プライマリ)"` の形式で返します。プライマリでない場合は `" (プライマリ)"` が付きません。

## 使用例

```csharp
foreach (ScreenInfo screen in ScreenUtility.GetScreens())
{
    Console.WriteLine(screen); // 0: \\.\DISPLAY1 1920x1080 (プライマリ)
    Console.WriteLine("作業領域: {0}、{1} Hz", screen.WorkingArea, screen.RefreshRate);
}

// テストや計算用に自分で作ることもできる
var info = new ScreenInfo
{
    Index = 0,
    IsPrimary = true,
    Bounds = new Rectangle(0, 0, 1920, 1080),
    WorkingArea = new Rectangle(0, 0, 1920, 1040),
};
```

## 継承して使う

```csharp
public class MyScreenInfo : ScreenInfo
{
    public bool IsPortrait
    {
        get { return Height > Width; }
    }

    public override string ToString()
    {
        return base.ToString() + (IsPortrait ? " 縦" : " 横");
    }
}
```
