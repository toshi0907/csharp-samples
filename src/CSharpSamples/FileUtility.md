# FileUtility

ファイルを扱うメソッドを提供します。保存先のフォルダの作成、他のプロセスが書き込み中のファイルの読み込み、書き込み途中の状態を残さない保存ができます。

ソース: [FileUtility.cs](FileUtility.cs)

## メソッド

すべて `public static` です。

### EnsureDirectory(string filePath)

ファイル `filePath` のあるフォルダが無ければ作成します（途中のフォルダもまとめて作成します）。相対パスはカレント ディレクトリを基準にします。

- `filePath` が null の場合は `ArgumentNullException`、空文字列の場合は `ArgumentException`。

### ReadAllTextShared(string path, Encoding encoding)

ファイルの全文を共有モード（`FileShare.ReadWrite | FileShare.Delete`）で読み込みます。他のプロセスが書き込み中のログファイルなども読めます。

- `encoding` は文字コードです。ファイルに BOM がある場合は BOM を優先します。
- 引数が null の場合は `ArgumentNullException`、`path` が空文字列の場合は `ArgumentException`。

### WriteAllTextAtomic(string path, string contents, Encoding encoding)

一時ファイル（`保存先.ランダムな文字列.tmp`）に書き込んでから置き換えることで、書き込み途中の状態が残らないようにファイルを保存します。

- 保存先のフォルダが無ければ作成します。
- 保存先が既にある場合は `File.Replace`、無い場合は `File.Move` で置き換えます。失敗した場合も一時ファイルは削除します。
- 引数が null の場合は `ArgumentNullException`、`path` が空文字列の場合は `ArgumentException`。

## 使用例

```csharp
// 設定ファイルを安全に保存する（フォルダが無ければ作る）
FileUtility.WriteAllTextAtomic(@"C:\data\settings\app.json", json, Encoding.UTF8);

// 他のアプリが書き込み中のログを読む
string log = FileUtility.ReadAllTextShared(@"C:\logs\app.log", Encoding.UTF8);

// 出力先のフォルダを用意してから別の処理で書き込む
FileUtility.EnsureDirectory(@"C:\output\report.csv");
```

## 継承して使う

インスタンスは作れませんが、継承してメソッドを追加できます。

```csharp
public class MyFileUtility : FileUtility
{
    protected MyFileUtility()
    {
    }

    public static void WriteAllTextUtf8(string path, string contents)
    {
        WriteAllTextAtomic(path, contents, new UTF8Encoding(false));
    }
}
```
