# ProcessUtility

フォルダ・ファイル・URL を、エクスプローラーや既定のアプリ、VSCode で開くメソッドを提供します。

ソース: [ProcessUtility.cs](ProcessUtility.cs)

バージョン: 1.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## 共通の動作

- 起動したプロセスの終了は待たずに戻ります。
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

## 派生クラス向けのメンバー

すべて `protected static` です。

| メソッド | 説明 |
| --- | --- |
| `FindDirectory(string path)` | `path` がフォルダならそのフォルダ、ファイルならファイルのあるフォルダの絶対パスを返します。null・空文字列の場合や、どちらも存在しない場合は null |
| `CopyToDirectory(string path, string copyDirPath)` | ファイルを `copyDirPath` へ同じ名前で上書きコピーし、読み取り専用・隠しファイル・システムの属性を外して、コピー先の絶対パスを返します。`path` が null・空文字列の場合や、ファイルが存在しない場合は null。例外は `OpenFileWithCopy` と同じです |
| `CreateVsCodeStartInfo(string workspaceFile, string vsCodeExePath)` | `OpenInVsCode` で使う起動情報を作ります。`workspaceFile` の末尾の `\` は、閉じの二重引用符のエスケープにならないように 2 重にします |
| `StartProcess(ProcessStartInfo startInfo)` | プロセスを起動し、終了を待たずに戻ります。`startInfo` が null の場合は `ArgumentNullException` |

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
| 1.0.0 | 2026-12-23 | 新規作成。 |
