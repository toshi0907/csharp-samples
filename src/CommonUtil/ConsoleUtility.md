# ConsoleUtility

コンソール出力を扱うメソッドを提供します。標準出力（`Console.Write` など）の出力先をファイルに切り替えられます。

ソース: [ConsoleUtility.cs](ConsoleUtility.cs)

バージョン: 2.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## メソッド

すべて `public static` です。

### SetLogRedirect(string strFilePath, bool append = false)

コンソールの標準出力を、指定したファイルへの出力に切り替えます。以降の `Console.Write`・`Console.WriteLine` はファイルだけに書かれ、コンソールには表示されません。

- 書き込むたびに自動でフラッシュします。複数のスレッドから同時に書き込めます。
- ファイルが無ければ作ります。既にある場合は、`append` が false（既定値）なら**上書き**、true なら末尾に**追記**します。文字コードは BOM なしの UTF-8 で、変換できない文字（片方だけのサロゲートなど）は置換文字（U+FFFD）で書きます。フォルダは作りません。
- 切り替わるのは標準出力だけです。標準エラー（`Console.Error`）は変わりません。
- `strFilePath` が null の場合は `ArgumentNullException`、空文字列の場合は `ArgumentException`。
- フォルダが無い、書き込めないなどでファイルを開けない場合は、`StreamWriter` のコンストラクターの例外（`DirectoryNotFoundException`、`UnauthorizedAccessException`、`IOException` など）をそのまま投げます。標準出力は切り替わりません。
- ファイルは開いたままになります。別の出力先に切り替えても自動では閉じないので、不要になったら呼び出し側で閉じます。開いている間は、同じファイルへもう一度切り替えると `IOException` になります。出力中のファイルを読む場合は `FileShare.ReadWrite` を指定して開きます。
- 元に戻すには、呼び出す前の `Console.Out` を保存しておき、`Console.SetOut` で戻してからファイルを閉じます（使用例を参照）。先に閉じると、その間に他のスレッドが書き込んだときに例外になります。

## 使用例

```csharp
// アプリケーションの起動時に呼び、以降の出力をファイルに残す
ConsoleUtility.SetLogRedirect(@"C:\Logs\app.log");
Console.WriteLine("開始");

// 前回までの内容を残して追記する
ConsoleUtility.SetLogRedirect(@"C:\Logs\history.log", true);
Console.WriteLine("開始");

// 一部の処理の出力だけをファイルに残し、元の出力先に戻す
TextWriter original = Console.Out;
ConsoleUtility.SetLogRedirect(@"C:\Logs\batch.log");
try
{
    RunBatch();
}
finally
{
    // 元の出力先に戻してから、ファイルを閉じる
    TextWriter log = Console.Out;
    Console.SetOut(original);
    log.Close();
}
```

## 継承して使う

インスタンスは作れませんが、継承してメソッドを追加できます。

```csharp
public class MyConsoleUtility : ConsoleUtility
{
    protected MyConsoleUtility()
    {
    }

    // 起動のたびに上書きされないよう、日時を付けたファイルに出力する
    public static void SetTimestampedLogRedirect(string directory)
    {
        SetLogRedirect(Path.Combine(directory, DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".log"));
    }
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 2.0.0 | 2026-12-24 | `SetLogRedirect(string strFilePath)` を削除し、追記するかどうかを指定できる `SetLogRedirect(string strFilePath, bool append = false)` に置き換え。`append` を省略した場合の動作は 1.0.0 と同じ（上書き）で、`SetLogRedirect(path)` の呼び出しは書き換え不要。`Action<string>` などのデリゲートに直接渡している箇所はビルドエラーになるため、ラムダ式（`path => ConsoleUtility.SetLogRedirect(path)`）に書き換える。DLL を参照している場合は、DLL だけを差し替えず、利用側もビルドし直す。 |
| 1.0.0 | 2026-12-23 | 新規作成。 |
