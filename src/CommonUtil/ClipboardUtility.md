# ClipboardUtility

クリップボードのテキスト・画像・ファイルのドロップリスト（エクスプローラーでコピーしたファイルの一覧）の取得・設定・有無の確認と、クリップボードのクリアを行うメソッドを提供します。クリップボードが他のプロセスに使用されている場合は再試行し、それでも失敗したときに例外を投げるメソッドと、戻り値で知らせる `Try～` メソッドがあります。クリップボードの操作には標準の `System.Windows.Forms.Clipboard` を使います。

ソース: [ClipboardUtility.cs](ClipboardUtility.cs)

バージョン: 2.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## 前提と注意点

- 設定するメソッド（`Set～`・`TrySet～`）は STA スレッドから呼び出す必要があります（Windows フォームの UI スレッドは STA です。コンソール アプリでは `Main` に `[STAThread]` を付けます）。STA でないスレッドから呼び出すと、`Try～` を含めて `ThreadStateException` を投げます。取得・有無の確認・クリアはどのスレッドからでも呼び出せます（STA でないスレッドから呼び出した場合は、内部で共有の STA スレッド〔バックグラウンド〕を 1 つ作り、そこで順に実行して終わるまで待ちます）。
- 再試行の間は呼び出し元のスレッドが止まります。既定値では、使用中のままの場合に失敗が分かるまで約 1 秒かかります。
- 設定すると、クリップボードにあった他の形式のデータは無くなります（テキストと画像を同時に設定することはできません）。設定した内容は、アプリケーションの終了後も残ります。
- 設定・クリアに失敗した場合、クリップボードの内容は元のままとは限りません（設定しようとしたデータが入っていることや、空になっていることもあります）。失敗した後に呼び出し直すと、その間に他のアプリケーションがコピーした内容を消すことがあるので、再試行には引数の `retryCount` を使ってください。
- STA でないスレッドからの呼び出しは、アプリケーション全体で 1 つずつ実行します。コピー元の応答が遅いなどで先の呼び出しに時間がかかると、後の呼び出しは（`retryCount` が 0 でも）その間待ちます。待ち時間の上限の指定や取り消しはできません。クリアは順番が来た時点の内容を消すので、待っている間に他のアプリケーションがコピーした内容も消えます（避けたい場合は STA スレッドから呼び出します）。

## 再試行と失敗したときの動作

失敗した場合は、`retryInterval` ミリ秒待ってから、最大 `retryCount` 回まで再試行します（最初の 1 回を含めると最大 `retryCount + 1` 回）。設定とクリアは「クリップボードへの登録」と「終了後も残すためのコピー」の 2 段階で行い、それぞれで最大 `retryCount` 回まで再試行します。

取得は、標準の `Clipboard` が内部でも再試行する（100 ミリ秒間隔で 10 回。変更できません）ため、`retryCount` 回に加えて、経過時間が `retryCount × retryInterval` ミリ秒に達した場合も打ち切ります。使用中のままの場合、失敗が分かるまで、短い時間を指定しても約 1 秒かかることがあります（`retryCount` が 0 の場合も同じです）。

| 定数 | 値 | 説明 |
| --- | --- | --- |
| `DefaultRetryCount` | 10 | 再試行する回数の既定値 |
| `DefaultRetryInterval` | 100 | 再試行する間隔（ミリ秒）の既定値 |

取得・設定・クリアの各メソッドには、末尾に `int retryCount, int retryInterval` を付けて回数と間隔を指定できるオーバーロードがあります（例: `GetText(3, 50)`、`TrySetText("abc", 3, 50)`）。どちらも 0 以上で、負の値の場合は `ArgumentOutOfRangeException` です。`retryCount` が 0 の場合は再試行しません（取得の内部の再試行を除く）。

| メソッド | 再試行しても失敗した場合 |
| --- | --- |
| `Contains～`・`Get～`・`Set～`・`Clear` | `System.Runtime.InteropServices.ExternalException` を投げる |
| `TryGet～`・`TrySet～`・`TryClear` | false を返す。`TryGet～` の `out` 引数はデータが無い場合と同じ値（空文字列、null、空の一覧）になる |

- 他のプロセスが使用している場合のほか、データが壊れている、コピー元のアプリケーションが応答しないなどでデータを読み取れない場合も、失敗として扱います。コピー元の応答を待つため、失敗が分かるまで時間がかかることがあります。
- `Try～` メソッドも、引数の誤り（null、描画できない画像など）と STA でないスレッドからの設定は例外で知らせます。

