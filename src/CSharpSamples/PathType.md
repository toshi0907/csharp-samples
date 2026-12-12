# PathType

[PathTypeUtility](PathTypeUtility.md) の `GetPathType` で判定した文字列の種類を表す列挙型です。

ソース: [PathType.cs](PathType.cs)

## 値

| 値 | 数値 | 説明 |
| --- | --- | --- |
| `None` | 0 | URL・ファイル・フォルダのどれにも当たらない（存在しないパスや空文字列など） |
| `Url` | 1 | URL（http、https、ftp） |
| `File` | 2 | 存在するファイル |
| `Directory` | 3 | 存在するフォルダ |

## 使用例

```csharp
switch (PathTypeUtility.GetPathType(text))
{
    case PathType.Url:
        Process.Start(text);
        break;
    case PathType.File:
        OpenFile(text);
        break;
    case PathType.Directory:
        OpenFolder(text);
        break;
    default:
        MessageBox.Show("URL・ファイル・フォルダのどれでもありません。");
        break;
}
```
