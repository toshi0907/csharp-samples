# ExcelFile

Excel のブックを COM（遅延バインディング）で操作するクラスです。ブックの作成・オープン、シートの追加・削除、セルや範囲の読み書き、最終行の取得、保存、PDF 出力ができます。列番号と列名の変換など、Excel が無くても使える静的メソッドも提供します。

ソース: [ExcelFile.cs](ExcelFile.cs)

バージョン: 2.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）

## 前提と注意点

- 利用するコンピューターに Excel がインストールされている必要があります。Office の相互運用アセンブリ（PIA）は参照しないので、Excel のバージョンに依存しません。
- 1 つのインスタンスが 1 つの Excel プロセスと 1 つのブックを持ちます。Excel は非表示で起動し、警告ダイアログと画面の更新を止めます。
- 使い終わったら必ず `Dispose()` を呼んでください（`using` を推奨）。呼ばないと Excel のプロセスが残ります。保存していない変更は `Dispose()` で破棄されます。
- STA スレッドから使うことを推奨します。
- ワークシート名は大文字と小文字を区別しません。行番号・列番号は 1 から始まります。
- 破棄後にメンバーを呼ぶと `ObjectDisposedException` になります。

## 作成と破棄

| メンバー | 説明 |
| --- | --- |
| `static bool IsInstalled()` | Excel がインストールされている場合は true を返します |
| `static ExcelFile Create()` | 新しい空のブックを作成します。保存するには `SaveAs` を呼びます。Excel が無い場合は `InvalidOperationException` |
| `static ExcelFile Open(string path, bool readOnly)` | 既存のブックを開きます。`readOnly` が true の場合は読み取り専用です。相対パスはカレント ディレクトリを基準にします。外部リンクは更新しません。`path` が null・空文字列の場合は `ArgumentNullException`・`ArgumentException`、ファイルが無い場合は `FileNotFoundException`、Excel が無い場合は `InvalidOperationException` |
| `void Dispose()` | ブックを保存せずに閉じ、Excel を終了します |

## プロパティ

| プロパティ | 説明 |
| --- | --- |
| `bool Visible` | Excel のウィンドウを表示するかどうか。既定は false。true にすると画面の更新も有効にします。デバッグ時に動作を確認したい場合などに使います |
| `string FullName` | ブックのフルパス。一度も保存していないブックの場合はブック名だけ |

## メソッド（シート）

| メソッド | 説明 |
| --- | --- |
| `IList<string> GetSheetNames()` | ワークシートの名前を左から順に返します |
| `bool SheetExists(string sheetName)` | 指定した名前のワークシートがある場合は true を返します |
| `void AddSheet(string sheetName)` | ワークシートを末尾に追加します。同じ名前のシートが既にある場合は `ArgumentException` |
| `void DeleteSheet(string sheetName)` | ワークシートを削除します。確認のダイアログは表示しません。シートが無い場合は `ArgumentException` |

## メソッド（セルと範囲）

シート名を受け取るメソッドは、`sheetName` が null の場合に `ArgumentNullException`、空文字列やシートが無い場合に `ArgumentException`、行番号・列番号が範囲外の場合に `ArgumentOutOfRangeException` を投げます。

| メソッド | 説明 |
| --- | --- |
| `object GetValue(string sheetName, int row, int column)` | セルの値を返します。空のセルは null、日付は `DateTime`、数値は `double`（通貨の書式の場合は `decimal`） |
| `string GetText(string sheetName, int row, int column)` | セルに表示されている文字列（書式を適用した後の文字列）を返します |
| `void SetValue(string sheetName, int row, int column, object value)` | セルに値を設定します。`"="` で始まる文字列は数式になります。null の場合はセルを空にします |
| `object[,] GetValues(string sheetName, string address)` | 範囲（例: `"A1:C10"`）の値をまとめて返します。セルを 1 つずつ読むより高速です。添字は 0 から始まり `[行, 列]` の順です |
| `object[,] GetUsedRangeValues(string sheetName)` | 使用されている範囲（UsedRange）の値をまとめて返します。シートが空の場合は 1 行 1 列で値は null。UsedRange は A1 から始まるとは限らないので、開始位置は `GetUsedRangeAddress` で確認します |
| `string GetUsedRangeAddress(string sheetName)` | UsedRange のアドレスを `"A1:C10"` の形式（`$` なし）で返します |
| `void SetValues(string sheetName, int startRow, int startColumn, object[,] values)` | 2 次元配列（`[行, 列]`）の値を、指定したセルを左上としてまとめて書き込みます。`values` が空の場合は `ArgumentException`、シートの範囲外にはみ出す場合は `ArgumentOutOfRangeException` |
| `int GetLastRow(string sheetName, int column)` | 指定した列で値が入っている最後の行番号を返します（シートの最終行から Ctrl+↑ と同じ方法で探します）。列が空の場合は 0 |
| `void AutoFitColumns(string sheetName)` | 使用されている範囲の列の幅を内容に合わせて自動調整します |

## メソッド（保存と出力）

| メソッド | 説明 |
| --- | --- |
| `void Save()` | 上書き保存します。一度も保存していない新しいブックの場合は `InvalidOperationException` |
| `void SaveAs(string path)` | 名前を付けて保存します。ファイル形式は拡張子（.xlsx、.xlsm、.xls、.csv）から決めます。同じ名前のファイルは確認せずに上書きし、フォルダが無ければ作成します。.csv の場合、保存されるのは作業中のシートだけです。対応していない拡張子の場合は `NotSupportedException` |
| `void ExportPdf(string path)` | ブック全体を PDF に出力します。フォルダが無ければ作成します |

## 静的メソッド（Excel 不要）

