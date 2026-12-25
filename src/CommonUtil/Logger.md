# Logger

ログを日付別のファイルに出力します。ログレベルによる絞り込み、例外の内容の出力、古いログファイルの削除ができます。

ソース: [Logger.cs](Logger.cs)

バージョン: 1.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

このファイルには次の型があります。

| 型 | 内容 |
| --- | --- |
| [`Logger`](#logger-クラス) | ログの出力と古いログファイルの削除 |
| [`LogLevel`](#loglevel) | ログのレベル |
| [`LogErrorEventArgs`](#logerroreventargs) | 書き込みや削除に失敗した内容 |

## 出力の形式

ファイル名は `<名前>_yyyyMMdd.log`（例: `app_20261225.log`）、1 件の形式は `yyyy-MM-dd HH:mm:ss.fff [レベル] メッセージ` です。例外を渡した場合は、次の行から例外の `ToString()` の内容（型、メッセージ、スタックトレース、内部例外）を出力します。

```text
2026-12-25 09:30:00.123 [INFO] 起動しました
2026-12-25 09:30:05.456 [ERROR] 保存に失敗しました
System.IO.IOException: ディスクに十分な空き領域がありません。
   場所 ...
```

- 日時はコンピューターのローカル時刻です。カルチャの設定（和暦など）の影響は受けません。
- 文字コードは BOM なしの UTF-8 です。既にあるファイルには追記します。
- 日付が変わると、次のログから新しい日付のファイルに出力します。
- メッセージに改行が含まれる場合は、そのまま改行して出力します（2 行目以降に日時とレベルは付きません）。

## 動作と注意点

- 書き込みのたびにファイルを開いて閉じるので、`Logger` を破棄する必要はありません。書き込みは呼び出したスレッドで行い、終わるまで戻りません。
- フォルダが無い場合は、最初の書き込みのときに作成します。
- 複数のスレッドから同時に使えます。同じプロセスの中なら、同じファイルに出力する `Logger` が複数あっても、行が欠けたり混ざったりしません。
- **複数のプロセスから同じファイルへの書き込みには対応していません。** 同時に書き込むと、後から書き込もうとした側が失敗して `ErrorOccurred` が発生し、そのログは出力されません。プロセスごとに名前かフォルダを分けてください。
- 書き込みに失敗しても例外は投げず、`ErrorOccurred` イベントで通知します。失敗したログは再試行しません。イベントを登録していない場合は、失敗しても分かりません。
- 他のアプリがログファイルを開いている間は、開き方によっては書き込みに失敗します（書き込みの共有を許可して開くアプリなら問題ありません。`FileUtility.ReadAllTextShared` もこの開き方です）。
- 引数が正しくない場合（定義されていないレベルなど）は、`ErrorOccurred` ではなく例外を投げます。

## Logger クラス

### コンストラクター

| コンストラクター | 説明 |
| --- | --- |
| `Logger(string directoryPath, string name)` | すべてのレベルを出力するインスタンスを作成します |
| `Logger(string directoryPath, string name, LogLevel minimumLevel)` | `minimumLevel` 以上のレベルだけを出力するインスタンスを作成します |

| 引数 | 説明 |
| --- | --- |
| `directoryPath` | ログファイルを置くフォルダ。相対パスは、作成した時点のカレント ディレクトリを基準に絶対パスにします。null の場合は `ArgumentNullException`、空文字列の場合は `ArgumentException`。パスとして正しくない場合は `Path.GetFullPath` の例外をそのまま投げます |
| `name` | ファイル名の先頭に付ける名前。null の場合は `ArgumentNullException`、空文字列かファイル名に使えない文字を含む場合は `ArgumentException` |
| `minimumLevel` | 出力する最低のレベル。定義されていない値の場合は `ArgumentOutOfRangeException` |

### プロパティとイベント

| メンバー | 説明 |
| --- | --- |
| `string DirectoryPath { get; }` | ログファイルを置くフォルダの絶対パス |
| `string Name { get; }` | ファイル名の先頭に付ける名前 |
| `LogLevel MinimumLevel { get; set; }` | 出力する最低のレベル。途中で変更できます。定義されていない値を設定すると `ArgumentOutOfRangeException` |
| `event EventHandler<LogErrorEventArgs> ErrorOccurred` | ログの書き込みや、古いログファイルの削除に失敗したときに発生します |

`ErrorOccurred` は、失敗したメソッドを呼び出したスレッドで発生します。登録した処理で発生した例外は、そのメソッドの呼び出し元に伝わります。登録した処理の中で同じ `Logger` に書き込むと、失敗が続く場合に無限に繰り返すので避けてください。

### メソッド

| メソッド | 説明 |
| --- | --- |
| `void Debug(string message)`<br>`void Info(string message)`<br>`void Warn(string message)`<br>`void Error(string message)` | 各レベルのログを出力します |
| `void Warn(string message, Exception exception)`<br>`void Error(string message, Exception exception)` | 例外の内容を付けて出力します |
| `void Write(LogLevel level, string message)`<br>`void Write(LogLevel level, string message, Exception exception)` | 指定したレベルのログを出力します。`level` が定義されていない値の場合は `ArgumentOutOfRangeException` |
| `string GetFilePath(DateTime date)` | 指定した日付のログファイルの絶対パスを返します。ファイルがあるかどうかは確認しません |
| `int DeleteOldFiles(int retentionDays)` | 保存日数を過ぎたログファイルを削除し、削除した数を返します |

`MinimumLevel` 未満のレベルのログは出力しません（ファイルも作成しません）。`message` が null の場合は空文字列として、`exception` が null の場合はメッセージだけを出力します。

### 古いログファイルの削除

`DeleteOldFiles` は自動では実行されません。起動時などに呼び出してください。

- 今日のファイルと、今日より前の `retentionDays` 日分のファイルを残します（例: 12 月 25 日に 7 を指定すると、12 月 18 日以降を残し、12 月 17 日以前を削除します）。0 の場合は今日のファイルだけを残します。負の値の場合は `ArgumentOutOfRangeException`。
- 日付は、ファイルの更新日時ではなくファイル名で判定します。未来の日付のファイルは削除しません。
- 対象は、`DirectoryPath` の直下にある、ファイル名が `<Name>_yyyyMMdd.log` と完全に一致する（大文字・小文字は区別しない）ファイルだけです。他の名前の `Logger` のファイル、日付として正しくない名前のファイル、サブフォルダの中のファイルは削除しません。
- フォルダが無い場合は 0 を返します。
- 使用中などで削除できないファイルは、`ErrorOccurred` で通知して残し、次のファイルに進みます。

### 派生クラス向けのメンバー

| メンバー | 説明 |
| --- | --- |
| `protected const string FileExtension` | ログファイルの拡張子（`.log`） |
| `protected const string FileDateFormat` | ファイル名の日付の書式（`yyyyMMdd`） |
| `protected virtual DateTime GetNow()` | ログの日時と、`DeleteOldFiles` の「今日」に使う日時を返します |
| `protected virtual string FormatEntry(DateTime time, LogLevel level, string message, Exception exception)` | ログ 1 件分の文字列（末尾の改行を含む）を作成します |
| `protected virtual void AppendText(string path, string text)` | ファイルの末尾に書き込みます。フォルダが無い場合は作成します |
| `protected virtual bool TryGetFileDate(string path, out DateTime date)` | パスがこの `Logger` のログファイルならファイル名の日付を取得して true を返します。`path` が null の場合は `ArgumentNullException` |
| `protected virtual void OnErrorOccurred(LogErrorEventArgs e)` | `ErrorOccurred` を発生させます |

- `GetNow`・`GetFilePath`・`FormatEntry`・`AppendText` は、書き込み中はすべての `Logger` で共有するロックの中で呼び出します。時間のかかる処理や、他のスレッドを待つ処理は書かないでください。投げた例外は `ErrorOccurred` で通知します。
- `GetFilePath` を `override` してファイル名の形式を変える場合は、`DeleteOldFiles` の対象も揃うように `TryGetFileDate` も `override` してください。

## LogLevel

値の大きいものほど重大です。

| 値 | 出力 | 説明 |
| --- | --- | --- |
| `Debug`（0） | `[DEBUG]` | 開発時の調査に使う詳細な情報 |
| `Info`（1） | `[INFO]` | 通常の動作の記録 |
| `Warn`（2） | `[WARN]` | 処理は続けられるが注意が必要な状態 |
| `Error`（3） | `[ERROR]` | 処理の失敗 |

## LogErrorEventArgs

| プロパティ | 説明 |
| --- | --- |
| `Exception Exception { get; }` | 失敗の原因の例外 |
| `string FilePath { get; }` | 対象のファイルのパス。削除するファイルの一覧を取得できなかった場合はフォルダのパス。パスを決める前に失敗した場合は null |
| `string Text { get; }` | 書き込めなかった文字列（日時とレベル、末尾の改行を含む）。文字列を作る前に失敗した場合と、削除に失敗した場合は null |

コンストラクターは `LogErrorEventArgs(Exception exception, string filePath, string text)` です。`exception` が null の場合は `ArgumentNullException` を投げます。

## 使用例

```csharp
// 実行ファイルのフォルダの logs に app_yyyyMMdd.log を出力する（Info 以上）
string directory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
var logger = new Logger(directory, "app", LogLevel.Info);

// 書き込みに失敗したときの処理（任意）
logger.ErrorOccurred += (sender, e) => Console.Error.WriteLine("{0}: {1}", e.FilePath, e.Exception.Message);

// 30 日を過ぎたログを削除する
logger.DeleteOldFiles(30);

logger.Info("起動しました");
logger.Debug("出力されません");

try
{
    File.Copy(source, destination);
}
catch (IOException ex)
{
    logger.Error("コピーに失敗しました", ex);
}
```

## 継承して使う

```csharp
// スレッド ID を付けて出力する
public class ThreadLogger : Logger
{
    public ThreadLogger(string directoryPath, string name)
        : base(directoryPath, name)
    {
    }

    protected override string FormatEntry(DateTime time, LogLevel level, string message, Exception exception)
    {
        return base.FormatEntry(time, level, "(" + Thread.CurrentThread.ManagedThreadId + ") " + message, exception);
    }
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 1.0.0 | 2026-12-25 | 新規作成。 |
