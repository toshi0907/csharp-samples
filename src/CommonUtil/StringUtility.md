# StringUtility

文字列を扱うメソッドを提供します。先頭・末尾の切り出し、省略記号付きの切り詰め、行分割、全角・半角の変換、ファイル名に使えない文字の置換などを、null や短い文字列でも例外を出さずに扱えます。変換する文字の種類は、同じファイルにある [`CharacterWidthTargets`](#characterwidthtargets) 列挙型で指定します。

ソース: [StringUtility.cs](StringUtility.cs)

バージョン: 2.1.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## メソッド

すべて `public static` です。

### Left(string value, int length)

文字列の先頭から `length` 文字を取り出します。

- `value` が null の場合は null、`length` 文字以下の場合はそのまま返します。
- `length` が負の場合は `ArgumentOutOfRangeException`。

### Right(string value, int length)

文字列の末尾から `length` 文字を取り出します。null や短い文字列の扱いと例外は `Left` と同じです。

### Truncate(string value, int maxLength, string ellipsis)

文字列が `maxLength` 文字を超える場合に切り詰め、末尾に `ellipsis`（省略記号）を付けます。結果は省略記号を含めて `maxLength` 文字以内です。

- `value` が null の場合は null、`maxLength` 文字以下の場合はそのまま返します。
- `ellipsis` が null の場合は `ArgumentNullException`。
- `maxLength` が `ellipsis` の長さより小さい場合は `ArgumentOutOfRangeException`。

### Truncate(string value, int maxLength)

省略記号を「…」にした `Truncate` です。`maxLength` は 1 以上を指定します。

### SplitLines(string value)

文字列を行に分割します。改行コードは CR LF、CR、LF のいずれにも対応します。`value` が null または空文字列の場合は空の配列を返します。

### DefaultIfEmpty(string value, string defaultValue)

`value` が null または空文字列の場合は `defaultValue` を、それ以外は `value` を返します。

### ToHalfWidth(string value)

全角の英数字・記号・空白・カタカナをすべて半角に変換します。`ToHalfWidth(value, CharacterWidthTargets.All)` と同じです。

### ToHalfWidth(string value, CharacterWidthTargets targets)

`targets` で指定した種類の全角の文字を半角に変換します。

- 濁点・半濁点の付いたカタカナは 2 文字に分けます（`ガ` → `ｶﾞ`、`パ` → `ﾊﾟ`）。このため、結果は元の文字列より長くなることがあります。
- 対応する半角の文字が無いもの（ひらがな、漢字、`ヰ`・`ヱ`・`ヵ`・`ヶ`・`ヮ` など）と、`targets` に含まれない種類の文字は、そのまま残します。
- `value` が null の場合は null、空文字列の場合は空文字列を返します。
- `targets` が定義されていない値を含む場合は `ArgumentOutOfRangeException`（`value` が null や空文字列でも同じ）。

### ToFullWidth(string value)

半角の英数字・記号・空白・カタカナをすべて全角に変換します。`ToFullWidth(value, CharacterWidthTargets.All)` と同じです。

### ToFullWidth(string value, CharacterWidthTargets targets)

`targets` で指定した種類の半角の文字を全角に変換します。

- 半角カタカナの直後に半角の濁点・半濁点がある場合は 1 文字にまとめます（`ｶﾞ` → `ガ`、`ﾊﾟ` → `パ`）。まとめられない濁点・半濁点は、単独の `゛`・`゜` に変換します（`ｱﾞ` → `ア゛`）。
- タブや改行などの制御文字は変換しません。
- null・空文字列の扱いと例外は `ToHalfWidth` と同じです。

### ReplaceInvalidFileNameChars(string fileName)

ファイル名に使えない文字を `_` に置換します。`ReplaceInvalidFileNameChars(fileName, '_')` と同じです。

### ReplaceInvalidFileNameChars(string fileName, char replacement)

Windows のファイル名に使えない文字を `replacement` に置換します。`fileName` にはファイル名だけを渡します（パスを渡すと、区切りの `\` や `/` も置換します）。

| 対象 | 動作 | 例（`_` の場合） |
| --- | --- | --- |
| `\ / : * ? " < > \|` と制御文字（U+0000～U+001F） | 1 文字ずつ置換する | `a/b:c` → `a_b_c` |
| 末尾のピリオドと半角空白 | 連続する分をすべて 1 文字ずつ置換する（途中や先頭のものは残す） | `a. .` → `a___` |
| 予約名（`CON`・`PRN`・`AUX`・`NUL`・`CONIN$`・`CONOUT$`・`COM1`～`COM9`・`LPT1`～`LPT9`・`COM¹`～`COM³`・`LPT¹`～`LPT³`） | 元の名前が分かるように、先頭に `replacement` を付ける。大文字・小文字は区別せず、拡張子が付いたものも対象にする | `CON` → `_CON`、`nul.txt` → `_nul.txt` |

- `fileName` が null の場合は null、空文字列の場合は空文字列を返します（空文字列はファイル名には使えないので、必要なら `DefaultIfEmpty` で補います）。
- `replacement` にファイル名に使えない文字、ピリオド、半角空白を指定した場合は `ArgumentException`（`fileName` が null や空文字列でも同じ）。
- ファイル名の長さの上限は確認しません。異なるファイル名が同じ結果になることがあります（`a/b` と `a:b` など）。

## CharacterWidthTargets

全角・半角の変換の対象にする文字の種類を表す列挙型です。`|` で組み合わせて指定できます。

| 値 | 対象 |
| --- | --- |
| `None` | 何も変換しない |
| `Alphanumeric` | 英字と数字（`Ａ`～`Ｚ`・`ａ`～`ｚ`・`０`～`９` と `A`～`Z`・`a`～`z`・`0`～`9`） |
| `Symbol` | ASCII の記号（`！` と `!`、`～` と `~`、`＼` と `\` など）、句読点・かぎ括弧・中点（`。「」、・` と `｡｢｣､･`）、`￠￡￢￣￤￥￦` と `¢£¬¯¦¥₩` |
| `Space` | 全角空白（U+3000）と半角空白（U+0020） |
| `Katakana` | カタカナ、長音記号（`ー` と `ｰ`）、濁点・半濁点（`゛゜` と `ﾞﾟ`） |
| `All` | 上のすべて |

- `￥` は円記号 `¥`（U+00A5）と対応します。`\`（U+005C）と対応するのは `＼` です。
- 見た目が似た別の文字（波ダッシュ `〜` U+301C、マイナス記号 `−` U+2212、引用符 `“”‘’` など）は変換しません。
- 濁点が結合文字（U+3099・U+309A）で分かれている文字列は、先に `value.Normalize()` で 1 文字にまとめてから渡します。

## 使用例

```csharp
string left = StringUtility.Left("ABCDE", 3);               // "ABC"
string right = StringUtility.Right("ABCDE", 2);             // "DE"
string shortText = StringUtility.Truncate("ABCDEFG", 5);    // "ABCD…"
string dots = StringUtility.Truncate("ABCDEFG", 5, "...");  // "AB..."
string[] lines = StringUtility.SplitLines("1行目\r\n2行目\n3行目"); // { "1行目", "2行目", "3行目" }
string name = StringUtility.DefaultIfEmpty(input, "(未入力)");

string half = StringUtility.ToHalfWidth("ＡＢＣ　１２３！ガ");     // "ABC 123!ｶﾞ"
string full = StringUtility.ToFullWidth("ABC 123!ｶﾞ");              // "ＡＢＣ　１２３！ガ"

// 英数字と空白だけを半角にする（カタカナと記号は全角のまま）
string code = StringUtility.ToHalfWidth(
    "Ａ－１　カナ", CharacterWidthTargets.Alphanumeric | CharacterWidthTargets.Space); // "A－1 カナ"

// 半角カタカナだけを全角にする
string kana = StringUtility.ToFullWidth("ABC ﾃｽﾄ", CharacterWidthTargets.Katakana); // "ABC テスト"

string fileName = StringUtility.ReplaceInvalidFileNameChars("見積書: 2026/12.xlsx");      // "見積書_ 2026_12.xlsx"
string hyphen = StringUtility.ReplaceInvalidFileNameChars("見積書: 2026/12.xlsx", '-');   // "見積書- 2026-12.xlsx"
```

## 継承して使う

インスタンスは作れませんが、継承してメソッドを追加できます。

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

派生クラスでは、次の `protected static` のメソッドも使えます。

| メソッド | 内容 |
| --- | --- |
| `AppendHalfWidth(StringBuilder builder, char c, CharacterWidthTargets targets)` | 1 文字を半角に変換して `builder` に追加する（濁点・半濁点付きのカタカナは 2 文字になる）。`builder` が null の場合は `ArgumentNullException` |
| `ToFullWidthChar(char c, CharacterWidthTargets targets)` | 1 文字を全角に変換する。対象でない場合は `c` をそのまま返す |
| `TryCombineHalfKatakana(char c, char mark, out char combined)` | 半角カタカナと半角の濁点・半濁点を全角の 1 文字にまとめる。まとめられない場合は false を返す |
| `GetHalfWidthCharType(char c)` | 半角の文字の種類を返す。全角に変換できる半角の文字でない場合は `None` |
| `IsInvalidFileNameChar(char c)` | ファイル名に使えない文字かどうか（末尾のピリオド・空白は含まない） |
| `IsInvalidFileNameEnd(char c)` | ファイル名の末尾に使えない文字（ピリオドと半角空白）かどうか |
| `IsReservedFileName(string fileName)` | 予約名（拡張子付きを含む）かどうか。null と空文字列は false |

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 2.1.0 | 2026-12-25 | 全角・半角を変換する `ToHalfWidth`・`ToFullWidth` と、対象の文字の種類を指定する `CharacterWidthTargets` 列挙型、ファイル名に使えない文字を置換する `ReplaceInvalidFileNameChars` を追加。派生クラス用の `protected` メソッドも追加。既存のメソッドの動作は変更なし。 |
| 2.0.0 | 2026-12-18 | 仕様変更: 名前空間を `CSharpSamples` から `CommonUtil` に変更（型名・メンバーは変更なし）。`using CSharpSamples;` や `CSharpSamples.StringUtility` のような完全修飾名で参照している箇所は、そのままではビルドエラーになるため `CommonUtil` に書き換える。 |
| 1.0.0 | 2026-12-17 | 更新履歴の記録を開始（この時点の内容を 1.0.0 とする）。 |
