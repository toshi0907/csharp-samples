# app

`CommonUtil` の機能を使ったアプリを置くフォルダです。アプリは 1 つずつ別のプロジェクトにします。

## 収録アプリ

使い方や動作は、リンク先のドキュメント（HTML。リポジトリを取得してブラウザーで開く）を参照してください。

| アプリ | 種類 | 内容 | 使っている `CommonUtil` のクラス |
| --- | --- | --- | --- |
| [`ClipOpen`](../doc/app/ClipOpen/index.html) | Windows フォーム | クリップボードを監視し、ファイル・フォルダ・URL を開くボタンと内容を表示する（ファイルは設定したフォルダへコピーして開く） | `ClipOpenPanel` |
| [`CsvToMarkdown`](../doc/app/CsvToMarkdown/index.html) | コンソール | CSV ファイルを Markdown の表に変換する | `CsvUtility`、`FileUtility` |
| [`CsvToPlantUml`](../doc/app/CsvToPlantUml/index.html) | Windows フォーム | CSV ファイルから PlantUML のタイミングチャートを作成する | `CsvUtility`、`FileUtility`、`StringUtility`、`ClipboardUtility` |
| [`PathFinder`](../doc/app/PathFinder/index.html) | Windows フォーム | 指定したフォルダ（複数可）以下のフォルダとファイルを名前で検索し、クリックでエクスプローラーに表示する | `PathSearch`、`BufferedListView`、`ProcessUtility`、`StringUtility` |
| [`ProjectLauncher`](../doc/app/ProjectLauncher/index.html) | Windows フォーム | プロジェクトごとのフォルダに置いたファイルやショートカットを、ボタンの一覧から開く | `ShortcutUtility`、`FileIconUtility`、`ProcessUtility`（継承）、`ScreenUtility` |
| [`QuickNoteApp`](../doc/app/QuickNoteApp/index.html) | Windows フォーム | テキストとクリップボードの画像をメモとしてファイルに保存し、新しい順の一覧から読み込み・コピー・削除（ごみ箱フォルダーへの移動）をする | `FileUtility`、`ClipboardUtility`、`ImageUtility`、`ScreenCapture`、`ProcessUtility`、`StringUtility` |
| [`ScreenViewer`](../doc/app/ScreenViewer/index.html) | Windows フォーム | 接続されているモニターの情報を一覧表示し、CSV としてクリップボードにコピーする | `ScreenUtility`、`ClipboardUtility`、`CsvUtility` |
| [`SimpleNotify`](../doc/app/SimpleNotify/index.html) | Windows フォーム | 監視フォルダーに置かれたファイルの名前と内容を、最前面のウィンドウに通知として表示する（OK ボタンで、表示したファイルを削除する） | `FileUtility` |
| [`WindowLayoutPreset`](../doc/app/WindowLayoutPreset/index.html) | コンソール | 保存したプリセット（プロセス名とウィンドウ名の一部、大きさ、位置）に従って、ウィンドウの位置と大きさを並べ替える | `WindowHandleUtility` |
| [`WindowSwitcher`](../doc/app/WindowSwitcher/index.html) | Windows フォーム | 設定したアプリ（既定は VS Code）のウィンドウの上に、同じアプリのウィンドウの一覧をボタンで表示し、クリックで切り替える | `WindowHandleUtility` |

## フォルダの構成

```
app/
  README.md
  <アプリ名>/
    <アプリ名>.csproj
    <アプリ名>.cs
    App.config（設定ファイルを使うアプリだけ）
```

## アプリを追加するときのルール

- `app/<アプリ名>` フォルダを作り、アプリごとに独立したプロジェクト（`<アプリ名>.csproj`）にします。名前空間とアセンブリ名もアプリ名にします。
- 可能ならソースは `<アプリ名>.cs` の 1 ファイルにします。アセンブリ属性（`AssemblyTitle` など）も `AssemblyInfo.cs` に分けず、同じファイルに書きます。
- `CommonUtil` の機能は、`src/CommonUtil/CommonUtil.csproj` へのプロジェクト参照で使います。ほかのアプリのプロジェクトは参照しません。
- アプリに機能を作成するとき、汎用的に使用できそうな機能は、先に `CommonUtil` 内に機能として作成してから、アプリの実装を行います（既存のアプリに機能を追加・変更するときも同じです）。
  - `CommonUtil` に作る機能には、ライブラリのルール（ファイル単体で使える設計、継承を前提にした設計、バージョンと更新履歴、単体テスト、ドキュメントなど。[README.md](../README.md) の「運用ルール」を参照）を適用します。
  - 汎用的かどうか判断に迷う場合は、ユーザーに確認します。
  - 既存のアプリにある汎用的な機能も、`CommonUtil` へ移す対象です。
- `CommonUtil.sln` の `app` ソリューション フォルダに追加します。これで CI のビルドの対象になります。
- ビルド環境のルールはライブラリと同じです（Visual Studio 2013、C# 5.0、.NET Framework 4.5、旧形式の csproj、NuGet なし、BOM 付き UTF-8）。
- 継承を前提にした設計、ファイルごとのバージョンと更新履歴、単体テストのルールは、ライブラリ用なのでアプリには適用しません。
- ドキュメント（使い方、設定、動作など）を `doc/app/<アプリ名>/index.html` に書き、`doc/app/index.html` の表に追加します（書き方は [README.md](../README.md) の「ドキュメント」を参照）。
- 上の「収録アプリ」の表に、ドキュメントへのリンク付きで追記します。
