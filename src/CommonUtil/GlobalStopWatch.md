# GlobalStopWatch

ID（文字列）ごとに `System.Diagnostics.Stopwatch` を管理して、経過時間を計測します。ストップウォッチはクラス内の静的な辞書に保持されるので、インスタンスを受け渡さなくても、プログラムのどこからでも同じ ID で同じストップウォッチを操作できます。処理時間の簡易的な計測（ログ出力）に使います。

ソース: [GlobalStopWatch.cs](GlobalStopWatch.cs)

バージョン: 1.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## 動作の前提

- ID は大文字・小文字を区別して比較します（`Dictionary<string, Stopwatch>` の既定の比較）。空文字列も 1 つの ID として使えます。
- **未登録の ID を指定すると、どのメソッドでもその場でストップウォッチを作成して計測を開始し、登録します。** たとえば未登録の ID で `Stop` を呼ぶと、作成・開始した直後に停止するため経過時間はほぼ 0 になります。`Elapsed`・`ElapsedMilliseconds`・`ConsoleWriteElapsedMs` を未登録の ID で呼んだ場合も、その時点から計測が始まります。
- 登録したストップウォッチは削除しません（プロセスが終わるまで保持します）。
- ID が null の場合は、どのメソッドも `ArgumentNullException`（パラメーター名 `strID`）を投げます。
- スレッドセーフです。辞書への登録とストップウォッチの操作は 1 つのロックで排他するので、複数のスレッドから同時に呼び出せます。

## メソッド

すべて `public static` です。

### Start(string strID)

`strID` のストップウォッチの計測を開始します。停止中なら、それまでの経過時間に加算する形で再開します（`Stopwatch.Start` と同じ）。計測中なら何もしません。

### Stop(string strID)

`strID` のストップウォッチの計測を停止します。経過時間は保持されます。停止中なら何もしません。

### Reset(string strID)

`strID` のストップウォッチを停止し、経過時間を 0 にします。

### Restart(string strID)

`strID` のストップウォッチの経過時間を 0 にして、計測を開始します。

### Elapsed(string strID)

`strID` のストップウォッチの経過時間を `TimeSpan` で返します。

### ElapsedMilliseconds(string strID)

`strID` のストップウォッチの経過時間をミリ秒（`long`）で返します。

### ConsoleWriteElapsedMs(string strID, string strAdditionalInfo = "")

`strID` のストップウォッチの経過時間（ミリ秒）を、`Console.WriteLine` で次の形式で出力します。

```text
GSW[ID] 経過ミリ秒ms 追加情報
```

- `strAdditionalInfo` を省略した場合は空文字列です（末尾に空白が 1 つ付きます）。null の場合も空文字列と同じように出力します。
- 経過時間の取得だけをロックし、コンソールへの出力はロックの外で行います。

## 派生クラス向けのメンバー

| メンバー | 説明 |
| --- | --- |
| `protected GlobalStopWatch()` | 派生クラスから呼び出されるコンストラクター（静的メソッドだけのクラスなので、インスタンスは作りません） |
| `protected static object SyncRoot` | ストップウォッチの操作を排他するためのロック オブジェクト |
| `protected static Stopwatch GetStopwatch(string strID)` | `strID` のストップウォッチを返す。未登録の場合は作成して計測を開始し、登録する。`strID` が null の場合は `ArgumentNullException` |

`GetStopwatch` で取得した `Stopwatch` は、それ自体はスレッドセーフではありません。派生クラスで操作する場合は `lock (SyncRoot)` の中で行ってください。

## 使用例

```csharp
GlobalStopWatch.Start("load");
LoadData();
GlobalStopWatch.ConsoleWriteElapsedMs("load", "読み込み完了"); // GSW[load] 123ms 読み込み完了

GlobalStopWatch.Restart("load");
LoadData();
GlobalStopWatch.Stop("load");
long ms = GlobalStopWatch.ElapsedMilliseconds("load");
TimeSpan elapsed = GlobalStopWatch.Elapsed("load");

// 未登録の ID は最初に呼んだ時点から計測が始まる
GlobalStopWatch.ConsoleWriteElapsedMs("total"); // GSW[total] 0ms
```

## 継承して使う

```csharp
// using System.Diagnostics; が必要
public class MyGlobalStopWatch : GlobalStopWatch
{
    protected MyGlobalStopWatch()
    {
    }

    // 経過時間を取得してから経過時間を 0 にして計測を開始する（ラップ タイム）
    public static TimeSpan Lap(string strID)
    {
        lock (SyncRoot)
        {
            Stopwatch sw = GetStopwatch(strID);
            TimeSpan elapsed = sw.Elapsed;
            sw.Restart();
            return elapsed;
        }
    }
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 1.0.0 | 2026-12-18 | 新規作成。 |
