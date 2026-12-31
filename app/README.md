# app

`CommonUtil` の機能を使ったアプリを置くフォルダです。アプリは 1 つずつ別のプロジェクトにします。

## 収録アプリ

使い方や動作は、リンク先のドキュメント（HTML。リポジトリを取得してブラウザーで開く）を参照してください。

| アプリ | 種類 | 内容 | 使っている `CommonUtil` のクラス |
| --- | --- | --- | --- |
| [`ClipOpen`](../doc/app/ClipOpen/index.html) | Windows フォーム | クリップボードを監視し、ファイル・フォルダ・URL を開くボタンと内容を表示する（ファイルは設定したフォルダへコピーして開く） | `ClipboardUtility`、`PathTypeUtility`、`ProcessUtility`（継承）、`StringUtility` |
| [`CsvToMarkdown`](../doc/app/CsvToMarkdown/index.html) | コンソール | CSV ファイルを Markdown の表に変換する | `CsvUtility`、`FileUtility`、`StringUtility` |
| [`CsvToPlantUml`](../doc/app/CsvToPlantUml/index.html) | Windows フォーム | CSV ファイルから PlantUML のタイミングチャートを作成する | `CsvUtility`、`FileUtility`、`StringUtility`、`ClipboardUtility` |
| [`PathFinder`](../doc/app/PathFinder/index.html) | Windows フォーム | 指定したフォルダ（複数可）以下のフォルダとファイルを名前で検索し、クリックでエクスプローラーに表示する | `ProcessUtility`（継承）、`StringUtility` |
| [`ScreenViewer`](../doc/app/ScreenViewer/index.html) | Windows フォーム | 接続されているモニターの情報を一覧表示し、CSV としてクリップボードにコピーする | `ScreenUtility`、`ClipboardUtility`、`CsvUtility` |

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
- `CommonUtil` の機能は、`src/CommonUtil/CommonUtil.csproj` へのプロジェクト参照で使います。ほかのアプリのプロジェクトは参照しません（継承して使える [`ClipOpen`](../doc/app/ClipOpen/index.html) の機能を拡張するアプリだけは、例外として `ClipOpen` を参照できます）。
- `CommonUtil.sln` の `app` ソリューション フォルダに追加します。これで CI のビルドの対象になります。
- ビルド環境のルールはライブラリと同じです（Visual Studio 2013、C# 5.0、.NET Framework 4.5、旧形式の csproj、NuGet なし、BOM 付き UTF-8）。
- 継承を前提にした設計、ファイルごとのバージョンと更新履歴、単体テストのルールは、ライブラリ用なのでアプリには適用しません（`ClipOpen` は、継承して機能を追加できるように作っています）。
- ドキュメント（使い方、設定、動作など）を `doc/app/<アプリ名>/index.html` に書き、`doc/app/index.html` の表に追加します（書き方は [README.md](../README.md) の「ドキュメント」を参照）。
- 上の「収録アプリ」の表に、ドキュメントへのリンク付きで追記します。
