# Guard

引数の検証を行い、条件を満たさない場合に例外を投げるメソッドを提供します。メソッドの先頭で引数を確認するために使います。

ソース: [Guard.cs](Guard.cs)

バージョン: 2.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

ライブラリ内の他のファイルは、ファイル単体で使えるように `Guard` を使わず、同じ動作の引数チェックをそれぞれのファイルに持っています。

## メソッド

すべて `public static` です。`paramName` には検証する引数の名前を渡します（例外の `ParamName` になります）。

| メソッド | 説明 | 例外 |
| --- | --- | --- |
| `NotNull(object value, string paramName)` | `value` が null でないことを確認します。 | null の場合は `ArgumentNullException` |
| `NotNullOrEmpty(string value, string paramName)` | 文字列が null でも空文字列でもないことを確認します。 | null の場合は `ArgumentNullException`、空文字列の場合は `ArgumentException` |
| `NotNullOrWhiteSpace(string value, string paramName)` | 文字列が null でも空白文字だけでもないことを確認します。 | null の場合は `ArgumentNullException`、空文字列または空白文字だけの場合は `ArgumentException` |
| `InRange(int value, int min, int max, string paramName)` | 値が `min` 以上 `max` 以下（両端を含む）にあることを確認します。 | 範囲外の場合は `ArgumentOutOfRangeException`（実際の値とメッセージ「min 以上 max 以下の値を指定してください。」を含む） |

## 使用例

```csharp
public void Save(string path, string text, int retryCount)
{
    Guard.NotNullOrEmpty(path, "path");
    Guard.NotNull(text, "text");
    Guard.InRange(retryCount, 0, 10, "retryCount");

    // 引数がすべて正しい場合だけここに来る
}
```

## 継承して使う

インスタンスは作れませんが、継承して検証メソッドを追加できます。派生クラスの中では基底クラスのメソッドをクラス名なしで呼べます。

```csharp
public class MyGuard : Guard
{
    protected MyGuard()
    {
    }

    public static void Positive(int value, string paramName)
    {
        InRange(value, 1, int.MaxValue, paramName);
    }
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 2.0.0 | 2026-12-18 | 仕様変更: 名前空間を `CSharpSamples` から `CommonUtil` に変更（型名・メンバーは変更なし）。`using CSharpSamples;` や `CSharpSamples.Guard` のような完全修飾名で参照している箇所は、そのままではビルドエラーになるため `CommonUtil` に書き換える。 |
| 1.0.0 | 2026-12-17 | 更新履歴の記録を開始（この時点の内容を 1.0.0 とする）。 |
