# ScreenUtility

画面（モニター）の情報を取得するメソッドと、マルチモニターでのウィンドウ配置を助けるメソッドを提供します。2 つの矩形の重なりも判定できます。モニターの情報は [ScreenInfo](#screeninfo) で返します。

ソース: [ScreenUtility.cs](ScreenUtility.cs)（`ScreenInfo` クラスも同じファイルに含みます）

バージョン: 2.2.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## 座標とモニターの一覧

- 座標はすべて仮想画面（複数のモニターを並べた全体）上の座標です。プライマリ モニターの左上が (0, 0) で、その左や上にあるモニターは座標が負になります。
- 位置の判定や配置の計算をするメソッドには、モニターの一覧（`IEnumerable<ScreenInfo>`）を引数で渡す版があります。保存しておいた一覧や、テスト用に作った一覧で計算できます。引数で渡さない版は、現在のモニターの一覧（`GetScreens()`）を使います。
- 一覧を渡す版は、一覧が null の場合に `ArgumentNullException` を投げます。一覧の中の null の要素は無視します。

## メソッド

すべて `public static` です。

### モニターの情報の取得

| メソッド | 説明 |
| --- | --- |
| `GetScreenCount()` | 接続されているモニターの数を返します |
| `IsMultiScreen()` | モニターが 2 台以上接続されている場合は true を返します |
| `GetScreens()` | すべてのモニターの情報を返します。`ScreenInfo.Index` は一覧での位置です。表示設定の画素数とリフレッシュレートも取得します |
| `GetPrimaryScreen()` | プライマリ モニターの情報を返します。モニターが無い場合は null |
| `GetPrimaryScreen(IEnumerable<ScreenInfo> screens)` | 一覧からプライマリ モニターを探します。プライマリが無い場合は一覧の先頭、一覧が空の場合は null を返します |
| `GetVirtualScreenBounds()` | すべてのモニターを含む仮想画面の範囲を返します |
| `GetVirtualScreenBounds(IEnumerable<ScreenInfo> screens)` | 一覧のすべてのモニターを含む最小の範囲を返します。一覧が空の場合は `Rectangle.Empty` |

### 位置からモニターを探す

| メソッド | 説明 |
| --- | --- |
| `GetScreen(Point point)` / `GetScreen(Point point, IEnumerable<ScreenInfo> screens)` | 点（例: `Cursor.Position`）があるモニターを返します。どのモニターにも無い場合は最も近いモニター、モニターが無い場合は null |
| `GetScreen(Rectangle bounds)` / `GetScreen(Rectangle bounds, IEnumerable<ScreenInfo> screens)` | 範囲（ウィンドウの位置と大きさなど）が最も多く重なっているモニターを返します。どのモニターにも重なっていない場合は最も近いモニターです。重なりや距離が同じ場合は一覧で先のモニター、モニターが無い場合は null |
| `GetScreen(Control control)` | コントロール（フォームなど）が表示されているモニターを返します。`control` が null の場合は `ArgumentNullException` |

### ウィンドウの配置

| メソッド | 説明 |
| --- | --- |
| `IsOnScreen(Rectangle bounds)` / `IsOnScreen(Rectangle bounds, IEnumerable<ScreenInfo> screens)` | 範囲の一部でも、いずれかのモニターに表示される場合は true を返します。辺が接しているだけの場合は false。保存しておいたウィンドウの位置が、モニターを外した後も画面内にあるかの確認などに使います |
| `FitToScreen(Rectangle bounds)` / `FitToScreen(Rectangle bounds, IEnumerable<ScreenInfo> screens)` | 範囲が最も多く重なっている（重なっていなければ最も近い）モニターの作業領域に収まるように、位置を移動し、はみ出す場合は大きさを縮めます。モニターが無い場合は `bounds` のまま返します。保存しておいたウィンドウの位置を復元するときに使います |
| `FitToArea(Rectangle bounds, Rectangle area)` | 範囲が領域（モニターの作業領域など）に収まるように、位置を移動し、はみ出す場合は大きさを縮めます。すでに収まっている場合はそのまま返します |
| `CenterInArea(Size size, Rectangle area)` | 指定した大きさの範囲を、領域の中央に置いたときの位置と大きさを返します。領域より大きい場合は領域の大きさに縮めます |

### 矩形の重なりの判定

| メソッド | 説明 |
| --- | --- |
| `IsRectOverlap(int left1, int top1, int right1, int bottom1, int left2, int top2, int right2, int bottom2)` | 左端・上端・右端・下端で指定した 2 つの矩形が重なっている場合は true を返します。`IsOnScreen` と違い、辺や角が接しているだけの場合も true です。左右や上下が逆の矩形（`left1 > right1` など）は補正しないので、正しく判定できません |

## 派生クラス向けのメンバー

すべて `protected static` です。

| メソッド | 説明 |
| --- | --- |
| `CreateScreenInfo(Screen screen, int index)` | `Screen` から `ScreenInfo` を作ります。表示設定（画素数、リフレッシュレート）も取得します |
| `TryGetDisplaySettings(string deviceName, out int width, out int height, out int refreshRate)` | Win32 の `EnumDisplaySettings` でモニターの現在の表示設定を取得します。取得できない値は 0、リフレッシュレートが既定値（0 または 1）の場合も 0 です |
| `GetDistanceSquared(Point point, Rectangle bounds)` | 点と範囲の距離の 2 乗を返します。点が範囲の中にある場合は 0 |
| `GetDistanceSquared(Rectangle a, Rectangle b)` | 2 つの範囲の距離（間の隙間）の 2 乗を返します。重なっている場合や、辺が接している場合は 0 |
| `GetIntersectionArea(Rectangle a, Rectangle b)` | 2 つの範囲が重なっている部分の面積を返します。重なっていない場合は 0 |
| `Clamp(int value, int min, int max)` | 値を最小値と最大値の間に収めます。最大値が最小値より小さい場合は最小値を返します |

## 使用例

```csharp
// モニターの数と情報
int count = ScreenUtility.GetScreenCount();
foreach (ScreenInfo screen in ScreenUtility.GetScreens())
{
    Console.WriteLine(screen);
}

// 保存しておいた位置でフォームを開く。外したモニターに残っていれば作業領域へ戻す
Rectangle saved = Properties.Settings.Default.WindowBounds;
form.StartPosition = FormStartPosition.Manual;
form.Bounds = ScreenUtility.FitToScreen(saved);

// マウス カーソルのあるモニターの中央にフォームを置く
ScreenInfo current = ScreenUtility.GetScreen(Cursor.Position);
form.Bounds = ScreenUtility.CenterInArea(form.Size, current.WorkingArea);

// 2 つの矩形（左・上・右・下）が重なっているかを判定する
bool overlap = ScreenUtility.IsRectOverlap(0, 0, 100, 100, 50, 50, 150, 150);   // true
bool touching = ScreenUtility.IsRectOverlap(0, 0, 100, 100, 100, 0, 200, 100);  // true（辺が接している）
bool separate = ScreenUtility.IsRectOverlap(0, 0, 100, 100, 101, 0, 200, 100);  // false

// テスト用のモニターの一覧で計算する
var screens = new List<ScreenInfo>
{
    new ScreenInfo { IsPrimary = true, Bounds = new Rectangle(0, 0, 1920, 1080), WorkingArea = new Rectangle(0, 0, 1920, 1040) },
    new ScreenInfo { Bounds = new Rectangle(1920, 0, 1280, 1024), WorkingArea = new Rectangle(1920, 0, 1280, 984) },
};
bool visible = ScreenUtility.IsOnScreen(new Rectangle(3300, 100, 400, 300), screens); // false
Rectangle fitted = ScreenUtility.FitToScreen(new Rectangle(3300, 100, 400, 300), screens); // 2 台目の作業領域に収まる
```

## 継承して使う

インスタンスは作れませんが、継承してメソッドを追加できます。派生クラスでは `protected` の計算用メソッドも使えます。

```csharp
public class MyScreenUtility : ScreenUtility
{
    protected MyScreenUtility()
    {
    }

    public static ScreenInfo GetLargestScreen()
    {
        ScreenInfo largest = null;
        foreach (ScreenInfo screen in GetScreens())
        {
            if (largest == null || GetIntersectionArea(screen.Bounds, screen.Bounds) > GetIntersectionArea(largest.Bounds, largest.Bounds))
            {
                largest = screen;
            }
        }

        return largest;
    }
}
```

## ScreenInfo

モニター 1 台分の情報（デバイス名、解像度、作業領域、色数、リフレッシュレートなど）を表すクラスです。`ScreenUtility` で取得します。

### 座標と大きさ

- `Bounds` と `WorkingArea` は、複数のモニターを並べた仮想画面上の座標です。プライマリ モニターの左上が (0, 0) で、その左や上にあるモニターは座標が負になります。
- DPI 対応を宣言していないアプリケーションでは、`Bounds`・`WorkingArea`・`Width`・`Height` は表示スケール（125% など）を掛けた後の論理的な大きさになります。実際の画素数は `PhysicalWidth` と `PhysicalHeight` で確認できます。

### プロパティ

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

### メソッド

すべて `public virtual` です（`ToString()` は `override`）。

#### 作業領域の割合から位置・大きさを取得する

| メソッド | 計算式 | 説明 |
| --- | --- | --- |
| `GetLeftByRate(double rate)` | `WorkingArea.Left + WorkingArea.Width * rate` | 作業領域の左端から、幅の `rate` 倍だけ右へ進んだ位置の X 座標（仮想画面上の座標）を返します |
| `GetTopByRate(double rate)` | `WorkingArea.Top + WorkingArea.Height * rate` | 作業領域の上端から、高さの `rate` 倍だけ下へ進んだ位置の Y 座標（仮想画面上の座標）を返します |
| `GetWidthByRate(double rate)` | `WorkingArea.Width * rate` | 作業領域の幅の `rate` 倍の大きさを返します |
| `GetHeightByRate(double rate)` | `WorkingArea.Height * rate` | 作業領域の高さの `rate` 倍の大きさを返します |

- `rate` は割合です（0.5 で半分、1.0 で全体）。0.0 ～ 1.0 の範囲かどうかは確認せず、範囲外の値もそのまま計算します。負の値や 1.0 を超える値では、結果が作業領域の外の位置や、負・作業領域より大きいサイズになります。
- 結果は `Convert.ToInt32` で整数に丸めます。端数がちょうど 0.5 の場合は偶数の方に丸めます（2.5 は 2、3.5 は 4）。位置と大きさは別々に丸めるので、並べた範囲の境目が 1 ずれることがあります。
- `rate` が `double.NaN` や無限大の場合、または結果が `int` の範囲を超える場合は `OverflowException` を投げます。

#### ToString()

位置、デバイス名、解像度を `"0: \\.\DISPLAY1 1920x1080 (プライマリ)"` の形式で返します。プライマリでない場合は `" (プライマリ)"` が付きません。

### 使用例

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

// 作業領域の右半分の位置と大きさを取得する
var rightHalf = new Rectangle(
    info.GetLeftByRate(0.5),     // 960
    info.GetTopByRate(0.0),      // 0
    info.GetWidthByRate(0.5),    // 960
    info.GetHeightByRate(1.0));  // 1040
```

### 継承して使う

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

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 2.2.0 | 2026-12-23 | `ScreenInfo` に `GetLeftByRate(double rate)`・`GetTopByRate(double rate)`・`GetWidthByRate(double rate)`・`GetHeightByRate(double rate)` を追加。 |
| 2.1.0 | 2026-12-23 | `IsRectOverlap(int left1, int top1, int right1, int bottom1, int left2, int top2, int right2, int bottom2)` を追加。 |
| 2.0.0 | 2026-12-18 | 仕様変更: 名前空間を `CSharpSamples` から `CommonUtil` に変更（型名・メンバーは変更なし）。`using CSharpSamples;` や `CSharpSamples.ScreenUtility` のような完全修飾名で参照している箇所は、そのままではビルドエラーになるため `CommonUtil` に書き換える。 |
| 1.0.0 | 2026-12-17 | 更新履歴の記録を開始（この時点の内容を 1.0.0 とする）。 |
