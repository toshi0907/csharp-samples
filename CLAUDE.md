# CLAUDE.md

汎用的な機能を集めた C# ライブラリのリポジトリ。詳細は README.md の「運用ルール」を参照。

## 必ず守ること

- Visual Studio 2013 でビルドできること。
  - C# 5.0 の構文だけを使う。`?.`、`$"..."`、`nameof`、式形式メンバー（`=>`）、自動プロパティ初期化子、`using static`、タプル、パターンマッチング、`out var`、ローカル関数などは使わない。
  - .NET Framework 4.5 の API だけを使う（例: `DateTimeOffset.ToUnixTimeSeconds` は 4.6 からなので使えない）。
  - csproj と sln は旧形式（ToolsVersion 12.0）のまま。SDK 形式にしない。
- 1 クラス 1 ファイル。ファイル名 = クラス名。`src/CSharpSamples` 直下に置き（フラット）、名前空間は `CSharpSamples`。
- クラスを追加・削除したら `src/CSharpSamples/CSharpSamples.csproj` の `<Compile Include>` を更新する（アルファベット順）。
- NuGet パッケージは使わない（ライブラリ本体もテストも）。CI（GitHub Actions）での参照アセンブリの取得にだけ NuGet を使ってよい。
- テストは `tests/CSharpSamples.Tests/<クラス名>Tests.cs` に書き、`CSharpSamples.Tests.csproj` にも登録する。NUnit ではなく、同じプロジェクトにある自前の簡易テストランナー（`[Test]`、`[TestCase]`、`[SetUp]`、`[TearDown]`、`Assert`）を使う。テスト クラスは public にする。使えるアサーションは `Assert.cs` にあるものだけ。足りなければ `Assert.cs` に追加する。
- Windows フォームのコントロールも同じライブラリにフラットに置く。テストはすべて STA スレッドで実行される。保護メンバーはテスト内の派生クラスから呼ぶ。
- クラスは継承して使うことを前提にする（詳細は README.md の「継承を前提にした設計」）。
  - `sealed` と `static class` は使わない。静的メソッドだけのクラスは `public class` + 引数なしの `protected` コンストラクターにし、メソッドは `public static` のままにする。
  - 公開するインスタンス メソッド・プロパティは `virtual`。派生クラスで使う・差し替える内部処理は `protected`（インスタンスなら `protected virtual`）、補助の静的メソッドは `protected static`。フィールドは `private` のまま、必要なら `protected` プロパティで公開する。
  - コンストラクターから `virtual` メンバーを呼ばない。
  - 静的ファクトリ メソッドを持つクラスは `protected` コンストラクターと、派生クラスを作れる `protected static` のジェネリック版を用意する。
  - `IDisposable` は Dispose パターン（`protected virtual void Dispose(bool disposing)`、`protected bool IsDisposed`、`protected void ThrowIfDisposed()`）。
  - 継承できることを確認するテスト（テスト内の派生クラス）を書く。
- 公開メンバーには日本語の XML ドキュメントコメントを書く。コメントは簡潔にする（`<summary>`・`<param>`・`<returns>` は 1 文。`<remarks>`・`<example>`・`<exception>` は書かない）。
- クラスごとに `src/CSharpSamples/<ファイル名>.md` を作り、クラスの説明（メソッド・プロパティの説明、null や例外などの動作を含む）と使用例を書く。詳しい説明はコメントではなくこのファイルに書く（詳細は README.md の「ドキュメント」）。
- 新しいクラスを追加したら README.md の「収録クラス」の表に、ドキュメントへのリンク付きで追記する。クラスやメソッドを変更したらドキュメントも更新する。
- `.cs` ファイルは BOM 付き UTF-8。

## ビルドとテスト

CI（`.github/workflows/build.yml`、Windows）で csproj の登録漏れとドキュメントの有無を確認し、msbuild によるビルドを行い、テスト プロジェクトのコンソール アプリ（`CSharpSamples.Tests.exe`）を実行してテストする。失敗があると終了コードが 1 になる。
