# ProcessUtility

フォルダ・ファイル・URL を、エクスプローラーや既定のアプリ、VSCode で開くメソッドと、コマンドを実行して標準出力・標準エラー・終了コードを取得するメソッド（`Run`）を提供します。

同じファイルに、`Run` の結果を表す [`ProcessRunResult`](#processrunresult) クラスがあります。

ソース: [ProcessUtility.cs](ProcessUtility.cs)

バージョン: 1.1.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## 共通の動作

- `Open～` のメソッドは、起動したプロセスの終了を待たずに戻ります。`Run` は終了を待ちます。
- 起動に失敗した場合は、`Process.Start` の例外（実行ファイルが無い、関連付けられたアプリが無い場合の `Win32Exception` など）をそのまま投げます。メッセージ ボックスは表示しないので、必要なら呼び出し側で表示します（使用例を参照）。

## メソッド

すべて `public static` です。

### OpenDirByExplorer(string path)

`path` がフォルダならそのフォルダを、ファイルならファイルのあるフォルダを、エクスプローラー（Windows フォルダの `EXPLORER.EXE`）で開きます。相対パスはカレント ディレクトリを基準にします。

- `path` が null・空文字列の場合や、フォルダもファイルも存在しない場合は何もしません。

### OpenFileWithCopy(string path, string copyDirPath)

ファイルを `copyDirPath` のフォルダへ同じ名前でコピーし、コピー先のファイルを既定のアプリで開きます。元のファイルをロックしたり書き換えたりせずに中身を見たいときに使います。

- コピー先に同じ名前のファイルがある場合は**上書き**します。コピーしたファイルは削除しません。
- 元のファイルが読み取り専用・隠しファイル・システム ファイルでも、コピー先のファイルのこれらの属性は外します（次に開くときに上書きできるようにするため）。
- `path` が null・空文字列の場合や、ファイルが存在しない場合は何もしません。
- `copyDirPath` が null の場合は `ArgumentNullException`、空文字列の場合は `ArgumentException`（`path` が空の場合も同じです）。
- コピー先のフォルダは作りません。フォルダが無い場合は `DirectoryNotFoundException` です。
- コピーに失敗した場合は `File.Copy` の例外をそのまま投げ、ファイルは開きません。前にコピーしたファイルをアプリが開いたままの場合や、`copyDirPath` が元のファイルのあるフォルダの場合は `IOException`、コピー先に同じ名前の読み取り専用ファイル・隠しファイル・システム ファイルが既にある場合は `UnauthorizedAccessException` です。

### OpenWebUrl(string url)

`url` が絶対 URL として正しい形式（`Uri.IsWellFormedUriString(url, UriKind.Absolute)`）の場合だけ、既定のアプリ（ブラウザーなど）で開きます。

- null・空文字列・相対 URL・エスケープされていない空白を含む URL など、正しい形式でない場合は何もしません。
- スキームは http・https に限定していません。`mailto:` や `file:///` の URL も開き、`file:///C:/Tools/app.exe` のように実行ファイルを指す URL ではそのプログラムが起動することがあります。信頼できない文字列を渡す場合は、呼び出し側でスキームを確認してください。

### OpenInVsCode(string workspaceFile, string vsCodeExePath)

VSCode の実行ファイル `vsCodeExePath` を、引数 `--no-sandbox "<workspaceFile>"` で起動します（`UseShellExecute` は false）。

- `--no-sandbox` を付けるので、VSCode のサンドボックス（画面の表示処理などを隔離する保護）は無効になります。信頼できないワークスペースを開く用途には使わないでください。
- `workspaceFile` は存在するかどうかを確認せず、そのまま渡します。
- `vsCodeExePath` には `Code.exe` のパスを指定します。ファイル名だけを指定すると、`PATH` のフォルダより先にカレント ディレクトリなどから探され、別の `Code.exe` が起動するおそれがあるので、絶対パスを指定してください。
- `workspaceFile` または `vsCodeExePath` が null の場合は `ArgumentNullException`、空文字列の場合は `ArgumentException`。`workspaceFile` が二重引用符（`"`）を含む場合も、引数の区切りが変わるため `ArgumentException`。`-` で始まる場合も、VSCode のオプションとして解釈されるため `ArgumentException`（`-` で始まる名前のファイルは絶対パスで指定します）。
- 起動に失敗した場合（実行ファイルが無い場合など）は `Win32Exception`。

### Run

コンソール ウィンドウを表示せずにコマンドを実行し、終了するまで待って、結果を [`ProcessRunResult`](#processrunresult) で返します。

| メソッド | 説明 |
| --- | --- |
| `Run(string fileName, string arguments)` | 時間の制限なしで終了を待ちます |
| `Run(string fileName, string arguments, int timeoutMilliseconds)` | 待つ時間の上限を指定します |
| `Run(string fileName, string arguments, int timeoutMilliseconds, string workingDirectory, Encoding outputEncoding)` | 作業フォルダと出力の文字コードも指定します |

引数:

- `fileName`: 実行ファイルのパスまたは名前。null の場合は `ArgumentNullException`、空文字列の場合は `ArgumentException`。ファイル名だけを指定すると `PATH` のフォルダより先にカレント ディレクトリなどから探されるので、信頼できないフォルダで実行する可能性がある場合は絶対パスを指定してください。`dir` や `echo` などのコマンド プロンプトの内部コマンドは、`cmd.exe` に `/c` を付けて実行します。
- `arguments`: コマンド ライン引数。そのまま渡すので、空白を含むパスなどは呼び出し側で二重引用符で囲みます。引数が無い場合は null か空文字列。
- `timeoutMilliseconds`: 待つ時間の上限（ミリ秒）。-1（`Timeout.Infinite`）の場合は無制限です。-1 より小さい場合は `ArgumentOutOfRangeException`。
- `workingDirectory`: 作業フォルダ。null か空文字列の場合は現在のカレント ディレクトリ。`fileName` を探す場所は変わりません。
- `outputEncoding`: 標準出力と標準エラーの文字コード。null の場合は `Process` の既定（`Console.OutputEncoding`。日本語の Windows では通常 Shift_JIS）。UTF-8 で出力するコマンドには `Encoding.UTF8` を指定します。

動作:

- 終了コードが 0 以外でも例外は投げません。`ExitCode` で確認してください。
- 標準出力と標準エラーは同時に読み取るので、両方に大量に出力するコマンドでも止まりません（出力はすべてメモリに保持します）。
- プロセスの終了に加えて、標準出力と標準エラーが閉じられるまで待ちます。コマンドが起動した子プロセスが出力を引き継いで動き続けている場合は、その子プロセスが出力を閉じるまで（またはタイムアウトまで）戻りません。
- 標準入力には何も書き込めません。すぐに閉じるので、入力を待つコマンドは入力の終わりとして動作します。
- 実行ファイルや作業フォルダが無い場合など、起動に失敗した場合は `Win32Exception`。
- 不正なバイトで例外を投げる設定の `Encoding` を渡した場合は、終了を待った後に `DecoderFallbackException` を投げます。

タイムアウトした場合:

- 例外は投げず、`TimedOut` が true、`ExitCode` が null の結果を返します。それまでに読み取った出力は `StandardOutput`・`StandardError` に入ります。
- 起動したプロセスと、その子孫のプロセスをすべて強制終了します。途中のプロセスが先に終了していても、残った子孫を終了します。
- 強制終了した後の後始末を最大 5 秒待つので、戻るまでの時間は `timeoutMilliseconds` より長くなることがあります。
- 権限が無くて終了できないプロセス（管理者として起動した子プロセスなど）は、そのまま残ることがあります。WMI やタスク スケジューラ、サービスなどを通じて起動されたプロセスは子孫ではないので、対象になりません。

## 派生クラス向けのメンバー

すべて `protected static` です。

| メソッド | 説明 |
| --- | --- |
| `FindDirectory(string path)` | `path` がフォルダならそのフォルダ、ファイルならファイルのあるフォルダの絶対パスを返します。null・空文字列の場合や、どちらも存在しない場合は null |
| `CopyToDirectory(string path, string copyDirPath)` | ファイルを `copyDirPath` へ同じ名前で上書きコピーし、読み取り専用・隠しファイル・システムの属性を外して、コピー先の絶対パスを返します。`path` が null・空文字列の場合や、ファイルが存在しない場合は null。例外は `OpenFileWithCopy` と同じです |
| `CreateVsCodeStartInfo(string workspaceFile, string vsCodeExePath)` | `OpenInVsCode` で使う起動情報を作ります。`workspaceFile` の末尾の `\` は、閉じの二重引用符のエスケープにならないように 2 重にします |
| `StartProcess(ProcessStartInfo startInfo)` | プロセスを起動し、終了を待たずに戻ります。`startInfo` が null の場合は `ArgumentNullException` |
| `CreateRunStartInfo(string fileName, string arguments, string workingDirectory, Encoding outputEncoding)` | `Run` で使う起動情報（コンソール ウィンドウを表示しない設定）を作ります。引数の扱いは `Run` と同じです |
| `RunProcess(ProcessStartInfo startInfo, int timeoutMilliseconds)` | 起動情報を指定して `Run` と同じ動作をします。環境変数を設定したい場合などに使います。`startInfo` の `UseShellExecute` は false に、標準入力・標準出力・標準エラーのリダイレクトは有効に書き換えます。`startInfo` が null の場合は `ArgumentNullException` |

## ProcessRunResult

`Run` でコマンドを実行した結果です。プロパティはすべて `virtual` で、設定もできます。

| プロパティ | 説明 |
| --- | --- |
| `int? ExitCode` | 終了コード。タイムアウトした場合は null |
| `string StandardOutput` | 標準出力の文字列。末尾の改行もそのまま入ります。出力が無い場合は空文字列 |
| `string StandardError` | 標準エラーの文字列。扱いは `StandardOutput` と同じです |
| `bool TimedOut` | タイムアウトして強制終了したかどうか |

## 使用例

```csharp
// フォルダを開く。ファイルを渡すと、そのファイルのあるフォルダを開く
ProcessUtility.OpenDirByExplorer(@"C:\Work");
ProcessUtility.OpenDirByExplorer(@"C:\Work\report.xlsx");

// 一時フォルダにコピーして開く
string copyDir = Path.Combine(Path.GetTempPath(), "MyApp");
Directory.CreateDirectory(copyDir);
ProcessUtility.OpenFileWithCopy(@"\\server\share\report.xlsx", copyDir);

// URL を開く
ProcessUtility.OpenWebUrl("https://example.com/");

// VSCode で開き、失敗した場合はメッセージを表示する
try
{
    ProcessUtility.OpenInVsCode(@"C:\Work\sample.code-workspace", @"C:\Tools\VSCode\Code.exe");
}
catch (Win32Exception ex)
{
    MessageBox.Show("VSCode 起動失敗: " + ex.Message, "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
}

// コマンドを実行して出力を取得する（30 秒でタイムアウト）
ProcessRunResult result = ProcessUtility.Run(@"C:\Program Files\Git\cmd\git.exe", "status --short", 30000, @"C:\Work\repo", Encoding.UTF8);
if (result.TimedOut)
{
    Console.WriteLine("タイムアウトしました。");
}
else if (result.ExitCode != 0)
{
    Console.WriteLine("失敗しました（終了コード " + result.ExitCode + "）: " + result.StandardError);
}
else
{
    Console.WriteLine(result.StandardOutput);
}
```

## 継承して使う

インスタンスは作れませんが、継承してメソッドを追加できます。

```csharp
public class MyProcessUtility : ProcessUtility
{
    protected MyProcessUtility()
    {
    }

    public static void OpenInVsCode(string workspaceFile)
    {
        OpenInVsCode(workspaceFile, @"C:\Tools\VSCode\Code.exe");
    }

    public static void OpenInNotepad(string path)
    {
        string notepadPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "notepad.exe");
        StartProcess(new ProcessStartInfo(notepadPath, "\"" + path + "\""));
    }
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 1.1.0 | 2026-12-25 | コマンドを実行して標準出力・標準エラー・終了コードを取得する `Run`（3 つのオーバーロード）と、結果を表す `ProcessRunResult` クラスを追加。派生クラス向けに `CreateRunStartInfo` と `RunProcess` を追加。既存のメソッドの動作は変更なし。 |
| 1.0.0 | 2026-12-23 | 新規作成。 |
