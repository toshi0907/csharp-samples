# OutlookMailInfo

[OutlookClient](OutlookClient.md) で取得したメールの情報を表すクラスです。

ソース: [OutlookMailInfo.cs](OutlookMailInfo.cs)

## プロパティ

すべて `public virtual` で、取得と設定ができます。

| プロパティ | 型 | 説明 |
| --- | --- | --- |
| `EntryId` | `string` | メールの EntryID。`StoreId` と組み合わせてメールを特定する（`OutlookClient.SaveAttachments` などで使う） |
| `StoreId` | `string` | メールのあるストア（メールボックスや PST ファイル）の StoreID |
| `FolderPath` | `string` | メールのあるフォルダのパス（例: `\\user@example.com\受信トレイ`） |
| `Subject` | `string` | 件名 |
| `SenderName` | `string` | 差出人の表示名 |
| `SenderEmailAddress` | `string` | 差出人のメール アドレス。Exchange のユーザーの場合は、取得できれば SMTP アドレス |
| `To` | `string` | 宛先（To）の表示名。`;` 区切り |
| `Cc` | `string` | CC の表示名。`;` 区切り |
| `ReceivedTime` | `DateTime` | 受信日時 |
| `Body` | `string` | 本文（テキスト形式） |
| `AttachmentCount` | `int` | 添付ファイルの数 |

## メソッド

### ToString()

受信日時と件名を `"yyyy/MM/dd HH:mm 件名"` の形式で返します。

## 使用例

```csharp
using (var outlook = new OutlookClient())
{
    foreach (OutlookMailInfo mail in outlook.SearchBySubject("請求書"))
    {
        Console.WriteLine("{0} {1} <{2}>", mail.ReceivedTime, mail.SenderName, mail.SenderEmailAddress);
        if (mail.AttachmentCount > 0)
        {
            outlook.SaveAttachments(mail, @"C:\data\attachments");
        }
    }
}
```

## 継承して使う

項目を追加する場合は派生クラスを作り、`OutlookClient` の `CreateMailInfo` と `ToMailInfo` を override して値を設定します（[OutlookClient](OutlookClient.md) の「継承して使う」を参照）。

```csharp
public class MyMailInfo : OutlookMailInfo
{
    public virtual string Categories { get; set; }
}
```
