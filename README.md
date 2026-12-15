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
| `src/CSharpSamples` | ライブラリ本体。クラスはすべてこのフォルダ直下に置く。クラスごとのドキュメント（`クラス名.md`）も同じフォルダに置く |
| `tests/CSharpSamples.Tests` | 単体テストと簡易テストランナー（コンソール アプリ） |
| `scripts/Test-CompileItems.ps1` | `.cs` ファイルが csproj に登録されているかの確認 |
| `scripts/Test-Docs.ps1` | クラスごとのドキュメントがあり、README からリンクされているかの確認 |
| `.github/workflows/build.yml` | ビルドとテスト |

## 収録クラス

名前空間はすべて `CSharpSamples` です。クラス名のリンク先に、各クラスのドキュメント（メソッドの説明と使用例）があります。Windows フォームのコントロールも同じライブラリに含めています（`System.Windows.Forms` を参照）。

すべてのクラスは継承して使えます（「継承を前提にした設計」を参照）。`ExcelFile` と `OutlookClient` は、COM オブジェクトや COM の呼び出し、内部の処理（シートやフォルダの取得、メールの情報の作成など）を `protected` で公開しています。

Excel・Outlook を操作するクラスは COM の遅延バインディング（`Type.GetTypeFromProgID` とリフレクション）で実装しており、Office の相互運用アセンブリ（PIA）は参照しません。利用するコンピューターに Excel・Outlook がインストールされている必要があります。CI には Office が無いため、テストは Office を起動せずに確認できる部分（引数の検証、列名の変換、検索条件の組み立てなど）だけです。

| クラス | 内容 |
| --- | --- |
| [`Guard`](src/CSharpSamples/Guard.md) | 引数チェック（null、空文字列、範囲） |
| [`StringUtility`](src/CSharpSamples/StringUtility.md) | 先頭・末尾の切り出し、省略記号付きの切り詰め、行分割 |
| [`DateTimeUtility`](src/CSharpSamples/DateTimeUtility.md) | 月初・月末、Unix 時間との変換、満年齢 |
| [`FileUtility`](src/CSharpSamples/FileUtility.md) | フォルダ作成、共有モードでの読み込み、一時ファイル経由の安全な保存 |
| [`CsvUtility`](src/CSharpSamples/CsvUtility.md) | CSV の 1 行の分割と組み立て |
| [`PathTypeUtility`](src/CSharpSamples/PathTypeUtility.md) | 文字列が URL（http・https・ftp）・ファイル・フォルダのどれに当たるかの判定。ファイルとフォルダは存在するかどうかで判定し、結果は `PathType` 列挙型で返す |
| [`PathType`](src/CSharpSamples/PathType.md) | `PathTypeUtility.GetPathType` の結果を表す列挙型（`None`・`Url`・`File`・`Directory`） |
| [`ScreenUtility`](src/CSharpSamples/ScreenUtility.md) | 画面（モニター）の情報の取得（モニターの数、すべてのモニター・プライマリ モニターの情報、仮想画面の範囲）と、マルチモニターでのウィンドウ配置の補助（点・範囲・フォームがあるモニターの判定、画面内に表示されるかの確認、作業領域に収める・中央に置く位置の計算）。判定や計算はモニターの一覧を引数で渡しても使える |
| [`ScreenInfo`](src/CSharpSamples/ScreenInfo.md) | `ScreenUtility` で取得したモニター 1 台分の情報（デバイス名、プライマリかどうか、範囲・作業領域、解像度、色数、表示設定の画素数、リフレッシュレート） |
| [`NoWheelNumericUpDown`](src/CSharpSamples/NoWheelNumericUpDown.md) | マウスホイールで値が変わらない数値入力（Windows フォームのコントロール）。ホイールは親に渡すので、スクロール中に誤って値を変えない |
| [`SingleSelectCheckBoxGroup`](src/CSharpSamples/SingleSelectCheckBoxGroup.md) | 登録した複数のチェックボックス（Windows フォーム）のうち 1 つだけをチェックできるようにする。チェックを外して 1 つも選ばない状態を許容するかはフラグで切り替え |
| [`ExcelFile`](src/CSharpSamples/ExcelFile.md) | Excel のブックの操作（作成・開く、シートの追加・削除、セルや範囲の読み書き、最終行の取得、保存、PDF 出力）。列番号と列名の変換も提供。Excel が必要 |
| [`OutlookClient`](src/CSharpSamples/OutlookClient.md) | Outlook の操作（件名でのメール検索〔部分一致・完全一致、フォルダ指定、サブフォルダを含む検索〕、メールの送信・下書き保存、添付ファイルの保存）。Outlook が必要 |
| [`OutlookMailInfo`](src/CSharpSamples/OutlookMailInfo.md) | `OutlookClient` で取得したメールの情報（件名、差出人、受信日時、本文など） |

## 運用ルール

- **1 クラス 1 ファイル**。ファイル名はクラス名と同じにします（例: `StringUtility.cs`）。
- クラスは `src/CSharpSamples` の直下に置きます（フォルダ分けはしない）。名前空間は `CSharpSamples` に統一します。
- 旧形式の csproj なので、ファイルを追加したら `CSharpSamples.csproj` の `<Compile Include>` にも追加します。Visual Studio から追加すれば自動で登録されます。登録漏れは CI で検出します。
- テストは `tests/CSharpSamples.Tests` に `クラス名Tests.cs` として 1 対 1 で作ります（書き方は下の「テスト」を参照）。
- NuGet パッケージは使いません。外部のライブラリが必要な場合も、まずは標準ライブラリで実現できないか検討します。
- 公開するメンバーには XML ドキュメントコメントを書きます（無いとビルドが警告になり、CI ではエラーになります）。コメントは簡潔にし、詳しい説明はドキュメント（下の「ドキュメント」を参照）に書きます。
- クラスごとにドキュメント（`クラス名.md`）を作り、README の「収録クラス」の表からリンクします（下の「ドキュメント」を参照）。
- 他のクラスへの依存は最小限にし、ファイル単体でもコピーして使えるようにします。依存する場合は `Guard` など本ライブラリ内のクラスに限ります。
- 文字コードは BOM 付き UTF-8、改行コードは CRLF です。
- クラスは**継承して使うことを前提**に作ります（下の「継承を前提にした設計」を参照）。

