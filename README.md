# csharp-samples

C# の Windows フォーム（.NET Framework 4.8）サンプル集です。

## 構成

| パス | 内容 |
| --- | --- |
| `src/HelloForms` | サンプルアプリ |
| `tests/HelloForms.Tests` | 単体テスト（MSTest） |
| `scripts/Capture-Screenshot.ps1` | 画面を操作して画像を保存 |
| `.github/workflows/build.yml` | ビルド、テスト、画面の画像保存 |

## ローカルでの実行（Windows）

.NET SDK、または .NET デスクトップ開発を入れた Visual Studio が必要です。

```
dotnet test tests/HelloForms.Tests -c Release
dotnet run --project src/HelloForms
```

## GitHub Actions

プルリクエストと `main` への push で実行されます。実行結果の Artifacts から、画面の画像（`screenshots`）とビルドしたアプリ（`HelloForms`）をダウンロードできます。
