# DateTimeUtility

日付と時刻を扱うメソッドを提供します。月初・月末の取得、Unix 時間との変換、満年齢の計算、現在時刻の文字列の取得ができます。.NET Framework 4.5 には無い `DateTimeOffset.ToUnixTimeSeconds` 相当の処理も含みます。

ソース: [DateTimeUtility.cs](DateTimeUtility.cs)

バージョン: 2.1.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## メソッド

すべて `public static` です。

### StartOfMonth(DateTime value)

`value` の月の初日（時刻は 0 時）を返します。`Kind` は `value` と同じです。

### EndOfMonth(DateTime value)

`value` の月の末日（時刻は 0 時）を返します。うるう年の 2 月にも対応します。`Kind` は `value` と同じです。

### ToUnixTimeSeconds(DateTime value)

日時を Unix 時間（1970-01-01 00:00:00 UTC からの秒数）に変換します。

- `Kind` が `Utc` 以外の値はローカル時刻として UTC に変換してから計算します（`Unspecified` もローカル時刻として扱います）。
- 1 秒未満は切り捨てます（1970 年より前の日時は小さい方向に切り捨てます）。

### FromUnixTimeSeconds(long seconds)

Unix 時間（秒）を `Kind` が `Utc` の日時に変換します。

### GetAge(DateTime birthDate, DateTime today)

誕生日 `birthDate` と基準日 `today` から満年齢を求めます。時刻は無視します。2 月 29 日生まれの人は、うるう年以外では 3 月 1 日に年齢が増えます。

- `today` が `birthDate` より前の場合は `ArgumentOutOfRangeException`。

### GetNowDateTimeString()

現在時刻（ローカル時刻）の時・分・秒・ミリ秒を、`"{0,2}:{1,2} {2,2}.{3,-3}sec"` の書式の文字列で返します。日付は含みません。ログの先頭に付ける場合などに使います。

- 桁が足りない場合は 0 ではなく空白で埋めます（時・分・秒は 2 桁の右寄せ、ミリ秒は 3 桁の左寄せ）。例えば 9 時 5 分 3 秒 7 ミリ秒は `" 9: 5  3.7  sec"` です。
- ミリ秒は小数ではなく、値をそのまま書きます（`3.7  ` は 3.7 秒ではなく 3 秒 7 ミリ秒）。

## 派生クラス向けのメンバー

| メンバー | 説明 |
| --- | --- |
| `protected static readonly DateTime UnixEpoch` | Unix 時間の基準日時（1970-01-01 00:00:00 UTC） |
| `protected static string FormatTime(DateTime value)` | 日時の時刻部分を `GetNowDateTimeString` と同じ書式の文字列にします |

## 使用例

```csharp
var today = new DateTime(2024, 2, 15);
DateTime start = DateTimeUtility.StartOfMonth(today); // 2024/02/01 0:00
DateTime end = DateTimeUtility.EndOfMonth(today);     // 2024/02/29 0:00

long unix = DateTimeUtility.ToUnixTimeSeconds(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)); // 1704067200
DateTime utc = DateTimeUtility.FromUnixTimeSeconds(unix);

int age = DateTimeUtility.GetAge(new DateTime(1990, 4, 1), DateTime.Today);

Console.WriteLine(DateTimeUtility.GetNowDateTimeString() + " 処理を開始"); // 13:45  7.123sec 処理を開始
```

## 継承して使う

```csharp
public class MyDateTimeUtility : DateTimeUtility
{
    protected MyDateTimeUtility()
    {
    }

    public static long ToUnixTimeMilliseconds(DateTime value)
    {
        DateTime utc = value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime();
        return (utc.Ticks - UnixEpoch.Ticks) / TimeSpan.TicksPerMillisecond;
    }
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 2.1.0 | 2026-12-23 | `GetNowDateTimeString()` と、派生クラス向けの `FormatTime(DateTime value)` を追加。 |
| 2.0.0 | 2026-12-18 | 仕様変更: 名前空間を `CSharpSamples` から `CommonUtil` に変更（型名・メンバーは変更なし）。`using CSharpSamples;` や `CSharpSamples.DateTimeUtility` のような完全修飾名で参照している箇所は、そのままではビルドエラーになるため `CommonUtil` に書き換える。 |
| 1.0.0 | 2026-12-17 | 更新履歴の記録を開始（この時点の内容を 1.0.0 とする）。 |