## メソッド

すべて `public static` です。再試行の回数と間隔を指定するオーバーロードは省略しています。

### 有無の確認

| メソッド | 説明 |
| --- | --- |
| `ContainsText()` | テキストがある場合は true |
| `ContainsImage()` | 画像（ビットマップ）がある場合は true |
| `ContainsFileDropList()` | ファイルのドロップリストがある場合は true |

他のプロセスが使用している場合は約 1 秒再試行し、それでも確認できないときは `ExternalException` を投げます。再試行の指定や `Try～` メソッドはありません。

### 取得

| メソッド | 説明 |
| --- | --- |
| `GetText()` / `TryGetText(out string text)` | テキストを取得します。テキストが無い場合は空文字列 |
| `GetImage()` / `TryGetImage(out Image image)` | 画像を取得します。画像が無い場合は null。取得した画像は呼び出し元で `Dispose` します |
| `GetFileDropList()` / `TryGetFileDropList(out IList<string> paths)` | ファイルやフォルダのパスの一覧を取得します。無い場合は空の一覧 |

**`TryGet～` の戻り値は、クリップボードを読み取れたかどうかです**。目的の形式のデータが無い場合も、読み取れていれば true を返します（`TryGetImage` は true でも `image` が null のことがあります）。使用中で読み取れなかった場合と、データが無い場合を区別できるようにするためです。

### 設定

| メソッド | 説明 |
| --- | --- |
| `SetText(string text)` / `TrySetText(string text)` | テキストを設定します。null の場合は `ArgumentNullException`、空文字列の場合は `ArgumentException`（空にするときは `Clear()` を使います） |
| `SetImage(Image image)` / `TrySetImage(Image image)` | 画像を設定します。null の場合は `ArgumentNullException`。コピーをビットマップとして設定するので、透過部分は白になり（標準の `Clipboard.SetImage` では薄い灰色）、メタファイルはビットマップに変換されます。設定した後は `image` を破棄してかまいません |
| `SetFileDropList(IEnumerable<string> paths)` / `TrySetFileDropList(IEnumerable<string> paths)` | ファイルやフォルダのパスの一覧を設定します（エクスプローラーに貼り付けるとコピーになります）。相対パスは絶対パスに変換します。存在するかどうかは確認しません。`paths` または要素が null の場合は `ArgumentNullException`、一覧や要素が空の場合は `ArgumentException`、パスとして正しくない要素がある場合は `Path.GetFullPath` の例外（`ArgumentException`、`NotSupportedException`、`PathTooLongException` など） |

### クリア

| メソッド | 説明 |
| --- | --- |
| `Clear()` / `TryClear()` | クリップボードを空にします。このクラスで扱わない形式のデータも消えます |

## 派生クラス向けのメンバー

すべて `protected static` です。

| メソッド | 説明 |
| --- | --- |
| `Execute(Action action, int retryCount, int retryInterval)` | 処理を実行し、`ExternalException`（派生型を含む）が発生した場合は再試行します（`ErrorCode` が `CLIPBRD_E_BAD_DATA`〔0x800401D3〕の場合を除く）。再試行しても失敗した場合は最後の例外を投げます。それ以外の例外は再試行せずにそのまま投げます |
| `TryExecute(Action action, int retryCount, int retryInterval)` | `Execute` と同じですが、再試行しても失敗した場合は false を返します |
| `ExecuteRead(Action action, int retryCount, int retryInterval)` | 読み取りの処理を実行し、`ExternalException`（派生型を含む）が発生した場合は再試行します。最大 `retryCount` 回か、経過時間が `retryCount × retryInterval` ミリ秒に達するまでで打ち切り、最後の例外を投げます |
| `RunInSta(Action action)` | 処理を STA スレッドで実行します。現在のスレッドが STA ならそのまま、そうでなければ共有の STA スレッドで実行して終わるまで待ちます（複数の呼び出しは順に実行します。待機中に `Thread.Interrupt` で割り込まれても、終わるまで戻りません）。処理の例外は呼び出し元に投げます |
| `ContainsFormat(string format)` | 指定したクリップボード形式（`DataFormats.Html` など）のデータがある場合は true。形式の自動変換はしません。確認できない場合は `ExternalException` |
| `ReadData<T>(string format)` | 指定したクリップボード形式のデータを読み取ります。形式の自動変換はしません。データが無い場合は null、読み取れない場合や型が `T` でない場合は `ExternalException` |
| `ReadText()` / `ReadImage()` / `ReadFileDropList()` | 標準の `Clipboard` の内部の再試行だけで読み取ります。失敗した場合は `ExternalException` |
| `WriteDataObject(IDataObject data, int retryCount, int retryInterval)` | 再試行しながらデータを設定します。再試行しても失敗した場合は `ExternalException`、`data` が null の場合は `ArgumentNullException`。STA スレッドから呼び出します |

