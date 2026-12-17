# StringUtility

文字列を扱うメソッドを提供します。先頭・末尾の切り出し、省略記号付きの切り詰め、行分割などを、null や短い文字列でも例外を出さずに扱えます。

ソース: [StringUtility.cs](StringUtility.cs)

バージョン: 2.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## メソッド

すべて `public static` です。

### Left(string value, int length)

文字列の先頭から `length` 文字を取り出します。

- `value` が null の場合は null、`length` 文字以下の場合はそのまま返します。
- `length` が負の場合は `ArgumentOutOfRangeException`。

### Right(string value, int length)

文字列の末尾から `length` 文字を取り出します。null や短い文字列の扱いと例外は `Left` と同じです。

### Truncate(string value, int maxLength, string ellipsis)

文字列が `maxLength` 文字を超える場合に切り詰め、末尾に `ellipsis`（省略記号）を付けます。結果は省略記号を含めて `maxLength` 文字以内です。

- `value` が null の場合は null、`maxLength` 文字以下の場合はそのまま返します。
- `ellipsis` が null の場合は `ArgumentNullException`。
- `maxLength` が `ellipsis` の長さより小さい場合は `ArgumentOutOfRangeException`。

### Truncate(string value, int maxLength)

省略記号を「…」にした `Truncate` です。`maxLength` は 1 以上を指定します。

### SplitLines(string value)

文字列を行に分割します。改行コードは CR LF、CR、LF のいずれにも対応します。`value` が null または空文字列の場合は空の配列を返します。

### DefaultIfEmpty(string value, string defaultValue)

`value` が null または空文字列の場合は `defaultValue` を、それ以外は `value` を返します。

## 使用例

```csharp
string left = StringUtility.Left("ABCDE", 3);               // "ABC"
string right = StringUtility.Right("ABCDE", 2);             // "DE"
string shortText = StringUtility.Truncate("ABCDEFG", 5);    // "ABCD…"
string dots = StringUtility.Truncate("ABCDEFG", 5, "...");  // "AB..."
string[] lines = StringUtility.SplitLines("1行目\r\n2行目\n3行目"); // { "1行目", "2行目", "3行目" }
string name = StringUtility.DefaultIfEmpty(input, "(未入力)");
```

## 継承して使う

インスタンスは作れませんが、継承してメソッドを追加できます。

```csharp
public class MyStringUtility : StringUtility
{
    protected MyStringUtility()
    {
    }

    public static string LeftOrEmpty(string value, int length)
    {
        return DefaultIfEmpty(Left(value, length), string.Empty);
    }
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 2.0.0 | 2026-12-18 | 仕様変更: 名前空間を `CSharpSamples` から `CommonUtil` に変更（型名・メンバーは変更なし）。`using CSharpSamples;` や `CSharpSamples.StringUtility` のような完全修飾名で参照している箇所は、そのままではビルドエラーになるため `CommonUtil` に書き換える。 |
| 1.0.0 | 2026-12-17 | 更新履歴の記録を開始（この時点の内容を 1.0.0 とする）。 |
