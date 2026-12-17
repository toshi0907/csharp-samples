# PathTypeUtility

文字列が URL・ファイル・フォルダのどれに当たるかを判定するメソッドを提供します。結果は [PathType](#pathtype) 列挙型で返します。

ソース: [PathTypeUtility.cs](PathTypeUtility.cs)（`PathType` 列挙型も同じファイルに含みます）

バージョン: 2.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## 判定のルール

- ファイルとフォルダは、実際に存在するかどうかで判定します。存在しないパスはファイルともフォルダとも判定しません。
- 相対パスはカレント ディレクトリを基準に、UNC パス（`\\server\share\...`）はそのまま判定します。
- 前後の空白と、前後を囲む二重引用符（エクスプローラーの「パスのコピー」で付くもの）は取り除いてから判定します。
- null・空文字列・パスとして使えない文字を含む文字列では例外を投げず、該当しない（false、`PathType.None`）として扱います。
- URL は、スキームとホスト名を持つ絶対 URL だけを URL とみなします。相対 URL や `file://`、UNC パスは URL とみなしません。

## メソッド

すべて `public static` です。

### GetPathType(string value)

URL、フォルダ、ファイルの順に判定し、最初に当てはまった種類を返します。どれにも当たらない場合は `PathType.None` です。

### IsUrl(string value)

文字列が http・https・ftp の URL かどうかを判定します。

### IsUrl(string value, params string[] schemes)

文字列が、指定したスキーム（例: `"http"`、`"https"`）のどれかを持つ URL かどうかを判定します。スキームの大文字・小文字は区別しません。

- `schemes` が null の場合は `ArgumentNullException`。

### IsFile(string value)

文字列が、存在するファイルのパスかどうかを判定します。フォルダの場合や、存在しない場合は false です。

### IsDirectory(string value)

文字列が、存在するフォルダのパスかどうかを判定します。ファイルの場合や、存在しない場合は false です。

## 派生クラス向けのメンバー

| メンバー | 説明 |
| --- | --- |
| `protected static string Normalize(string value)` | 判定の前に、前後の空白と、前後を囲む二重引用符を取り除きます。null の場合は空文字列を返します |

## 使用例

```csharp
PathType type = PathTypeUtility.GetPathType("https://example.com/"); // PathType.Url
bool isUrl = PathTypeUtility.IsUrl("file:///C:/temp");              // false
bool isFile = PathTypeUtility.IsFile("\"C:\\Windows\\notepad.exe\""); // 二重引用符は取り除いて判定
bool isDir = PathTypeUtility.IsDirectory(@"C:\Windows");
```

## 継承して使う

インスタンスは作れませんが、継承してメソッドを追加できます。

```csharp
public class MyPathTypeUtility : PathTypeUtility
{
    protected MyPathTypeUtility()
    {
    }

    public static bool IsWebUrl(string value)
    {
        return IsUrl(value, "http", "https");
    }

    public static bool IsExcelFile(string value)
    {
        string text = Normalize(value);
        return IsFile(text) && text.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase);
    }
}
```

## PathType

`PathTypeUtility` の `GetPathType` で判定した文字列の種類を表す列挙型です。

### 値

| 値 | 数値 | 説明 |
| --- | --- | --- |
| `None` | 0 | URL・ファイル・フォルダのどれにも当たらない（存在しないパスや空文字列など） |
| `Url` | 1 | URL（http、https、ftp） |
| `File` | 2 | 存在するファイル |
| `Directory` | 3 | 存在するフォルダ |

### 使用例

```csharp
switch (PathTypeUtility.GetPathType(text))
{
    case PathType.Url:
        Process.Start(text);
        break;
    case PathType.File:
        OpenFile(text);
        break;
    case PathType.Directory:
        OpenFolder(text);
        break;
    default:
        MessageBox.Show("URL・ファイル・フォルダのどれでもありません。");
        break;
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 2.0.0 | 2026-12-18 | 仕様変更: 名前空間を `CSharpSamples` から `CommonUtil` に変更（型名・メンバーは変更なし）。`using CSharpSamples;` や `CSharpSamples.PathTypeUtility` のような完全修飾名で参照している箇所は、そのままではビルドエラーになるため `CommonUtil` に書き換える。 |
| 1.0.0 | 2026-12-17 | 更新履歴の記録を開始（この時点の内容を 1.0.0 とする）。 |
