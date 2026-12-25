# IniFile

INI 形式の設定ファイルを読み書きします。セクションとキーを指定した値の取得と設定、一覧の取得、削除ができます。保存するときは、元のファイルのコメント行・空行・並び順を維持します。

ソース: [IniFile.cs](IniFile.cs)

バージョン: 1.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## ファイルの形式

```ini
; コメント
共通のキー=値

[Window]
Title=設定画面
Width = 800
Prefix="  前後に空白がある値  "
```

| 項目 | 動作 |
| --- | --- |
| セクション | `[名前]` の行から、次の見出しの前までです。`]` の後の文字は無視します。最初の見出しより前にあるキーのセクション名は空文字列（`""`）です |
| キーと値 | 行の最初の `=` で分けます。前後の空白は取り除きます。値に `=` を含められます |
| コメント行 | 先頭（空白を除く）が `;` か `#` の行です。**値の後ろにはコメントを書けません**（`a=1 ; 説明` の値は `1 ; 説明` です） |
| 引用符 | 値の全体が `"` で囲まれている場合は、外側の 1 組を取り除きます |
| 大文字と小文字 | セクション名とキーは区別しません |
| 重複 | 同じ名前のセクションは 1 つのセクションとして扱います。同じキーが複数ある場合は、最初のものを取得・変更します |
| どれにも当たらない行 | 無視します（保存時は元のまま残します） |

## 動作と注意点

- 値を設定してもファイルには書き込みません。`Save` を呼んだときに保存します。
- 既にあるキーの値を変えると、値の部分だけを書き換えます。同じ値を設定した場合は何も変えません。変更していない行は、空白や改行コードも含めて元のまま保存します。
- 新しいキーは、セクションの最後のキーの直後に追加します（キーが無いセクションでは見出しの直後、セクション名が空文字列の場合はファイルの先頭）。新しいセクションは、空行を挟んで末尾に追加します。
- 前後に空白がある値と、全体が `"` で囲まれた値は、`"` で囲んで保存します。読み込み直すと同じ値に戻ります。
- **改行を含む値は設定できません**（`ArgumentException`）。
- 指定した文字コードで表せない文字は、`?` などに置き換わって保存されます（.NET の `Encoding` の既定の動作）。
- 複数のスレッドから同時に使うことはできません。

## コンストラクターとプロパティ

| メンバー | 説明 |
| --- | --- |
| `IniFile()` | 空の設定を作成します |
| `Encoding Encoding` | 保存に使う文字コードを取得・設定します。初期値は BOM なしの UTF-8、`Load` で作成した場合は読み込んだファイルの文字コードです。null を設定すると `ArgumentNullException` |

## 読み込みと保存

### Load(string path) / Load(string path, Encoding encoding)

ファイルを読み込みます（`public static`）。`encoding` を省略すると UTF-8 で読み込みます。

- ファイルに BOM がある場合は、BOM から判定した文字コードを優先します。
- BOM が無いファイルを `Encoding.UTF8` で読み込むと、保存時に BOM が付きます。付けない場合は、`encoding` を省略するか `new UTF8Encoding(false)` を指定してください。
- 他のアプリが書き込み中のファイルも読めます。
- ファイルが無い場合は `FileNotFoundException`、フォルダが無い場合は `DirectoryNotFoundException`。初回の起動などでファイルが無い場合がある場合は、使用例のように `File.Exists` で確認してください。
- 引数が null の場合は `ArgumentNullException`、`path` が空文字列の場合は `ArgumentException`。

### Save(string path) / Save(string path, Encoding encoding)

ファイルに保存します。`encoding` を省略すると `Encoding` プロパティの文字コードを使います。指定した場合は、保存した後に `Encoding` プロパティもその文字コードに変わります。

- 保存先のフォルダが無ければ作成します。
- 一時ファイル（`保存先.ランダムな文字列.tmp`）に書き込んでから置き換えるので、書き込み途中の状態は残りません。
- BOM を付けるかどうかは `encoding` で決まります（`Encoding.UTF8` は BOM あり、`new UTF8Encoding(false)` は BOM なし）。
- 引数が null の場合は `ArgumentNullException`、`path` が空文字列の場合は `ArgumentException`。書き込みに失敗した場合は `IOException` などをそのまま投げます。

## 値の取得

キーが無い場合や、指定した型に変換できない場合（範囲外を含む）は、例外を投げずに `defaultValue` を返します。

| メソッド | 説明 |
| --- | --- |
| `GetString(string section, string key, string defaultValue)` | 文字列を取得します。値が空の場合は空文字列を返します（既定値ではありません）。`defaultValue` は null でもかまいません |
| `GetInt32(string section, string key, int defaultValue)` | 32 ビット整数を取得します。桁区切りや小数は変換できません |
| `GetInt64(string section, string key, long defaultValue)` | 64 ビット整数を取得します。桁区切りや小数は変換できません |
| `GetDouble(string section, string key, double defaultValue)` | 倍精度浮動小数点数を取得します。小数点は常に `.` です |
| `GetBoolean(string section, string key, bool defaultValue)` | 真偽値を取得します。`true`・`yes`・`on`・`1` は true、`false`・`no`・`off`・`0` は false です（大文字と小文字は区別しません） |

