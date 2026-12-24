# app

`CommonUtil` の機能を使ったアプリを置くフォルダです。アプリは 1 つずつ別のプロジェクトにします。

## 収録アプリ

| アプリ | 種類 | 内容 | 使っている `CommonUtil` のクラス |
| --- | --- | --- | --- |
| [`CsvToMarkdown`](CsvToMarkdown/CsvToMarkdown.cs) | コンソール | CSV ファイルを Markdown の表に変換する | `CsvUtility`、`FileUtility`、`StringUtility` |
| [`ScreenViewer`](ScreenViewer/ScreenViewer.cs) | Windows フォーム | 接続されているモニターの情報を一覧表示し、CSV としてクリップボードにコピーする | `ScreenUtility`、`ClipboardUtility`、`CsvUtility` |

### CsvToMarkdown

```
CsvToMarkdown.exe <入力.csv> [出力.md]
```

- 1 行目を見出しにします。空の行は無視し、項目が足りない行は空のセルで補います。
- 出力ファイルを省略すると標準出力に出力します。出力ファイルは UTF-8（BOM なし）で、既にある場合は上書きします。
- 入力ファイルは UTF-8（BOM の有無は問わない）だけに対応します。項目の中の改行には対応しません。
- セルの中の `|` と `\` はエスケープします。それ以外の Markdown の記号はそのまま出力します。
- 終了コードは、成功が 0、変換の失敗が 1、引数の誤りが 2 です。

### ScreenViewer

起動するとモニターの一覧を表示します。「更新」で一覧を取得し直し、「CSV でコピー」で見出し付きの CSV をクリップボードにコピーします。

## フォルダの構成

```
app/
  README.md
  <アプリ名>/
    <アプリ名>.csproj
    <アプリ名>.cs
```

## アプリを追加するときのルール

- `app/<アプリ名>` フォルダを作り、アプリごとに独立したプロジェクト（`<アプリ名>.csproj`）にします。名前空間とアセンブリ名もアプリ名にします。
- 可能ならソースは `<アプリ名>.cs` の 1 ファイルにします。アセンブリ属性（`AssemblyTitle` など）も `AssemblyInfo.cs` に分けず、同じファイルに書きます。
- `CommonUtil` の機能は、`src/CommonUtil/CommonUtil.csproj` へのプロジェクト参照で使います。ほかのアプリのプロジェクトは参照しません。
- `CommonUtil.sln` の `app` ソリューション フォルダに追加します。これで CI のビルドの対象になります。
- ビルド環境のルールはライブラリと同じです（Visual Studio 2013、C# 5.0、.NET Framework 4.5、旧形式の csproj、NuGet なし、BOM 付き UTF-8）。
- 継承を前提にした設計、ファイルごとのバージョンと更新履歴、`.cs` ごとのドキュメント、単体テストのルールは、ライブラリ用なのでアプリには適用しません。
- 上の「収録アプリ」の表に追記します。
