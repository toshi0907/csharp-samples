# CLAUDE.md

汎用的な機能を集めた C# ライブラリのリポジトリ。詳細は README.md の「運用ルール」を参照。

## 必ず守ること

- Visual Studio 2013 でビルドできること。
  - C# 5.0 の構文だけを使う。`?.`、`$"..."`、`nameof`、式形式メンバー（`=>`）、自動プロパティ初期化子、`using static`、タプル、パターンマッチング、`out var`、ローカル関数などは使わない。
  - .NET Framework 4.5 の API だけを使う（例: `DateTimeOffset.ToUnixTimeSeconds` は 4.6 からなので使えない）。
  - csproj と sln は旧形式（ToolsVersion 12.0）のまま。SDK 形式にしない。
- 1 クラス 1 ファイル。ファイル名 = クラス名。`src/CSharpSamples` 直下に置き（フラット）、名前空間は `CSharpSamples`。
- クラスを追加・削除したら `src/CSharpSamples/CSharpSamples.csproj` の `<Compile Include>` を更新する（アルファベット順）。
- テストは `tests/CSharpSamples.Tests/<クラス名>Tests.cs` に NUnit 3 で書き、`CSharpSamples.Tests.csproj` にも登録する。
- Windows フォームのコントロールも同じライブラリにフラットに置く。テストクラスには `[Apartment(ApartmentState.STA)]` を付け、保護メンバーはテスト内の派生クラスから呼ぶ。
- 公開メンバーには日本語の XML ドキュメントコメントを書く。
- 新しいクラスを追加したら README.md の「収録クラス」の表に追記する。
- `.cs` ファイルは BOM 付き UTF-8。

## ビルドとテスト

CI（`.github/workflows/build.yml`、Windows）で msbuild によるビルドと nunit3-console によるテストを行う。
