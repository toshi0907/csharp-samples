# csharp-samples

汎用的な機能を集めた C# のライブラリです。Visual Studio 2013 で開いてビルドできる構成にしています。

## 前提

| 項目 | 内容 |
| --- | --- |
| 開発環境 | Visual Studio 2013 以降 |
| 言語 | C# 5.0（`?.`、`$""`、`nameof` などの C# 6 以降の構文は使えません） |
| フレームワーク | .NET Framework 4.5 |
| テスト | NUnit 3（NuGet、packages.config） |

## 構成

| パス | 内容 |
| --- | --- |
| `CSharpSamples.sln` | ソリューション（VS2013 形式） |
| `src/CSharpSamples` | ライブラリ本体。クラスはすべてこのフォルダ直下に置く |
| `tests/CSharpSamples.Tests` | 単体テスト |
| `scripts/Test-CompileItems.ps1` | `.cs` ファイルが csproj に登録されているかの確認 |
| `.github/workflows/build.yml` | ビルドとテスト |

## 収録クラス

名前空間はすべて `CSharpSamples` です。Windows フォームのコントロールも同じライブラリに含めています（`System.Windows.Forms` を参照）。

| クラス | 内容 |
| --- | --- |
| `Guard` | 引数チェック（null、空文字列、範囲） |
| `StringUtility` | 先頭・末尾の切り出し、省略記号付きの切り詰め、行分割 |
| `DateTimeUtility` | 月初・月末、Unix 時間との変換、満年齢 |
| `FileUtility` | フォルダ作成、共有モードでの読み込み、一時ファイル経由の安全な保存 |
| `CsvUtility` | CSV の 1 行の分割と組み立て |
| `NoWheelNumericUpDown` | マウスホイールで値が変わらない数値入力（Windows フォームのコントロール）。ホイールは親に渡すので、スクロール中に誤って値を変えない |

## 運用ルール

- **1 クラス 1 ファイル**。ファイル名はクラス名と同じにします（例: `StringUtility.cs`）。
- クラスは `src/CSharpSamples` の直下に置きます（フォルダ分けはしない）。名前空間は `CSharpSamples` に統一します。
- 旧形式の csproj なので、ファイルを追加したら `CSharpSamples.csproj` の `<Compile Include>` にも追加します。Visual Studio から追加すれば自動で登録されます。登録漏れは CI で検出します。
- テストは `tests/CSharpSamples.Tests` に `クラス名Tests.cs` として 1 対 1 で作ります。
- 公開するメンバーには XML ドキュメントコメントを書きます（無いとビルドが警告になり、CI ではエラーになります）。
- 他のクラスへの依存は最小限にし、ファイル単体でもコピーして使えるようにします。依存する場合は `Guard` など本ライブラリ内のクラスに限ります。
- 文字コードは BOM 付き UTF-8、改行コードは CRLF です。

## ローカルでのビルド（Windows）

Visual Studio 2013 以降で `CSharpSamples.sln` を開き、ビルドとテスト エクスプローラーからのテスト実行ができます。NuGet パッケージはビルド時に復元されます。

## GitHub Actions

プルリクエストと `main` への push で、ビルド（C# 5.0、警告はエラー扱い）とテストを実行します。実行結果の Artifacts から、ビルドしたライブラリ（`CSharpSamples`）とテスト結果（`TestResults`）をダウンロードできます。