| メソッド | 説明 |
| --- | --- |
| `const int MaxColumnNumber` | Excel で扱える最大の列番号（16384、XFD 列） |
| `string ColumnNumberToName(int columnNumber)` | 列番号を列名に変換します（例: 1 → `"A"`、27 → `"AA"`）。範囲外は `ArgumentOutOfRangeException` |
| `int ColumnNameToNumber(string columnName)` | 列名を列番号に変換します（例: `"A"` → 1、`"aa"` → 27）。大文字と小文字は区別しません。英字以外を含む場合や最大列を超える場合は `ArgumentException` |
| `string ToAddress(int row, int column)` | 行番号と列番号から `"B3"` の形式のセル アドレスを作ります |
| `object[,] ToZeroBasedArray(object value)` | Excel の `Range.Value` で取得した値を、添字が 0 から始まる 2 次元配列に変換します。配列でない値（1 つのセルの値）は 1 行 1 列にします。2 次元以外の配列の場合は `ArgumentException` |
| `int GetFileFormat(string path)` | 保存先の拡張子から XlFileFormat の値を返します（.xlsx は 51、.xlsm は 52、.xls は 56、.csv は 6）。対応していない拡張子の場合は `NotSupportedException` |

## 使用例

```csharp
// 読み取り専用で開いて、使用範囲の値をまとめて読む
using (ExcelFile excel = ExcelFile.Open(@"C:\data\input.xlsx", true))
{
    object[,] values = excel.GetUsedRangeValues("Sheet1");
    for (int row = 0; row < values.GetLength(0); row++)
    {
        Console.WriteLine(values[row, 0]);
    }
}

// 新しいブックを作り、値を書き込んで保存・PDF 出力する
using (ExcelFile excel = ExcelFile.Create())
{
    excel.AddSheet("集計");
    excel.SetValues("集計", 1, 1, new object[,] { { "品名", "数量" }, { "りんご", 3 }, { "みかん", 5 } });
    excel.SetValue("集計", 4, 2, "=SUM(B2:B3)");
    excel.AutoFitColumns("集計");
    excel.SaveAs(@"C:\data\output\summary.xlsx");
    excel.ExportPdf(@"C:\data\output\summary.pdf");
}

// 列の最終行の次に追記する
using (ExcelFile excel = ExcelFile.Open(@"C:\data\log.xlsx", false))
{
    int next = excel.GetLastRow("Sheet1", 1) + 1;
    excel.SetValue("Sheet1", next, 1, DateTime.Now);
    excel.Save();
}

string name = ExcelFile.ColumnNumberToName(28); // "AB"
string address = ExcelFile.ToAddress(3, 2);      // "B3"
```

## 継承して使う

派生クラスのインスタンスは、`protected` のジェネリック版 `Create<T>(factory)`・`Open<T>(path, readOnly, factory)` で作成します。派生クラスでは次のメンバーも使えます。

| メンバー | 説明 |
| --- | --- |
| `ExcelFile(object application, object workbook)` | `protected` コンストラクター。破棄時に Excel を終了し、ブックを保存せずに閉じます。引数が null の場合は `ArgumentNullException` |
| `object Application` / `object Workbook` | Excel.Application と Workbook の COM オブジェクト |
| `bool IsDisposed` / `void ThrowIfDisposed()` | 破棄済みかどうかの確認 |
| `virtual void Dispose(bool disposing)` | 解放処理。override して最後に `base.Dispose(disposing)` を呼びます |
| `virtual object GetSheet(string sheetName)` / `virtual object GetCell(string sheetName, int row, int column)` | Worksheet・セル（Range）の COM オブジェクトを返します。使い終わったら `ReleaseComObject` で解放します |
| `static object GetProperty(...)` / `SetProperty(...)` / `Invoke(...)` | COM オブジェクトのプロパティの取得・設定、メソッドの呼び出し。COM 側で発生した例外はそのまま投げ直します |
| `static void ReleaseComObject(object comObject)` | COM オブジェクトを解放します。null や COM オブジェクトでない場合は何もしません |
| `static object StartApplication()` / `static void QuitApplication(object app)` | Excel の起動・終了 |
| `static int GetMaxRow(object sheet)` / `static object GetCellOf(object sheet, int row, int column)` | シートの最大行番号、セルの COM オブジェクトの取得（範囲は確認しません） |
| `const` の各値 | `ProgId`、`XlOpenXmlWorkbook`、`XlOpenXmlWorkbookMacroEnabled`、`XlExcel8`、`XlCsv`、`XlUp`、`XlTypePdf` |

```csharp
public class MyExcelFile : ExcelFile
{
    protected MyExcelFile(object application, object workbook)
        : base(application, workbook)
    {
    }

    public static new MyExcelFile Open(string path, bool readOnly)
    {
        return Open(path, readOnly, (app, book) => new MyExcelFile(app, book));
    }

    public virtual void SetBold(string sheetName, int row, int column)
    {
        object cell = GetCell(sheetName, row, column);
        object font = null;
        try
        {
            font = GetProperty(cell, "Font");
            SetProperty(font, "Bold", true);
        }
        finally
        {
            ReleaseComObject(font);
            ReleaseComObject(cell);
        }
    }

    public override void Save()
    {
        // 保存前の処理を追加する
        base.Save();
    }
}
```

## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 2.0.0 | 2026-12-18 | 仕様変更: 名前空間を `CSharpSamples` から `CommonUtil` に変更（型名・メンバーは変更なし）。`using CSharpSamples;` や `CSharpSamples.ExcelFile` のような完全修飾名で参照している箇所は、そのままではビルドエラーになるため `CommonUtil` に書き換える。 |
| 1.0.0 | 2026-12-17 | 更新履歴の記録を開始（この時点の内容を 1.0.0 とする）。 |
