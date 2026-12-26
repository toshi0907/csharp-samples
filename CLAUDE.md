# CLAUDE.md

汎用的な機能を集めた C# ライブラリのリポジトリ。詳細は README.md の「運用ルール」を参照。

## 必ず守ること

- Visual Studio 2013 でビルドできること。
  - C# 5.0 の構文だけを使う。`?.`、`$"..."`、`nameof`、式形式メンバー（`=>`）、自動プロパティ初期化子、`using static`、タプル、パターンマッチング、`out var`、ローカル関数などは使わない。
  - .NET Framework 4.5 の API だけを使う（例: `DateTimeOffset.ToUnixTimeSeconds` は 4.6 からなので使えない）。
  - csproj と sln は旧形式（ToolsVersion 12.0）のまま。SDK 形式にしない。
- 各 `.cs` ファイルは他のファイルに依存させない（ファイル単体でコピーして使えるようにする。詳細は README.md の「ファイル単体で使える設計」）。
  - ライブラリ内の他のファイルにある型・メソッド（`Guard`、`FileUtility` なども含む）を使わない。標準ライブラリだけを使う。
  - 引数チェックは各ファイルに `private static` の `ThrowIfNull`・`ThrowIfNullOrEmpty`・`ThrowIfOutOfRange` を置いて行う（例外の種類とメッセージは `Guard` と同じ）。
  - CI（`scripts/Test-Standalone.ps1`）が各ファイルを単独でコンパイルして確認する。
- 1 ファイル 1 機能。関連する型（結果の列挙型、情報を表すクラスなど）は同じファイルにまとめてよい。ファイル名 = 主なクラス名。`src/CommonUtil` 直下に置き（フラット）、名前空間は `CommonUtil`。
- ファイルを追加・削除したら `src/CommonUtil/CommonUtil.csproj` の `<Compile Include>` を更新する（アルファベット順）。
- NuGet パッケージは使わない（ライブラリ本体もテストも）。CI（GitHub Actions）での参照アセンブリの取得にだけ NuGet を使ってよい。
- テストは `tests/CommonUtil.Tests/<ファイル名>Tests.cs` に書き（同じファイルにある型のテストも同じテスト ファイルに書く）、`CommonUtil.Tests.csproj` にも登録する。NUnit ではなく、同じプロジェクトにある自前の簡易テストランナー（`[Test]`、`[TestCase]`、`[SetUp]`、`[TearDown]`、`Assert`）を使う。テスト クラスは public にする。使えるアサーションは `Assert.cs` にあるものだけ。足りなければ `Assert.cs` に追加する。
- Windows フォームのコントロールも同じライブラリにフラットに置く。テストはすべて STA スレッドで実行される。保護メンバーはテスト内の派生クラスから呼ぶ。
- クラスは継承して使うことを前提にする（詳細は README.md の「継承を前提にした設計」）。
  - `sealed` と `static class` は使わない。静的メソッドだけのクラスは `public class` + 引数なしの `protected` コンストラクターにし、メソッドは `public static` のままにする。
  - 公開するインスタンス メソッド・プロパティは `virtual`。派生クラスで使う・差し替える内部処理は `protected`（インスタンスなら `protected virtual`）、補助の静的メソッドは `protected static`（引数チェックの補助メソッドだけは `private static`）。フィールドは `private` のまま、必要なら `protected` プロパティで公開する。
  - コンストラクターから `virtual` メンバーを呼ばない。
  - 静的ファクトリ メソッドを持つクラスは `protected` コンストラクターと、派生クラスを作れる `protected static` のジェネリック版を用意する。
  - `IDisposable` は Dispose パターン（`protected virtual void Dispose(bool disposing)`、`protected bool IsDisposed`、`protected void ThrowIfDisposed()`）。
  - 継承できることを確認するテスト（テスト内の派生クラス）を書く。
- 公開メンバーには日本語の XML ドキュメントコメントを書く。コメントは簡潔にする（`<summary>`・`<param>`・`<returns>` は 1 文。`<remarks>`・`<example>`・`<exception>` は書かない）。
- ドキュメントは `doc` に HTML で書く（Markdown では書かない）。`.cs` ファイルごとに `doc/src/<ファイル名>/index.html` を作り（複数の型があるファイルは型ごとに見出しを作る）、クラスの説明（メソッド・プロパティの説明、null や例外などの動作を含む）と使用例を書く。詳しい説明はコメントではなくこのファイルに書く。既存のページをコピーして作り、XML として読み込めるように書く（詳細は README.md の「ドキュメント」）。
- 新しいファイルを追加したら `doc/src/index.html` と README.md の「収録クラス」の表に、ドキュメントへのリンク付きで追記する。クラスやメソッドを変更したらドキュメントも更新する。
- 既存のメンバーの仕様（戻り値、引数の意味、null や例外の扱い、既定値、副作用など）を変えるときは、同じ名前のまま動作を変えない。新しい名前（または別の引数）のメンバーを作って古いものは削除し、利用者がそのままではビルドできないようにする（古いものを残すなら `[Obsolete("…", true)]` を付ける）。ただし、不具合の修正などでビルドエラーにできない場合は同じ名前のまま直してよく、その場合はドキュメントの「更新履歴」に変更前と変更後の動作を具体的に書く。詳細は README.md の「仕様変更の書き換え方」。
- `.cs` ファイルはファイルごとにバージョン（`メジャー.マイナー.パッチ`）を付ける（詳細は README.md の「バージョン管理と更新履歴」）。
  - `.cs` を変更したら、1 行目の `// バージョン: x.y.z（…）`、ドキュメントの「バージョン:」の行を上げ、ドキュメント末尾の「更新履歴」（`<h2 id="history">`）の表の先頭に行（バージョン・日付・変更点）を追加する。
  - 仕様変更・削除はメジャー、機能の追加はマイナー、後方互換のある修正はパッチを上げる。ドキュメントだけの変更では上げない。
  - 新しいファイルは `1.0.0` から始める。
- `.cs` ファイルは BOM 付き UTF-8。
- アプリは `app/<アプリ名>` に、アプリごとに独立したプロジェクトで置く（詳細は app/README.md）。可能なら `<アプリ名>.cs` の 1 ファイルで作り、`CommonUtil` はプロジェクト参照で使う。ドキュメントを `doc/app/<アプリ名>/index.html` に書き、`CommonUtil.sln`、`doc/app/index.html` と app/README.md の表に追加する。VS2013・C# 5.0・.NET Framework 4.5・NuGet なしのルールはアプリにも適用し、継承・バージョン・更新履歴・単体テストのルールは適用しない。

## ビルドとテスト

CI（`.github/workflows/build.yml`、Windows）で csproj の登録漏れ、ドキュメントの有無・リンクとバージョン・更新履歴の整合、各ファイルが単独でコンパイルできるか（他のファイルへの依存が無いか）を確認し、msbuild によるビルドを行い、テスト プロジェクトのコンソール アプリ（`CommonUtil.Tests.exe`）を実行してテストする。失敗があると終了コードが 1 になる。