## 使用例

```csharp
// テキスト
ClipboardUtility.SetText("コピーする文字列");
if (ClipboardUtility.ContainsText())
{
    Console.WriteLine(ClipboardUtility.GetText());
}

// 使用中の場合に例外ではなく戻り値で受け取る
if (!ClipboardUtility.TrySetText("コピーする文字列"))
{
    MessageBox.Show("クリップボードが使用中です。もう一度実行してください。");
}

// 再試行の回数と間隔（ミリ秒）を変える
string text;
if (ClipboardUtility.TryGetText(out text, 3, 50))
{
    Console.WriteLine(text.Length == 0 ? "テキストはありません。" : text);
}

// 画像（画像が無い場合は null。using は null でもかまわない）
using (Image image = ClipboardUtility.GetImage())
{
    if (image != null)
    {
        image.Save(@"C:\temp\clipboard.png", ImageFormat.Png);
    }
}

// ファイルのドロップリスト（エクスプローラーに貼り付けられる）
ClipboardUtility.SetFileDropList(new[] { @"C:\temp\a.txt", @"C:\temp\b.txt" });
foreach (string path in ClipboardUtility.GetFileDropList())
{
    Console.WriteLine(path);
}

// 空にする
ClipboardUtility.Clear();
```

## 継承して使う

インスタンスは作れませんが、継承してメソッドを追加できます。

```csharp
public class MyClipboardUtility : ClipboardUtility
{
    protected MyClipboardUtility()
    {
    }

    // テキストと画像を同時に設定する
    public static void SetTextAndImage(string text, Image image)
    {
        var data = new DataObject();
        data.SetText(text);
        data.SetImage(image);
        WriteDataObject(data, DefaultRetryCount, DefaultRetryInterval);
    }
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 2.0.0 | 2026-12-24 | `System.Windows.Forms.Clipboard` を使う実装に書き直し（Windows の関数の直接の呼び出しを廃止）。公開メソッドの名前・引数・戻り値は同じ。<br>仕様変更（名前は同じ）: `ContainsText`・`ContainsImage`・`ContainsFileDropList` は、他のプロセスが使用中でも必ず結果を返していたが、約 1 秒再試行しても確認できない場合は `ExternalException` を投げる。<br>仕様変更（名前は同じ）: `GetText`・`GetImage`・`GetFileDropList` と `TryGet～` は、使用中の場合に `retryCount`・`retryInterval` の指定どおりに打ち切っていたが、標準のクラスの内部の再試行のため、短い時間を指定しても失敗が分かるまで約 1 秒かかることがある（既定値の場合は以前と同じ約 1 秒）。データを読み取れない場合は再試行しなかったが、使用中の場合と区別できないため再試行する。派生クラス向けの `ReadText`・`ReadImage`・`ReadFileDropList` も、使用中の場合に約 1 秒再試行する。<br>仕様変更（名前は同じ）: `Clear`・`TryClear` は、失敗した場合はクリップボードを変更していなかったが、空にした後の確定に失敗した場合は、空になっていても `ExternalException` を投げる（`TryClear` は false を返す）。<br>仕様変更（名前は同じ）: STA でないスレッドからの取得・有無の確認・クリアは、呼び出したスレッドで実行していたが、共有の STA スレッドで 1 つずつ実行するため、先の呼び出しが終わるまで待つことがある（待っている間に他のアプリケーションがコピーした内容も、クリアで消える）。<br>削除: 派生クラス向けの `ExecuteWithOpenClipboard`・`GetClipboardHandle`・`ContainsFormat(int format)`・`EmptyClipboard`。移行先は `ReadData<T>(string format)`・`ContainsFormat(string format)`・`Clear(int retryCount, int retryInterval)`（`Clear` は中で再試行するので、`Execute`・`TryExecute` では囲まない）。<br>追加: 派生クラス向けの `ExecuteRead`・`RunInSta`。 |
| 1.0.0 | 2026-12-23 | 新規作成。 |
