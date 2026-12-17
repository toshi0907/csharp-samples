# OutlookClient

Outlook を COM（遅延バインディング）で操作し、件名でのメール検索、メールの送信・下書き保存、添付ファイルの保存を行うクラスです。検索結果は [OutlookMailInfo](#outlookmailinfo) で返します。

ソース: [OutlookClient.cs](OutlookClient.cs)（`OutlookMailInfo` クラスも同じファイルに含みます）

バージョン: 2.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## 前提と注意点

- Outlook がインストールされ、プロファイルが設定されている必要があります。Office の相互運用アセンブリ（PIA）は参照しないので、Outlook のバージョンに依存しません。
- コンストラクターは Outlook に接続し、起動していなければ起動します。
- `Dispose()` は COM オブジェクトを解放するだけで、Outlook 自体は終了しません（利用者が使っている可能性があるため）。
- ウイルス対策ソフトの状態によっては、差出人のアドレスや本文の取得、メールの送信時に Outlook のセキュリティ警告が表示されます。
- 破棄後にメンバーを呼ぶと `ObjectDisposedException` になります。

## コンストラクターと破棄

| メンバー | 説明 |
| --- | --- |
| `OutlookClient()` | Outlook に接続します。Outlook が無い場合は `InvalidOperationException` |
| `static bool IsInstalled()` | Outlook がインストールされている場合は true を返します |
| `void Dispose()` | COM オブジェクトを解放します。Outlook は終了しません |
| `const int DefaultMaxCount` | 検索で取得する件数の既定値（100） |

## メソッド（検索）

### SearchBySubject(string keyword)

既定の受信トレイから、件名に `keyword` を含むメールを検索します（大文字と小文字は区別しません）。受信日時の新しい順に最大 `DefaultMaxCount` 件を返します。`keyword` が null の場合は `ArgumentNullException`、空文字列の場合は `ArgumentException`。

### SearchBySubject(string keyword, string folderPath, bool includeSubFolders, bool exactMatch, int maxCount)

フォルダを指定して件名でメールを検索し、受信日時の新しい順に最大 `maxCount` 件を返します。

- `folderPath`: null の場合は既定の受信トレイ。`\\` で始まる場合は完全なパス（例: `\\user@example.com\受信トレイ\案件`）、それ以外は既定の受信トレイからの相対パス（例: `案件\2024`）です。フォルダが見つからない場合は `ArgumentException`。
- `includeSubFolders`: true の場合はサブフォルダも検索します。予定表や連絡先などメール以外のフォルダは検索しません（その下のサブフォルダは検索します）。
- `exactMatch`: true の場合は件名が完全に一致するメールだけ、false の場合は部分一致です。
- `maxCount`: 1 未満の場合は `ArgumentOutOfRangeException`。
- 会議出席依頼や配信不能レポートなど、メール以外のアイテムは結果に含めません。

## メソッド（送信と下書き）

`to` は宛先で、複数の場合は `;` で区切ります。`cc` は不要なら null または空文字列、`attachmentPaths` は不要なら null です。本文はテキスト形式です。`to`・`subject`・`body` が null の場合は `ArgumentNullException`、`to` が空文字列の場合は `ArgumentException`、添付するファイルが無い場合は `FileNotFoundException` を投げます。

| メソッド | 説明 |
| --- | --- |
| `void SendMail(string to, string subject, string body)` | メールを送信します |
| `void SendMail(string to, string cc, string subject, string body, IEnumerable<string> attachmentPaths)` | CC と添付ファイルを指定してメールを送信します |
| `string SaveDraft(string to, string cc, string subject, string body, IEnumerable<string> attachmentPaths)` | 送信せずに下書きフォルダに保存し、下書きの EntryID を返します |

## メソッド（添付ファイル）

### SaveAttachments(OutlookMailInfo mail, string directory)

メールの添付ファイルをすべてフォルダに保存し、保存したファイルのフルパスの一覧を返します。

- フォルダが無ければ作成します。
- 同じ名前のファイルがある場合は `名前 (2).拡張子` のように番号を付けて保存します。ファイル名に使えない文字は `_` に置き換えます。
- `mail` は `SearchBySubject` などで取得したメール（`EntryId` と `StoreId` でメールを特定します）。引数が null の場合や `mail.EntryId` が空の場合は例外を投げます。

## 静的メソッド（Outlook 不要）

| メソッド | 説明 |
| --- | --- |
| `string BuildSubjectFilter(string keyword, bool exactMatch)` | `Items.Restrict` に渡す、件名で絞り込む DASL 形式のフィルターを作ります（例: `@SQL="urn:schemas:httpmail:subject" LIKE '%請求書%'`）。DASL では `%` をエスケープできないため、`keyword` に `%` が含まれると余分なメールも一致します。結果は `SubjectMatches` で確認し直してください（`SearchBySubject` は確認し直しています） |
| `bool SubjectMatches(string subject, string keyword, bool exactMatch)` | 件名が検索条件に一致するかどうかを判定します（大文字と小文字は区別しません）。`subject` が null の場合は空文字列として扱います |
| `string[] SplitFolderPath(string folderPath)` | Outlook のフォルダ パスをフォルダ名の配列に分割します。例: `\\user@example.com\受信トレイ\案件` → `{ "user@example.com", "受信トレイ", "案件" }`。空の要素は含みません |

## 使用例

```csharp
if (!OutlookClient.IsInstalled())
{
    return;
}

using (var outlook = new OutlookClient())
{
    // 受信トレイの「案件」フォルダ以下から、件名に「請求書」を含むメールを 20 件まで探す
    IList<OutlookMailInfo> mails = outlook.SearchBySubject("請求書", @"案件", true, false, 20);
    foreach (OutlookMailInfo mail in mails)
    {
        Console.WriteLine(mail); // 2024/04/01 09:30 請求書の送付
        IList<string> files = outlook.SaveAttachments(mail, @"C:\data\invoices");
    }

    // 添付ファイル付きで送信する
    outlook.SendMail(
        "a@example.com;b@example.com",
        null,
        "月次報告",
        "月次報告を送ります。",
        new[] { @"C:\data\report.pdf" });

    // 下書きとして保存する
    string entryId = outlook.SaveDraft("a@example.com", null, "確認のお願い", "本文", null);
}
```

## 継承して使う

検索や送信の処理を差し替えたり、メールの情報に項目を追加したりできます。派生クラスでは次のメンバーも使えます。

| メンバー | 説明 |
| --- | --- |
| `OutlookClient(object application, object session)` | `protected` コンストラクター。取得済みの Outlook.Application と MAPI の NameSpace を使います。渡した COM オブジェクトは `Dispose()` で解放されます |
| `object Application` / `object Session` | Outlook.Application と MAPI の NameSpace の COM オブジェクト |
| `bool IsDisposed` / `void ThrowIfDisposed()` | 破棄済みかどうかの確認 |
| `virtual void Dispose(bool disposing)` | 解放処理。override して最後に `base.Dispose(disposing)` を呼びます |
| `virtual void SearchFolder(...)` / `virtual void SearchItems(...)` | フォルダ（とサブフォルダ）、1 つのフォルダからの検索 |
| `virtual OutlookMailInfo CreateMailInfo()` / `virtual OutlookMailInfo ToMailInfo(object item, string subject, string folderPath, string storeId)` | メールの情報の作成。`OutlookMailInfo` の派生クラスを使う場合に override します |
| `virtual string GetSenderEmailAddress(object item)` | 差出人のメール アドレス。Exchange のユーザーは取得できれば SMTP アドレスにします |
| `virtual object CreateMail(...)` | 宛先・件名・本文・添付ファイルを設定した MailItem を作ります（送信も保存もしません） |
| `virtual object GetFolder(string folderPath)` / `virtual object FindChildFolder(object parent, string name, string folderPath)` / `virtual object GetItem(OutlookMailInfo mail)` | フォルダ・メールの COM オブジェクトの取得 |
| `virtual string ToSafeFileName(string fileName)` / `virtual string MakeUniquePath(string path)` | 添付ファイルの保存先の名前の作成 |
| `static object GetProperty(...)` / `SetProperty(...)` / `Invoke(...)` / `ReleaseComObject(...)` | COM の呼び出しと解放 |

COM オブジェクトを返すメソッドの戻り値は、使い終わったら `ReleaseComObject` で解放します。

```csharp
public class MyMailInfo : OutlookMailInfo
{
    public virtual string Categories { get; set; }
}

public class MyOutlookClient : OutlookClient
{
    protected override OutlookMailInfo CreateMailInfo()
    {
        return new MyMailInfo();
    }

    protected override OutlookMailInfo ToMailInfo(object item, string subject, string folderPath, string storeId)
    {
        var info = (MyMailInfo)base.ToMailInfo(item, subject, folderPath, storeId);
        info.Categories = (string)GetProperty(item, "Categories");
        return info;
    }
}
```

## OutlookMailInfo

`OutlookClient` で取得したメールの情報を表すクラスです。

### プロパティ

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

### メソッド

#### ToString()

受信日時と件名を `"yyyy/MM/dd HH:mm 件名"` の形式で返します。

### 使用例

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

### 継承して使う

項目を追加する場合は派生クラスを作り、`OutlookClient` の `CreateMailInfo` と `ToMailInfo` を override して値を設定します（上の「継承して使う」を参照）。

```csharp
public class MyMailInfo : OutlookMailInfo
{
    public virtual string Categories { get; set; }
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 2.0.0 | 2026-12-18 | 仕様変更: 名前空間を `CSharpSamples` から `CommonUtil` に変更（型名・メンバーは変更なし）。`using CSharpSamples;` や `CSharpSamples.OutlookClient` のような完全修飾名で参照している箇所は、そのままではビルドエラーになるため `CommonUtil` に書き換える。 |
| 1.0.0 | 2026-12-17 | 更新履歴の記録を開始（この時点の内容を 1.0.0 とする）。 |
