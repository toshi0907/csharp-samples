# AssemblyUtility

アセンブリの情報を取得するメソッドを提供します。ビルド日時を文字列で取得できます。

ソース: [AssemblyUtility.cs](AssemblyUtility.cs)

バージョン: 1.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## メソッド

記載のないものは `public static` です。

| メソッド | 説明 |
| --- | --- |
| `GetBuildDateString()` | ビルド日付を `yyyyMMdd` 形式の文字列で返す（例: `20261224`） |
| `GetBuildDateTimeString()` | ビルド日時を `yyyyMMdd_HHmm_ss` 形式の文字列で返す（例: `20261224_0156_07`） |
| `GetBuildDateTime()`（`protected static`） | ビルド日時を `DateTime`（ローカル時刻）で返す。派生クラスで別の形式にする場合に使う |

- ビルド日時には、アセンブリのファイル（`.dll` / `.exe`）の**最終書き込み日時**を使います。ビルド後に署名などでファイルが書き換えられた場合や、最終書き込み日時を引き継がない方法で配置した場合は、その日時になります。
- 対象は、**`AssemblyUtility` が含まれるアセンブリ**（`Assembly.GetExecutingAssembly()`）です。`CommonUtil.dll` を参照して使うと `CommonUtil.dll` のビルド日時になります。アプリケーション自身のビルド日時を取得するには、`AssemblyUtility.cs` をアプリケーションのプロジェクトにコピーして使います。
- 日時はローカル時刻です。現在のカルチャ（和暦など）に関係なく、西暦で返します。
- バイト配列から読み込んだアセンブリなど、ファイルの場所が無い場合は `ArgumentException` を投げます。

## 使用例

```csharp
Console.WriteLine("ビルド日付: " + AssemblyUtility.GetBuildDateString());     // ビルド日付: 20261224
Console.WriteLine("ビルド日時: " + AssemblyUtility.GetBuildDateTimeString()); // ビルド日時: 20261224_0156_07
```

## 継承して使う

インスタンスは作れませんが、継承してメソッドを追加できます。

```csharp
public class MyAssemblyUtility : AssemblyUtility
{
    protected MyAssemblyUtility()
    {
    }

    // 別の形式で返す
    public static string GetBuildDateWithSlash()
    {
        return GetBuildDateTime().ToString("yyyy'/'MM'/'dd", CultureInfo.InvariantCulture);
    }
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 1.0.0 | 2026-12-24 | 新規作成。 |
