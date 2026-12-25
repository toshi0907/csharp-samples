# RetryUtility

失敗した（例外が発生した）処理を、回数と間隔を指定して再試行するメソッドを提供します。他のプロセスが使用中のファイルへのアクセスや、COM の呼び出しなど、少し待てば成功することがある処理に使います。

ソース: [RetryUtility.cs](RetryUtility.cs)

バージョン: 1.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## 動作

- 処理が成功したら、それ以上は実行せずに戻ります。
- 再試行の対象の例外が発生した場合は、`retryInterval` ミリ秒待ってから、最大 `retryCount` 回まで再試行します（最初の 1 回を含めると最大 `retryCount + 1` 回）。
- 再試行しても失敗した場合は、最後に発生した例外を、発生した場所のスタックトレースを保ったまま投げます。それより前の例外は残りません。
- 対象外の例外が発生した場合は、再試行せずにそのまま投げます（再試行の途中で発生した場合も同じです）。
- 失敗とみなすのは例外だけです。戻り値が null や false でも成功として扱います。

## 注意点

- 再試行を待つ間は、呼び出し元のスレッドが止まります。UI スレッドから呼び出すと、その間は画面が固まります。
- 処理は最初からやり直すので、途中まで実行した状態でもう一度実行しても問題のない処理を渡してください。
- 非同期の処理（`async` のラムダ式や、`Task` を返す処理）には対応していません。`Task` を受け取った時点で成功とみなすため、その後の失敗は再試行しません。
- 戻り値のあるメソッドは、メソッド名をそのまま渡すとオーバーロードを決められずにビルドエラーになることがあります。ラムダ式（`() => Load()`）で渡してください。

## メソッド

すべて `public static` です。

| メソッド | 再試行の対象 |
| --- | --- |
| `Execute(Action action, int retryCount, int retryInterval)`<br>`Execute<T>(Func<T> func, int retryCount, int retryInterval)` | すべての例外 |
| `Execute(Action action, int retryCount, int retryInterval, params Type[] exceptionTypes)`<br>`Execute<T>(Func<T> func, int retryCount, int retryInterval, params Type[] exceptionTypes)` | `exceptionTypes` のいずれかの型の例外（派生型を含む） |
| `Execute(Action action, int retryCount, int retryInterval, Func<Exception, bool> shouldRetry)`<br>`Execute<T>(Func<T> func, int retryCount, int retryInterval, Func<Exception, bool> shouldRetry)` | `shouldRetry` が true を返した例外 |

`Action` を渡すメソッドに戻り値はありません。`Func<T>` を渡すメソッドは、成功した処理の結果を返します。

### 引数

| 引数 | 説明 |
| --- | --- |
| `action` / `func` | 実行する処理。null の場合は `ArgumentNullException` |
| `retryCount` | 再試行する回数（最初の 1 回は含まない）。0 の場合は再試行しません。負の値の場合は `ArgumentOutOfRangeException` |
| `retryInterval` | 再試行する間隔（ミリ秒）。0 の場合は待たずに再試行します。負の値の場合は `ArgumentOutOfRangeException` |
| `exceptionTypes` | 再試行の対象にする例外の型。null か、null を含む場合は `ArgumentNullException`、空の配列か、`Exception` の派生型でない型（`Exception` は指定可）を含む場合は `ArgumentException` |
| `shouldRetry` | 発生した例外を受け取り、再試行の対象にする場合は true を返す処理。再試行の回数が残っているときだけ呼び出します。この処理で発生した例外は、元の例外の代わりにそのまま投げられます。null の場合は `ArgumentNullException` |

引数が正しくない場合は、処理を 1 回も実行せずに例外を投げます。

## 派生クラス向けのメンバー

| メンバー | 説明 |
| --- | --- |
| `protected RetryUtility()` | 派生クラスから呼び出されるコンストラクター（静的メソッドだけのクラスなので、インスタンスは作りません） |
| `protected static bool IsInstanceOfAny(Exception exception, params Type[] exceptionTypes)` | 例外が、指定した型のいずれか（派生型を含む）かどうかを返す。`exception` が null の場合は `ArgumentNullException`。`exceptionTypes` の扱いは `Execute` と同じ |

## 使用例

```csharp
// 失敗したら 100 ミリ秒おきに最大 5 回まで再試行する（すべての例外が対象）
RetryUtility.Execute(() => File.Delete(path), 5, 100);

// 結果を受け取る。使用中のファイルなど、IOException のときだけ再試行する
string text = RetryUtility.Execute(() => File.ReadAllText(path), 5, 100, typeof(IOException));

// 複数の型を指定する
RetryUtility.Execute(() => File.Copy(source, destination, true), 5, 100, typeof(IOException), typeof(UnauthorizedAccessException));

// 条件で指定する。ファイルが無い場合は待っても無駄なので再試行しない
RetryUtility.Execute(() => File.Move(source, destination), 5, 100, ex => ex is IOException && !(ex is FileNotFoundException));

// COM の呼び出しが相手の都合で拒否された場合（RPC_E_CALL_REJECTED）だけ再試行する
const int CallRejected = unchecked((int)0x80010001);
RetryUtility.Execute(() => workbook.Save(), 10, 200, ex => ex is COMException && ((COMException)ex).ErrorCode == CallRejected);
```

## 継承して使う

インスタンスは作れませんが、継承してメソッドを追加できます。

```csharp
public class MyRetryUtility : RetryUtility
{
    protected MyRetryUtility()
    {
    }

    // ファイルへのアクセス用に、回数・間隔・対象の例外を決めておく
    public static T ExecuteFileAccess<T>(Func<T> func)
    {
        return Execute(func, 10, 100, IsFileError);
    }

    protected static bool IsFileError(Exception exception)
    {
        return IsInstanceOfAny(exception, typeof(IOException), typeof(UnauthorizedAccessException));
    }
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 1.0.0 | 2026-12-25 | 新規作成。 |
