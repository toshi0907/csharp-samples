# CsvUtility

CSV（RFC 4180 形式）の 1 行を項目に分割したり、項目から 1 行を組み立てたりするメソッドを提供します。

ソース: [CsvUtility.cs](CsvUtility.cs)

バージョン: 2.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## 対応範囲

- ダブルクォートで囲まれた項目と、その中の `""`（ダブルクォート 1 文字を表す）に対応します。
- 1 行ずつ扱うため、項目の中の改行（複数行にまたがる項目）には `ParseLine` は対応しません。`FormatLine` は改行を含む項目もダブルクォートで囲んで出力します。

## メソッド

すべて `public static` です。

### ParseLine(string line)

CSV の 1 行を項目の配列に分割します。空の行は空文字列 1 つの配列になります。

- `line` が null の場合は `ArgumentNullException`。
- ダブルクォートが閉じられていない場合は `FormatException`。

### FormatLine(IEnumerable&lt;string&gt; fields)

項目をカンマでつないで CSV の 1 行を作ります（末尾の改行は含みません）。各項目は `Escape` で変換し、null の項目は空文字列として扱います。

- `fields` が null の場合は `ArgumentNullException`。

### Escape(string field)

項目をカンマ・ダブルクォート・改行（CR、LF）を含む場合だけダブルクォートで囲み、中のダブルクォートを `""` にします。null または空文字列の場合は空文字列を返します。

## 使用例

```csharp
string[] fields = CsvUtility.ParseLine("1,\"山田, 太郎\",\"He said \"\"Hi\"\"\"");
// { "1", "山田, 太郎", "He said \"Hi\"" }

string line = CsvUtility.FormatLine(new[] { "1", "山田, 太郎", null });
// "1,\"山田, 太郎\","

string escaped = CsvUtility.Escape("A\"B"); // "\"A\"\"B\""
```

## 継承して使う

インスタンスは作れませんが、継承してメソッドを追加できます。

```csharp
public class MyCsvUtility : CsvUtility
{
    protected MyCsvUtility()
    {
    }

    public static string FormatValues(params object[] values)
    {
        var fields = new List<string>();
        foreach (object value in values)
        {
            fields.Add(value == null ? null : value.ToString());
        }

        return FormatLine(fields);
    }
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 2.0.0 | 2026-12-18 | 仕様変更: 名前空間を `CSharpSamples` から `CommonUtil` に変更（型名・メンバーは変更なし）。`using CSharpSamples;` や `CSharpSamples.CsvUtility` のような完全修飾名で参照している箇所は、そのままではビルドエラーになるため `CommonUtil` に書き換える。 |
| 1.0.0 | 2026-12-17 | 更新履歴の記録を開始（この時点の内容を 1.0.0 とする）。 |