- `section` か `key` が null の場合は `ArgumentNullException`、`key` が空文字列の場合は `ArgumentException`。

## 値の設定

セクションやキーが無ければ追加します。数値はカルチャの設定の影響を受けない形式で書き込みます。

| メソッド | 説明 |
| --- | --- |
| `SetString(string section, string key, string value)` | 文字列を設定します。`value` が null の場合は `ArgumentNullException`、改行を含む場合は `ArgumentException` |
| `SetInt32(string section, string key, int value)` | 32 ビット整数を設定します |
| `SetInt64(string section, string key, long value)` | 64 ビット整数を設定します |
| `SetDouble(string section, string key, double value)` | 倍精度浮動小数点数を、読み込み直すと同じ値になる桁数で設定します |
| `SetBoolean(string section, string key, bool value)` | 真偽値を `true` か `false` で設定します |

- `section` が null の場合は `ArgumentNullException`、前後の空白・`]`・改行を含む場合は `ArgumentException`。
- `key` が null の場合は `ArgumentNullException`、空文字列の場合、前後の空白・`=`・改行を含む場合、`;`・`#`・`[` で始まる場合は `ArgumentException`。

## 一覧と削除

| メソッド | 説明 |
| --- | --- |
| `GetSectionNames()` | セクション名の一覧を、ファイルに書かれている順で返します。見出しより前にキーがある場合は空文字列も含みます |
| `GetKeys(string section)` | セクションにあるキーの一覧を、ファイルに書かれている順で返します。セクションが無い場合は空の一覧を返します |
| `ContainsSection(string section)` | セクションがあるかを返します。空文字列の場合は、見出しより前にキーがあるかを返します |
| `ContainsKey(string section, string key)` | キーがあるかを返します（値が空でも true） |
| `RemoveKey(string section, string key)` | キーの行を削除し、削除したかを返します。重複したキーもすべて削除します。説明のコメント行は残ります |
| `RemoveSection(string section)` | 見出しから次の見出しの前までを、コメント行や空行も含めて削除し、削除したかを返します。同じ名前のセクションもすべて削除します。次の見出しの直前に続くコメント行は、次のセクションの説明とみなして残します。削除する見出しより上のコメント行も残ります。空文字列の場合は、見出しより前のキーの行だけを削除します |

- 一覧は呼び出した時点のコピーです。変更しても設定には影響しません。
- 引数が null の場合は `ArgumentNullException`、`key` が空文字列の場合は `ArgumentException`。

## 使用例

```csharp
string path = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MyApp", "settings.ini");

// 初回の起動ではファイルが無いので、空の設定から始める
IniFile ini = File.Exists(path) ? IniFile.Load(path) : new IniFile();

string title = ini.GetString("Window", "Title", "無題");
int width = ini.GetInt32("Window", "Width", 800);
bool topMost = ini.GetBoolean("Window", "TopMost", false);

ini.SetInt32("Window", "Width", 1024);
ini.SetBoolean("Window", "TopMost", true);
ini.Save(path);

// すべての値を列挙する
foreach (string section in ini.GetSectionNames())
{
    foreach (string key in ini.GetKeys(section))
    {
        Console.WriteLine("[{0}] {1} = {2}", section, key, ini.GetString(section, key, ""));
    }
}

// Shift_JIS のファイルを変更し、同じ文字コードで保存する
IniFile old = IniFile.Load(@"C:\data\old.ini", Encoding.GetEncoding("shift_jis"));
old.RemoveKey("Main", "Unused");
old.Save(@"C:\data\old.ini");
```

## 継承して使う

| `protected` のメンバー | 説明 |
| --- | --- |
| `static Load<T>(string path, Encoding encoding, Func<T> factory)` | `factory` で作成した派生クラスのインスタンスにファイルを読み込みます。引数が null の場合は `ArgumentNullException`、`path` が空文字列の場合は `ArgumentException` |
| `TryGetValue(string section, string key, out string value)` | 値を文字列で取得し、キーがあるかを返します。`ContainsKey` と `Get～` はこのメソッドを使います |
| `TryParseBoolean(string text, out bool value)` | 文字列を真偽値に変換し、変換できたかを返します。`GetBoolean` で使います |
| `SetText(string text)` / `GetText()` | INI 形式の文字列を解析して内容を置き換えます／現在の内容を INI 形式の文字列で返します。`Load` と `Save` で使います |
| `WriteFile(string path, string text, Encoding encoding)` | ファイルに書き込みます。`Save` で使います |

数値と真偽値の `Set～` は `SetString` を呼びます。

```csharp
public class AppSettings : IniFile
{
    public virtual DateTime LastUsed
    {
        get
        {
            DateTime value;
            string text = GetString("App", "LastUsed", "");
            return DateTime.TryParseExact(
                text, "o", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out value) ? value : DateTime.MinValue;
        }

        set
        {
            SetString("App", "LastUsed", value.ToString("o", CultureInfo.InvariantCulture));
        }
    }

    public static new AppSettings Load(string path)
    {
        return Load(path, new UTF8Encoding(false), () => new AppSettings());
    }
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 1.0.0 | 2026-12-25 | `IniFile` を追加。 |
