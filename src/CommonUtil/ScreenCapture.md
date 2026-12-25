# ScreenCapture

画面全体（すべてのモニター）、指定した範囲、指定したウィンドウの画像を取得し、ファイルに保存するメソッドを提供します。

ソース: [ScreenCapture.cs](ScreenCapture.cs)

バージョン: 1.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## 前提と注意点

- 座標は仮想画面（複数のモニターを並べた全体）上の座標です。プライマリ モニターの左上が (0, 0) で、その左や上にあるモニターは座標が負になります。負の座標もそのまま指定できます。
- マウス カーソルは画像に含みません。
- 取得した画像（`Bitmap`）は、呼び出し側で `Dispose` してください。形式は `Format32bppRgb`（透明度なし）です。
- 画面のロック中や UAC の確認画面の表示中など、画面を読み取れない状態では、画面の取得は例外（`Win32Exception` など）になるか、黒い画像になります。

### 表示倍率（DPI）

このクラスは DPI の設定を変えません。表示倍率が 100% 以外の環境で実際の画素のとおりに取得するには、**アプリ側を DPI 対応にする必要があります**。DPI 対応を宣言していないアプリでは、座標と大きさが倍率に合わせて変換された値になり、画像が縮小される、範囲がずれる、一部しか取得できないなどの場合があります。

DPI 対応は、アプリケーション マニフェスト（`app.manifest`）で宣言します。

```xml
<application xmlns="urn:schemas-microsoft-com:asm.v3">
  <windowsSettings>
    <dpiAware xmlns="http://schemas.microsoft.com/SMI/2005/WindowsSettings">true/pm</dpiAware>
  </windowsSettings>
</application>
```

`true/pm` はモニターごとの DPI に対応する指定で、倍率の異なるモニターが混在していても実際の画素で扱えます（Windows 8.1 以降。それより前の Windows では `true` と同じ扱い）。宣言すると、アプリの画面は Windows による自動の拡大がされなくなります。

### ウィンドウの取得

`CaptureWindow` は Windows の `PrintWindow` を使い、対象のウィンドウに内容を描画させて取得します。他のウィンドウに隠れた部分や、画面の外にはみ出した部分も取得できます。

- 描画は対象のアプリが行うため、**アプリによっては正しく取得できません**（全体や一部が黒や空白になる、古い内容になるなど）。例外にはならないので、必要なら画像を確認してください。その場合でも画面に見えていれば、`CaptureRectangle` にウィンドウの範囲を渡して、見えているとおりに取得できます。
- DirectX などで描画するアプリ（Web ブラウザーなど）の内容は、Windows 8.1 以降で取得できます。
- 画像の大きさはウィンドウの範囲（`GetWindowRect`）と同じです。Windows 10 以降の通常のウィンドウは、範囲の左右と下に見えない枠があり、その部分は黒などになります。
- 対象のアプリが応答しない場合は、応答するまで戻らないことがあります。
- 対象のアプリの DPI 対応の状態が呼び出し側と異なる場合は、画像の一部に縮小されて描画されたり、はみ出した部分が切れたりすることがあります。

## メソッド

すべて `public static` です。

| メソッド | 説明 |
| --- | --- |
| `CaptureVirtualScreen()` | すべてのモニターを含む仮想画面全体の画像を返します。画像の左上は仮想画面の左上（`SystemInformation.VirtualScreen` の位置）で、(0, 0) とは限りません。モニターの無い部分は黒になります |
| `CaptureRectangle(Rectangle bounds)` | 画面の指定した範囲を、見えているとおりに取得します。画像の大きさは `bounds` と同じです。画面の外の部分も画像に含み、黒になります。幅または高さが 0 以下の場合は `ArgumentOutOfRangeException` |
| `CaptureWindow(IntPtr hWnd)` | ウィンドウの画像を、枠とタイトル バーを含めて取得します（上の「ウィンドウの取得」を参照）。ウィンドウの表示状態やアクティブかどうかは変えません。例外は下の表を参照 |
| `Save(Image image, string path)` | 画像を拡張子に合わせた形式（下の表を参照）で保存します。保存先のフォルダが無い場合は作り、同じ名前のファイルがある場合は上書きします。画像は破棄しません。`image`・`path` が null の場合は `ArgumentNullException`、`path` が空文字列の場合や対応していない拡張子（拡張子なしを含む）の場合は `ArgumentException`。書き込めない場合は `IOException`・`UnauthorizedAccessException` など |

`CaptureWindow` の例外:

| 状態 | 例外 |
| --- | --- |
| ハンドルが無効（`IntPtr.Zero`、存在しないウィンドウ、閉じたウィンドウ） | `ArgumentException` |
| ウィンドウが最小化されている | `InvalidOperationException`（自動で元の大きさには戻しません） |
| ウィンドウの大きさが 0、または `PrintWindow` が失敗した | `InvalidOperationException` |

`Save` が対応している拡張子（大文字と小文字は区別しません）:

| 拡張子 | 形式 |
| --- | --- |
| `.png` | PNG |
| `.jpg`・`.jpeg` | JPEG（品質は既定値） |
| `.bmp` | BMP |
| `.gif` | GIF（256 色に減色） |
| `.tif`・`.tiff` | TIFF |

## 派生クラス向けのメンバー

どちらも `protected static` です。

| メソッド | 説明 |
| --- | --- |
| `GetImageFormat(string path)` | パスの拡張子から画像の形式を返します。null の場合は `ArgumentNullException`、空文字列や対応していない拡張子の場合は `ArgumentException` |
| `GetWindowSize(IntPtr hWnd)` | 画像を取得できるウィンドウかを確認して、大きさを返します。取得できない場合の例外は `CaptureWindow` と同じです |

## 使用例

```csharp
// すべてのモニターを取得して PNG で保存する
using (Bitmap bitmap = ScreenCapture.CaptureVirtualScreen())
{
    ScreenCapture.Save(bitmap, @"C:\capture\screen.png");
}

// 範囲を指定して取得する（プライマリ モニターの左にあるモニター）
using (Bitmap bitmap = ScreenCapture.CaptureRectangle(new Rectangle(-1920, 0, 800, 600)))
{
    pictureBox.Image = new Bitmap(bitmap);
}

// ウィンドウを取得する（閉じられた・最小化された場合に備える）
try
{
    using (Bitmap bitmap = ScreenCapture.CaptureWindow(handle))
    {
        ScreenCapture.Save(bitmap, @"C:\capture\window.png");
    }
}
catch (ArgumentException)
{
    Console.WriteLine("ウィンドウがありません。");
}
catch (InvalidOperationException ex)
{
    Console.WriteLine(ex.Message);
}
```

## 継承して使う

インスタンスは作れませんが、継承してメソッドを追加できます。

```csharp
public class MyScreenCapture : ScreenCapture
{
    protected MyScreenCapture()
    {
    }

    // プライマリ モニターを取得して保存する
    public static void SavePrimaryScreen(string path)
    {
        // 取得する前に拡張子を確認する
        GetImageFormat(path);
        using (Bitmap bitmap = CaptureRectangle(Screen.PrimaryScreen.Bounds))
        {
            Save(bitmap, path);
        }
    }
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 1.0.0 | 2026-12-25 | 新規作成。 |
