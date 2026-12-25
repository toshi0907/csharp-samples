# SingleInstance

名前付きの `Mutex` を使って、アプリの二重起動を判定します。同じファイルに、判定する範囲を表す [`SingleInstanceScope`](#singleinstancescope) 列挙型があります。

ソース: [SingleInstance.cs](SingleInstance.cs)

バージョン: 1.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## 使用例

```csharp
[STAThread]
private static void Main()
{
    using (var instance = new SingleInstance("MyCompany.MyApp"))
    {
        if (!instance.IsFirstInstance)
        {
            MessageBox.Show("既に起動しています。");
            return;
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
    }
}
```

PC 全体で 1 つだけにする場合は、範囲を指定します。

```csharp
using (var instance = new SingleInstance("MyCompany.MyApp", SingleInstanceScope.Machine))
```

## 動作

- インスタンスを作成した時点で判定します。待機はしません。
- 同じ名前の `Mutex` が無ければ作成し、最初に起動したものとします。既にあれば二重起動とします。
- 最初に起動したプロセスが破棄するか終了すると、次のプロセスが起動できるようになります。異常終了や強制終了の場合も、Windows が `Mutex` を閉じるので、そのまま起動できます。
- `Mutex` の所有権は使わず、存在するかどうかだけで判定します。そのため、`AbandonedMutexException` は発生せず、作成したスレッドと別のスレッドから破棄してもかまいません。同じプロセスの中で 2 つ作成した場合も、2 つ目は二重起動になります。
- 起動済みのウィンドウをアクティブにする機能はありません。

## 注意点

- アプリの終了まで破棄しないでください。`using` で囲むか、フィールドに保持します。変数に入れただけでどこからも使わないと、ガベージ コレクションで `Mutex` が閉じられ、二重起動を判定できなくなることがあります。
- 名前は、ほかのアプリと重ならないもの（会社名とアプリ名を組み合わせるなど）にしてください。大文字と小文字は区別します。
- アプリを再起動する場合は、新しいプロセスを起動する前に破棄してください。
- 範囲が違うと、同じ名前でも別のものとして判定します。

## コンストラクター

| コンストラクター | 説明 |
| --- | --- |
| `SingleInstance(string name)` | ログオン中のセッション内（`SingleInstanceScope.Session`）で判定します |
| `SingleInstance(string name, SingleInstanceScope scope)` | 範囲を指定して判定します |

| 例外 | 条件 |
| --- | --- |
| `ArgumentNullException` | `name` が null |
| `ArgumentException` | `name` が空文字列、`\` を含む、長すぎる（範囲を表す接頭辞の `Local\`・`Global\` を含めて 260 文字を超える） |
| `ArgumentOutOfRangeException` | `scope` が定義されていない値 |
| `WaitHandleCannotBeOpenedException` | 同じ名前が、イベントなど `Mutex` 以外の同期オブジェクトに使われている |

別のユーザーが作成した `Mutex` を開く権限が無い場合は、例外を投げずに二重起動とします。

## プロパティ・メソッド

| メンバー | 説明 |
| --- | --- |
| `bool IsFirstInstance` | 最初に起動した場合は true、二重起動の場合は false。作成した時点の結果で、破棄した後も変わりません |
| `string Name` | コンストラクターで指定した名前 |
| `SingleInstanceScope Scope` | 判定する範囲 |
| `void Dispose()` | 破棄して、次のプロセスが起動できるようにします。2 回以上呼んでもかまいません。二重起動と判定された側を破棄しても、最初に起動した側には影響しません |

## SingleInstanceScope

| 値 | 説明 |
| --- | --- |
| `Session` | ログオン中のセッション内（`Local\`）。別のユーザーや、リモート デスクトップの別のセッションでは、それぞれ起動できます |
| `Machine` | PC 全体（`Global\`）。すべてのユーザー・セッションで 1 つだけになります |

## 派生クラス向けのメンバー

| メンバー | 説明 |
| --- | --- |
| `protected virtual void Dispose(bool disposing)` | `Mutex` を解放します。override した場合は最後に `base.Dispose(disposing)` を呼びます |
| `protected bool IsDisposed` | 破棄済みかどうか |
| `protected void ThrowIfDisposed()` | 破棄済みの場合に `ObjectDisposedException` を投げます |
| `protected static string GetMutexName(string name, SingleInstanceScope scope)` | 範囲を表す接頭辞を付けた `Mutex` の名前を返します。引数が正しくない場合の例外はコンストラクターと同じです（長さは確認しません） |
| `protected static Mutex TryCreateMutex(string mutexName)` | `Mutex` を作成します。既に存在する場合は null を返します。`mutexName` が null の場合は `ArgumentNullException`、空文字列や長すぎる場合は `ArgumentException` |

## 継承して使う

```csharp
// 実行ファイルの名前で判定する
public class MyAppInstance : SingleInstance
{
    public MyAppInstance()
        : base(Path.GetFileName(Application.ExecutablePath).ToLowerInvariant())
    {
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            // 終了時の処理を追加する
        }

        base.Dispose(disposing);
    }
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 1.0.0 | 2026-12-25 | 新規作成。 |