## ドキュメント

クラスの詳しい説明はソースコードのコメントではなく、クラスごとの Markdown ファイルに書きます。

| 項目 | ルール |
| --- | --- |
| ファイル | `.cs` ファイルと同じフォルダに、同じ名前で `.md` ファイルを作る（例: `StringUtility.cs` → `StringUtility.md`）。列挙型など、クラス以外の型のファイルも同じ |
| 内容 | クラスの説明（何をするクラスか、前提や注意点）、メソッド・プロパティの説明（引数・戻り値の扱い、null や範囲外の場合の動作、投げる例外）、使用例。派生クラスで使える `protected` のメンバーと、継承して使う例も書く |
| README | 「収録クラス」の表のクラス名から、ドキュメントにリンクする |
| ソースコードのコメント | XML ドキュメントコメントは簡潔にする。`<summary>` は何をするかを 1 文で書き、`<param>`・`<returns>` も 1 文にする。`<remarks>`・`<example>`・`<exception>` は書かず、ドキュメントに書く。メソッドの中のコメントは、処理の理由を 1 行で書く |
| 更新 | クラスやメソッドを追加・変更したら、ドキュメントと README も更新する。ドキュメントが無い場合や README のリンクが無い場合は CI（`scripts/Test-Docs.ps1`）がエラーにする |

## 継承を前提にした設計

ライブラリのクラスは、利用者がそのまま使うだけでなく、派生クラスを作って機能を追加したり動作を変えたりできるようにします。

| 対象 | ルール |
| --- | --- |
| クラス | `sealed` にしない。`static class` にもしない（静的クラスは継承できないため） |
| 静的メソッドだけのクラス | `public class` にし、引数なしの `protected` コンストラクターを置く（インスタンスは作らせず、継承だけできるようにする）。メソッドは `public static` のままにし、呼び出し方（`StringUtility.Left(...)` など）は変えない。派生クラスでは基底クラスのメソッドをクラス名なしで呼べ、メソッドを追加できる |
| 公開するインスタンス メンバー | メソッドとプロパティは `virtual` にし、派生クラスで `override` できるようにする |
| 内部の処理 | 派生クラスで使いたい・差し替えたい処理は `private` ではなく `protected`（インスタンス メソッドなら `protected virtual`）にする。補助的な静的メソッド（COM の呼び出しなど）は `protected static` にする |
| フィールド | `private` のままにし、派生クラスに必要なものは `protected` のプロパティで公開する |
| 定数 | 派生クラスで使うものは `protected const` にする |
| コンストラクター | `virtual` メンバーをコンストラクターから呼ばない（派生クラスの初期化前に呼ばれるため） |
| ファクトリ メソッド | `Create()` や `Open()` のように静的メソッドでインスタンスを作るクラスは、`protected` コンストラクターと、派生クラスのインスタンスを作れる `protected static` のジェネリック版（例: `Open<T>(path, readOnly, factory)`）を用意する |
| `IDisposable` | Dispose パターンにする。`public void Dispose()` は `Dispose(true)` と `GC.SuppressFinalize(this)` を呼ぶだけにし、解放処理は `protected virtual void Dispose(bool disposing)` に書く。派生クラスは `override` して最後に `base.Dispose(disposing)` を呼ぶ。破棄済みかどうかは `protected` の `IsDisposed` と `ThrowIfDisposed()` で確認できるようにする |
| テスト | 継承できることを確認するテストを書く（テスト内に派生クラスを作り、`protected` のメンバーや `override` が使えることを確認する） |

静的メソッドは `override` できません。インスタンスの処理の中で使う部分を派生クラスで差し替えられるようにしたい場合は、その部分を `protected virtual` のインスタンス メソッドに分けます。

例: `StringUtility` を継承してメソッドを追加する

```csharp
public class MyStringUtility : StringUtility
{
    protected MyStringUtility()
    {
    }

    public static string LeftOrEmpty(string value, int length)
    {
        return DefaultIfEmpty(Left(value, length), string.Empty);
    }
}
```

例: `ExcelFile` を継承して、派生クラスのインスタンスを開く

```csharp
public class MyExcelFile : ExcelFile
{
    protected MyExcelFile(object application, object workbook)
        : base(application, workbook)
    {
    }

    public static new MyExcelFile Open(string path, bool readOnly)
    {
        return Open(path, readOnly, (app, book) => new MyExcelFile(app, book));
    }

    public override void Save()
    {
        // 保存前の処理を追加する
        base.Save();
    }
}
```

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
| `Assert.IsInheritable` | クラスが継承を前提にした作りか（sealed・static class でなく、公開するインスタンス メンバーが virtual か）の確認 |

テストはすべて STA スレッドで実行するので、Windows フォームのコントロールもそのまま扱えます。Visual Studio のテスト エクスプローラーには表示されません。

## GitHub Actions

プルリクエストと `main` への push で、ビルド（C# 5.0、警告はエラー扱い）とテストを実行します。ランナーに .NET Framework 4.5 の Targeting Pack が無いため、CI でだけ NuGet から参照アセンブリを取得しています。実行結果の Artifacts から、ビルドしたライブラリ（`CSharpSamples`）とテスト結果（`TestResults`）をダウンロードできます。
