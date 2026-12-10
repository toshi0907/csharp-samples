# csharp-samples

汎用的な機能を集めた C# のライブラリです。Visual Studio 2013 で開いてビルドできる構成にしています。

## 前提

| 項目 | 内容 |
| --- | --- |
| 開発環境 | Visual Studio 2013 以降 |
| 言語 | C# 5.0（`?.`、`$""`、`nameof` などの C# 6 以降の構文は使えません） |
| フレームワーク | .NET Framework 4.5 |
| テスト | 自前の簡易テストランナー（コンソール アプリ）。NuGet パッケージは使いません |

## 構成

| パス | 内容 |
| --- | --- |
| `CSharpSamples.sln` | ソリューション（VS2013 形式） |
| `src/CSharpSamples` | ライブラリ本体。クラスはすべてこのフォルダ直下に置く |
| `tests/CSharpSamples.Tests` | 単体テストと簡易テストランナー（コンソール アプリ） |
| `scripts/Test-CompileItems.ps1` | `.cs` ファイルが csproj に登録されているかの確認 |
| `.github/workflows/build.yml` | ビルドとテスト |

## 収録クラス

名前空間はすべて `CSharpSamples` です。Windows フォームのコントロールも同じライブラリに含めています（`System.Windows.Forms` を参照）。

Excel・Outlook を操作するクラスは COM の遅延バインディング（`Type.GetTypeFromProgID` とリフレクション）で実装しており、Office の相互運用アセンブリ（PIA）は参照しません。利用するコンピューターに Excel・Outlook がインストールされている必要があります。CI には Office が無いため、テストは Office を起動せずに確認できる部分（引数の検証、列名の変換、検索条件の組み立てなど）だけです。

| クラス | 内容 |
| --- | --- |
| `Guard` | 引数チェック（null、空文字列、範囲） |
| `StringUtility` | 先頭・末尾の切り出し、省略記号付きの切り詰め、行分割 |
| `DateTimeUtility` | 月初・月末、Unix 時間との変換、満年齢 |
| `FileUtility` | フォルダ作成、共有モードでの読み込み、一時ファイル経由の安全な保存 |
| `CsvUtility` | CSV の 1 行の分割と組み立て |
| `NoWheelNumericUpDown` | マウスホイールで値が変わらない数値入力（Windows フォームのコントロール）。ホイールは親に渡すので、スクロール中に誤って値を変えない |
| `ExcelFile` | Excel のブックの操作（作成・開く、シートの追加・削除、セルや範囲の読み書き、最終行の取得、保存、PDF 出力）。列番号と列名の変換も提供。Excel が必要 |
| `OutlookClient` | Outlook の操作（件名でのメール検索〔部分一致・完全一致、フォルダ指定、サブフォルダを含む検索〕、メールの送信・下書き保存、添付ファイルの保存）。Outlook が必要 |
| `OutlookMailInfo` | `OutlookClient` で取得したメールの情報（件名、差出人、受信日時、本文など） |

## 運用ルール

- **1 クラス 1 ファイル**。ファイル名はクラス名と同じにします（例: `StringUtility.cs`）。
- クラスは `src/CSharpSamples` の直下に置きます（フォルダ分けはしない）。名前空間は `CSharpSamples` に統一します。
- 旧形式の csproj なので、ファイルを追加したら `CSharpSamples.csproj` の `<Compile Include>` にも追加します。Visual Studio から追加すれば自動で登録されます。登録漏れは CI で検出します。
- テストは `tests/CSharpSamples.Tests` に `クラス名Tests.cs` として 1 対 1 で作ります（書き方は下の「テスト」を参照）。
- NuGet パッケージは使いません。外部のライブラリが必要な場合も、まずは標準ライブラリで実現できないか検討します。
- 公開するメンバーには XML ドキュメントコメントを書きます（無いとビルドが警告になり、CI ではエラーになります）。
- 他のクラスへの依存は最小限にし、ファイル単体でもコピーして使えるようにします。依存する場合は `Guard` など本ライブラリ内のクラスに限ります。
- 文字コードは BOM 付き UTF-8、改行コードは CRLF です。

## ローカルでのビルド（Windows）

Visual Studio 2013 以降で `CSharpSamples.sln` を開いてビルドします。NuGet パッケージの復元は不要です。

テストは、`CSharpSamples.Tests` をスタートアップ プロジェクトにして「デバッグなしで開始」（Ctrl+F5）で実行します。結果はコンソールに `PASS` / `FAIL` で表示され、失敗があると終了コードが 1 になります。ビルド後に `tests\CSharpSamples.Tests\bin\Debug\CSharpSamples.Tests.exe` を直接実行してもかまいません。引数に名前の一部（例: `GuardTests`、`StringUtilityTests.Left`）を渡すと、名前にその文字列を含むテストだけを実行します。

## テスト

NUnit に似た書き方の簡易テストランナーを `tests/CSharpSamples.Tests` に用意しています。テスト クラスは public にし、引数なしのコンストラクターを持たせます。

| 書き方 | 内容 |
| --- | --- |
| `[Test]` | 引数なしのテスト メソッド（public） |
| `[TestCase(引数...)]` | 引数付きのテスト メソッド。付けた数だけ実行する |
| `[SetUp]` / `[TearDown]` | 各テストの前と後（失敗時も）に呼ぶメソッド |
| `Assert.AreEqual` / `AreNotEqual` / `IsTrue` / `IsFalse` / `IsEmpty` | 値の確認 |
| `Assert.SequenceEqual` | コレクションの要素を順に比較 |
| `Assert.Throws<T>` / `DoesNotThrow` | 例外の確認（`Throws<T>` は型が完全に一致する場合だけ成功） |

テストはすべて STA スレッドで実行するので、Windows フォームのコントロールもそのまま扱えます。Visual Studio のテスト エクスプローラーには表示されません。

## GitHub Actions

プルリクエストと `main` への push で、ビルド（C# 5.0、警告はエラー扱い）とテストを実行します。ランナーに .NET Framework 4.5 の Targeting Pack が無いため、CI でだけ NuGet から参照アセンブリを取得しています。実行結果の Artifacts から、ビルドしたライブラリ（`CSharpSamples`）とテスト結果（`TestResults`）をダウンロードできます。
