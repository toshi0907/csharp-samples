using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;

namespace CSharpSamples
{
    /// <summary>
    /// Excel のブックを COM（遅延バインディング）で操作します。
    /// 1 つのインスタンスが 1 つの Excel プロセスと 1 つのブックを持ちます。
    /// </summary>
    /// <remarks>
    /// Excel がインストールされている必要があります。Office の相互運用アセンブリ（PIA）は参照しないので、
    /// Excel のバージョンに依存しません。使い終わったら必ず <see cref="Dispose"/> を呼んでください
    /// （呼ばないと Excel のプロセスが残ります）。保存していない変更は <see cref="Dispose"/> で破棄されます。
    /// STA スレッドから使うことを推奨します。
    /// </remarks>
    /// <example>
    /// <code>
    /// using (var excel = ExcelFile.Open(@"C:\data\input.xlsx", true))
    /// {
    ///     object[,] values = excel.GetUsedRangeValues("Sheet1");
    /// }
    /// </code>
    /// </example>
    public sealed class ExcelFile : IDisposable
    {
        private const string ProgId = "Excel.Application";

        /// <summary>Excel で扱える最大の列番号（XFD 列）。</summary>
        public const int MaxColumnNumber = 16384;

        // XlFileFormat
        private const int XlOpenXmlWorkbook = 51;
        private const int XlOpenXmlWorkbookMacroEnabled = 52;
        private const int XlExcel8 = 56;
        private const int XlCsv = 6;

        // XlDirection.xlUp
        private const int XlUp = -4162;

        // XlFixedFormatType.xlTypePDF
        private const int XlTypePdf = 0;

        private object application;
        private object workbook;
        private bool disposed;

        private ExcelFile(object application, object workbook)
        {
            this.application = application;
            this.workbook = workbook;
        }

        /// <summary>
        /// このコンピューターに Excel がインストールされているかどうかを取得します。
        /// </summary>
        /// <returns>インストールされている場合は true。</returns>
        public static bool IsInstalled()
        {
            return Type.GetTypeFromProgID(ProgId) != null;
        }

        /// <summary>
        /// 新しい空のブックを作成します。保存するには <see cref="SaveAs"/> を呼びます。
        /// </summary>
        /// <returns>作成したブック。</returns>
        /// <exception cref="InvalidOperationException">Excel がインストールされていない場合。</exception>
        public static ExcelFile Create()
        {
            object app = StartApplication();
            object books = null;
            try
            {
                books = GetProperty(app, "Workbooks");
                object book = Invoke(books, "Add");
                return new ExcelFile(app, book);
            }
            catch
            {
                QuitApplication(app);
                throw;
            }
            finally
            {
                ReleaseComObject(books);
            }
        }

        /// <summary>
        /// 既存のブックを開きます。
        /// </summary>
        /// <param name="path">ブックのパス。相対パスはカレント ディレクトリを基準にします。</param>
        /// <param name="readOnly">読み取り専用で開く場合は true。</param>
        /// <returns>開いたブック。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> が null の場合。</exception>
        /// <exception cref="ArgumentException"><paramref name="path"/> が空文字列の場合。</exception>
        /// <exception cref="FileNotFoundException">ファイルが無い場合。</exception>
        /// <exception cref="InvalidOperationException">Excel がインストールされていない場合。</exception>
        public static ExcelFile Open(string path, bool readOnly)
        {
            Guard.NotNullOrEmpty(path, "path");
            string fullPath = Path.GetFullPath(path);
            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException("ファイルが見つかりません。", fullPath);
            }

            object app = StartApplication();
            object books = null;
            try
            {
                books = GetProperty(app, "Workbooks");

                // Open(FileName, UpdateLinks, ReadOnly)。外部リンクの更新はしない
                object book = Invoke(books, "Open", fullPath, 0, readOnly);
                return new ExcelFile(app, book);
            }
            catch
            {
                QuitApplication(app);
                throw;
            }
            finally
            {
                ReleaseComObject(books);
            }
        }

        /// <summary>
        /// Excel のウィンドウを表示するかどうかを取得または設定します。既定は false です。
        /// デバッグ時に動作を確認したい場合などに使います。
        /// </summary>
        public bool Visible
        {
            get
            {
                ThrowIfDisposed();
                return (bool)GetProperty(application, "Visible");
            }

            set
            {
                ThrowIfDisposed();
                SetProperty(application, "Visible", value);
                SetProperty(application, "ScreenUpdating", value);
            }
        }

        /// <summary>
        /// ブックのフルパスを取得します。一度も保存していないブックの場合はブック名だけを返します。
        /// </summary>
        public string FullName
        {
            get
            {
                ThrowIfDisposed();
                return (string)GetProperty(workbook, "FullName");
            }
        }

        /// <summary>
        /// ワークシートの名前を左から順に取得します。
        /// </summary>
        /// <returns>ワークシート名の一覧。</returns>
        public IList<string> GetSheetNames()
        {
            ThrowIfDisposed();
            var names = new List<string>();
            object sheets = GetProperty(workbook, "Worksheets");
            try
            {
                int count = (int)GetProperty(sheets, "Count");
                for (int i = 1; i <= count; i++)
                {
                    object sheet = GetProperty(sheets, "Item", i);
                    try
                    {
                        names.Add((string)GetProperty(sheet, "Name"));
                    }
                    finally
                    {
                        ReleaseComObject(sheet);
                    }
                }
            }
            finally
            {
                ReleaseComObject(sheets);
            }

            return names;
        }

        /// <summary>
        /// 指定した名前のワークシートがあるかどうかを取得します（大文字と小文字は区別しません）。
        /// </summary>
        /// <param name="sheetName">ワークシート名。</param>
        /// <returns>ある場合は true。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="sheetName"/> が null の場合。</exception>
        public bool SheetExists(string sheetName)
        {
            Guard.NotNullOrEmpty(sheetName, "sheetName");
            foreach (string name in GetSheetNames())
            {
                if (string.Equals(name, sheetName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// ワークシートを末尾に追加します。
        /// </summary>
        /// <param name="sheetName">追加するワークシートの名前。</param>
        /// <exception cref="ArgumentNullException"><paramref name="sheetName"/> が null の場合。</exception>
        /// <exception cref="ArgumentException">同じ名前のワークシートが既にある場合。</exception>
        public void AddSheet(string sheetName)
        {
            Guard.NotNullOrEmpty(sheetName, "sheetName");
            if (SheetExists(sheetName))
            {
                throw new ArgumentException("同じ名前のワークシートが既にあります: " + sheetName, "sheetName");
            }

            object sheets = GetProperty(workbook, "Worksheets");
            object last = null;
            object added = null;
            try
            {
                last = GetProperty(sheets, "Item", (int)GetProperty(sheets, "Count"));

                // Add(Before, After)
                added = Invoke(sheets, "Add", Type.Missing, last);
                SetProperty(added, "Name", sheetName);
            }
            finally
            {
                ReleaseComObject(added);
                ReleaseComObject(last);
                ReleaseComObject(sheets);
            }
        }

        /// <summary>
        /// ワークシートを削除します。確認のダイアログは表示しません。
        /// </summary>
        /// <param name="sheetName">削除するワークシートの名前。</param>
        /// <exception cref="ArgumentNullException"><paramref name="sheetName"/> が null の場合。</exception>
        /// <exception cref="ArgumentException">ワークシートが無い場合。</exception>
        public void DeleteSheet(string sheetName)
        {
            object sheet = GetSheet(sheetName);
            try
            {
                Invoke(sheet, "Delete");
            }
            finally
            {
                ReleaseComObject(sheet);
            }
        }

        /// <summary>
        /// セルの値を取得します。
        /// </summary>
        /// <param name="sheetName">ワークシート名。</param>
        /// <param name="row">行番号（1 から）。</param>
        /// <param name="column">列番号（1 から）。</param>
        /// <returns>セルの値。空のセルは null。日付は <see cref="DateTime"/>、数値は <see cref="double"/>（通貨の書式の場合は <see cref="decimal"/>）になります。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="sheetName"/> が null の場合。</exception>
        /// <exception cref="ArgumentException">ワークシートが無い場合。</exception>
        /// <exception cref="ArgumentOutOfRangeException">行番号または列番号が範囲外の場合。</exception>
        public object GetValue(string sheetName, int row, int column)
        {
            object cell = GetCell(sheetName, row, column);
            try
            {
                return GetProperty(cell, "Value");
            }
            finally
            {
                ReleaseComObject(cell);
            }
        }

        /// <summary>
        /// セルに表示されている文字列（書式を適用した後の文字列）を取得します。
        /// </summary>
        /// <param name="sheetName">ワークシート名。</param>
        /// <param name="row">行番号（1 から）。</param>
        /// <param name="column">列番号（1 から）。</param>
        /// <returns>表示されている文字列。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="sheetName"/> が null の場合。</exception>
        /// <exception cref="ArgumentException">ワークシートが無い場合。</exception>
        /// <exception cref="ArgumentOutOfRangeException">行番号または列番号が範囲外の場合。</exception>
        public string GetText(string sheetName, int row, int column)
        {
            object cell = GetCell(sheetName, row, column);
            try
            {
                object text = GetProperty(cell, "Text");
                return text == null ? string.Empty : text.ToString();
            }
            finally
            {
                ReleaseComObject(cell);
            }
        }

        /// <summary>
        /// セルに値を設定します。"=" で始まる文字列は数式として扱われます。
        /// </summary>
        /// <param name="sheetName">ワークシート名。</param>
        /// <param name="row">行番号（1 から）。</param>
        /// <param name="column">列番号（1 から）。</param>
        /// <param name="value">設定する値。null の場合はセルを空にします。</param>
        /// <exception cref="ArgumentNullException"><paramref name="sheetName"/> が null の場合。</exception>
        /// <exception cref="ArgumentException">ワークシートが無い場合。</exception>
        /// <exception cref="ArgumentOutOfRangeException">行番号または列番号が範囲外の場合。</exception>
        public void SetValue(string sheetName, int row, int column, object value)
        {
            object cell = GetCell(sheetName, row, column);
            try
            {
                SetProperty(cell, "Value", value);
            }
            finally
            {
                ReleaseComObject(cell);
            }
        }

        /// <summary>
        /// 範囲の値をまとめて取得します。セルを 1 つずつ読むより高速です。
        /// </summary>
        /// <param name="sheetName">ワークシート名。</param>
        /// <param name="address">範囲のアドレス（例: "A1:C10"）。</param>
        /// <returns>値の 2 次元配列。添字は 0 から始まり、[行, 列] の順です。</returns>
        /// <exception cref="ArgumentNullException">引数が null の場合。</exception>
        /// <exception cref="ArgumentException">ワークシートが無い場合。</exception>
        public object[,] GetValues(string sheetName, string address)
        {
            Guard.NotNullOrEmpty(address, "address");
            object sheet = GetSheet(sheetName);
            object range = null;
            try
            {
                range = GetProperty(sheet, "Range", address);
                return ToZeroBasedArray(GetProperty(range, "Value"));
            }
            finally
            {
                ReleaseComObject(range);
                ReleaseComObject(sheet);
            }
        }

        /// <summary>
        /// 使用されている範囲（UsedRange）の値をまとめて取得します。
        /// </summary>
        /// <param name="sheetName">ワークシート名。</param>
        /// <returns>値の 2 次元配列。添字は 0 から始まり、[行, 列] の順です。シートが空の場合は 1 行 1 列で値は null です。</returns>
        /// <remarks>UsedRange は A1 から始まるとは限りません。開始位置は <see cref="GetUsedRangeAddress"/> で確認できます。</remarks>
        /// <exception cref="ArgumentNullException"><paramref name="sheetName"/> が null の場合。</exception>
        /// <exception cref="ArgumentException">ワークシートが無い場合。</exception>
        public object[,] GetUsedRangeValues(string sheetName)
        {
            object sheet = GetSheet(sheetName);
            object range = null;
            try
            {
                range = GetProperty(sheet, "UsedRange");
                return ToZeroBasedArray(GetProperty(range, "Value"));
            }
            finally
            {
                ReleaseComObject(range);
                ReleaseComObject(sheet);
            }
        }

        /// <summary>
        /// 使用されている範囲（UsedRange）のアドレスを "A1:C10" の形式（$ なし）で取得します。
        /// </summary>
        /// <param name="sheetName">ワークシート名。</param>
        /// <returns>範囲のアドレス。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="sheetName"/> が null の場合。</exception>
        /// <exception cref="ArgumentException">ワークシートが無い場合。</exception>
        public string GetUsedRangeAddress(string sheetName)
        {
            object sheet = GetSheet(sheetName);
            object range = null;
            try
            {
                range = GetProperty(sheet, "UsedRange");

                // Address(RowAbsolute, ColumnAbsolute)
                return (string)GetProperty(range, "Address", false, false);
            }
            finally
            {
                ReleaseComObject(range);
                ReleaseComObject(sheet);
            }
        }

        /// <summary>
        /// 2 次元配列の値を、指定したセルを左上としてまとめて書き込みます。セルを 1 つずつ書くより高速です。
        /// </summary>
        /// <param name="sheetName">ワークシート名。</param>
        /// <param name="startRow">書き込みを始める行番号（1 から）。</param>
        /// <param name="startColumn">書き込みを始める列番号（1 から）。</param>
        /// <param name="values">書き込む値。[行, 列] の順です。</param>
        /// <exception cref="ArgumentNullException">引数が null の場合。</exception>
        /// <exception cref="ArgumentException">ワークシートが無い場合、または <paramref name="values"/> が空の場合。</exception>
        /// <exception cref="ArgumentOutOfRangeException">書き込む範囲がシートの範囲外になる場合。</exception>
        public void SetValues(string sheetName, int startRow, int startColumn, object[,] values)
        {
            Guard.NotNull(values, "values");
            int rowCount = values.GetLength(0);
            int columnCount = values.GetLength(1);
            if (rowCount == 0 || columnCount == 0)
            {
                throw new ArgumentException("空の配列は書き込めません。", "values");
            }

            object sheet = GetSheet(sheetName);
            object range = null;
            try
            {
                Guard.InRange(startRow, 1, GetMaxRow(sheet) - rowCount + 1, "startRow");
                Guard.InRange(startColumn, 1, MaxColumnNumber - columnCount + 1, "startColumn");

                string address = ToAddress(startRow, startColumn) + ":" +
                    ToAddress(startRow + rowCount - 1, startColumn + columnCount - 1);
                range = GetProperty(sheet, "Range", address);
                SetProperty(range, "Value", values);
            }
            finally
            {
                ReleaseComObject(range);
                ReleaseComObject(sheet);
            }
        }

        /// <summary>
        /// 指定した列で、値が入っている最後の行番号を取得します（シートの最終行から Ctrl+↑ と同じ方法で探します）。
        /// </summary>
        /// <param name="sheetName">ワークシート名。</param>
        /// <param name="column">列番号（1 から）。</param>
        /// <returns>最後の行番号。列が空の場合は 0。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="sheetName"/> が null の場合。</exception>
        /// <exception cref="ArgumentException">ワークシートが無い場合。</exception>
        /// <exception cref="ArgumentOutOfRangeException">列番号が範囲外の場合。</exception>
        public int GetLastRow(string sheetName, int column)
        {
            Guard.InRange(column, 1, MaxColumnNumber, "column");
            object sheet = GetSheet(sheetName);
            object bottom = null;
            object last = null;
            try
            {
                int maxRow = GetMaxRow(sheet);
                bottom = GetCellOf(sheet, maxRow, column);
                if (GetProperty(bottom, "Value") != null)
                {
                    // 最終行に値がある場合、End(xlUp) はさらに上へ移動してしまうため、そのまま返す
                    return maxRow;
                }

                last = GetProperty(bottom, "End", XlUp);
                int row = (int)GetProperty(last, "Row");
                if (row == 1 && GetProperty(last, "Value") == null)
                {
                    return 0;
                }

                return row;
            }
            finally
            {
                ReleaseComObject(last);
                ReleaseComObject(bottom);
                ReleaseComObject(sheet);
            }
        }

        /// <summary>
        /// 使用されている範囲の列の幅を内容に合わせて自動調整します。
        /// </summary>
        /// <param name="sheetName">ワークシート名。</param>
        /// <exception cref="ArgumentNullException"><paramref name="sheetName"/> が null の場合。</exception>
        /// <exception cref="ArgumentException">ワークシートが無い場合。</exception>
        public void AutoFitColumns(string sheetName)
        {
            object sheet = GetSheet(sheetName);
            object range = null;
            object columns = null;
            try
            {
                range = GetProperty(sheet, "UsedRange");
                columns = GetProperty(range, "Columns");
                Invoke(columns, "AutoFit");
            }
            finally
            {
                ReleaseComObject(columns);
                ReleaseComObject(range);
                ReleaseComObject(sheet);
            }
        }

        /// <summary>
        /// ブックを上書き保存します。
        /// </summary>
        /// <exception cref="InvalidOperationException">一度も保存していない新しいブックの場合。</exception>
        public void Save()
        {
            ThrowIfDisposed();
            if (string.IsNullOrEmpty((string)GetProperty(workbook, "Path")))
            {
                throw new InvalidOperationException("新しいブックは SaveAs で保存してください。");
            }

            Invoke(workbook, "Save");
        }

        /// <summary>
        /// ブックに名前を付けて保存します。ファイル形式は拡張子（.xlsx、.xlsm、.xls、.csv）から決めます。
        /// 同じ名前のファイルがある場合は確認せずに上書きします。フォルダが無ければ作成します。
        /// </summary>
        /// <param name="path">保存先のパス。</param>
        /// <remarks>.csv で保存した場合、保存されるのは作業中のシートだけです。</remarks>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> が null の場合。</exception>
        /// <exception cref="NotSupportedException">対応していない拡張子の場合。</exception>
        public void SaveAs(string path)
        {
            Guard.NotNullOrEmpty(path, "path");
            ThrowIfDisposed();
            int format = GetFileFormat(path);
            string fullPath = Path.GetFullPath(path);
            FileUtility.EnsureDirectory(fullPath);

            // SaveAs(Filename, FileFormat)
            Invoke(workbook, "SaveAs", fullPath, format);
        }

        /// <summary>
        /// ブック全体を PDF に出力します。フォルダが無ければ作成します。
        /// </summary>
        /// <param name="path">出力先のパス。</param>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> が null の場合。</exception>
        public void ExportPdf(string path)
        {
            Guard.NotNullOrEmpty(path, "path");
            ThrowIfDisposed();
            string fullPath = Path.GetFullPath(path);
            FileUtility.EnsureDirectory(fullPath);

            // ExportAsFixedFormat(Type, Filename)
            Invoke(workbook, "ExportAsFixedFormat", XlTypePdf, fullPath);
        }

        /// <summary>
        /// ブックを保存せずに閉じ、Excel を終了します。
        /// </summary>
        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            try
            {
                if (workbook != null)
                {
                    // Close(SaveChanges)
                    Invoke(workbook, "Close", false);
                }
            }
            catch (COMException)
            {
                // Excel が既に終了している場合などは無視する
            }
            finally
            {
                ReleaseComObject(workbook);
                workbook = null;
                QuitApplication(application);
                application = null;
            }
        }

        /// <summary>
        /// 列番号を列名に変換します（例: 1 → "A"、27 → "AA"）。
        /// </summary>
        /// <param name="columnNumber">列番号（1 から <see cref="MaxColumnNumber"/> まで）。</param>
        /// <returns>列名。</returns>
        /// <exception cref="ArgumentOutOfRangeException">列番号が範囲外の場合。</exception>
        public static string ColumnNumberToName(int columnNumber)
        {
            Guard.InRange(columnNumber, 1, MaxColumnNumber, "columnNumber");
            var builder = new StringBuilder();
            int n = columnNumber;
            while (n > 0)
            {
                n--;
                builder.Insert(0, (char)('A' + (n % 26)));
                n /= 26;
            }

            return builder.ToString();
        }

        /// <summary>
        /// 列名を列番号に変換します（例: "A" → 1、"aa" → 27）。大文字と小文字は区別しません。
        /// </summary>
        /// <param name="columnName">列名。</param>
        /// <returns>列番号。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="columnName"/> が null の場合。</exception>
        /// <exception cref="ArgumentException">英字以外を含む場合、または Excel の最大列を超える場合。</exception>
        public static int ColumnNameToNumber(string columnName)
        {
            Guard.NotNullOrEmpty(columnName, "columnName");
            int number = 0;
            foreach (char c in columnName.ToUpperInvariant())
            {
                if (c < 'A' || c > 'Z')
                {
                    throw new ArgumentException("列名には英字だけを指定してください: " + columnName, "columnName");
                }

                number = (number * 26) + (c - 'A' + 1);
                if (number > MaxColumnNumber)
                {
                    throw new ArgumentException("Excel の最大列を超えています: " + columnName, "columnName");
                }
            }

            return number;
        }

        /// <summary>
        /// 行番号と列番号から "B3" の形式のセル アドレスを作成します。
        /// </summary>
        /// <param name="row">行番号（1 から）。</param>
        /// <param name="column">列番号（1 から <see cref="MaxColumnNumber"/> まで）。</param>
        /// <returns>セル アドレス。</returns>
        /// <exception cref="ArgumentOutOfRangeException">行番号または列番号が範囲外の場合。</exception>
        public static string ToAddress(int row, int column)
        {
            Guard.InRange(row, 1, int.MaxValue, "row");
            return ColumnNumberToName(column) + row.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Excel から取得した範囲の値を、添字が 0 から始まる 2 次元配列に変換します。
        /// 1 つのセルの値（配列でない値）は 1 行 1 列の配列にします。
        /// </summary>
        /// <param name="value">Excel の Range.Value で取得した値。</param>
        /// <returns>添字が 0 から始まる 2 次元配列。</returns>
        /// <exception cref="ArgumentException">2 次元以外の配列の場合。</exception>
        public static object[,] ToZeroBasedArray(object value)
        {
            var source = value as Array;
            if (source == null)
            {
                var single = new object[1, 1];
                single[0, 0] = value;
                return single;
            }

            if (source.Rank != 2)
            {
                throw new ArgumentException("2 次元配列を指定してください。", "value");
            }

            int rowLower = source.GetLowerBound(0);
            int columnLower = source.GetLowerBound(1);
            int rowCount = source.GetLength(0);
            int columnCount = source.GetLength(1);
            var result = new object[rowCount, columnCount];
            for (int r = 0; r < rowCount; r++)
            {
                for (int c = 0; c < columnCount; c++)
                {
                    result[r, c] = source.GetValue(rowLower + r, columnLower + c);
                }
            }

            return result;
        }

        /// <summary>
        /// 保存先のパスの拡張子から、Excel のファイル形式（XlFileFormat の値）を取得します。
        /// </summary>
        /// <param name="path">保存先のパス。</param>
        /// <returns>XlFileFormat の値（.xlsx は 51、.xlsm は 52、.xls は 56、.csv は 6）。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> が null の場合。</exception>
        /// <exception cref="NotSupportedException">対応していない拡張子の場合。</exception>
        public static int GetFileFormat(string path)
        {
            Guard.NotNullOrEmpty(path, "path");
            string extension = Path.GetExtension(path).ToLowerInvariant();
            switch (extension)
            {
                case ".xlsx":
                    return XlOpenXmlWorkbook;
                case ".xlsm":
                    return XlOpenXmlWorkbookMacroEnabled;
                case ".xls":
                    return XlExcel8;
                case ".csv":
                    return XlCsv;
                default:
                    throw new NotSupportedException("対応していない拡張子です: " + extension);
            }
        }

        private static object StartApplication()
        {
            Type type = Type.GetTypeFromProgID(ProgId);
            if (type == null)
            {
                throw new InvalidOperationException("Excel がインストールされていません。");
            }

            object app = Activator.CreateInstance(type);
            try
            {
                SetProperty(app, "Visible", false);
                SetProperty(app, "DisplayAlerts", false);
                SetProperty(app, "ScreenUpdating", false);
            }
            catch
            {
                QuitApplication(app);
                throw;
            }

            return app;
        }

        private static void QuitApplication(object app)
        {
            if (app == null)
            {
                return;
            }

            try
            {
                Invoke(app, "Quit");
            }
            catch (COMException)
            {
                // 既に終了している場合などは無視する
            }
            finally
            {
                ReleaseComObject(app);

                // 解放し忘れた COM オブジェクトがあっても Excel のプロセスが終了するようにする
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
        }

        private static int GetMaxRow(object sheet)
        {
            object rows = GetProperty(sheet, "Rows");
            try
            {
                return (int)GetProperty(rows, "Count");
            }
            finally
            {
                ReleaseComObject(rows);
            }
        }

        private static object GetCellOf(object sheet, int row, int column)
        {
            object cells = GetProperty(sheet, "Cells");
            try
            {
                return GetProperty(cells, "Item", row, column);
            }
            finally
            {
                ReleaseComObject(cells);
            }
        }

        private static object GetProperty(object target, string name, params object[] args)
        {
            return InvokeMember(target, name, BindingFlags.GetProperty, args);
        }

        private static void SetProperty(object target, string name, object value)
        {
            InvokeMember(target, name, BindingFlags.SetProperty, new[] { value });
        }

        private static object Invoke(object target, string name, params object[] args)
        {
            return InvokeMember(target, name, BindingFlags.InvokeMethod, args);
        }

        private static object InvokeMember(object target, string name, BindingFlags flags, object[] args)
        {
            try
            {
                return target.GetType().InvokeMember(name, flags, null, target, args, CultureInfo.InvariantCulture);
            }
            catch (TargetInvocationException ex)
            {
                // COM 側で発生した例外（COMException など）をそのまま投げ直す
                ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                throw;
            }
        }

        private static void ReleaseComObject(object comObject)
        {
            if (comObject != null && Marshal.IsComObject(comObject))
            {
                Marshal.ReleaseComObject(comObject);
            }
        }

        private object GetSheet(string sheetName)
        {
            Guard.NotNullOrEmpty(sheetName, "sheetName");
            ThrowIfDisposed();
            object sheets = GetProperty(workbook, "Worksheets");
            try
            {
                int count = (int)GetProperty(sheets, "Count");
                for (int i = 1; i <= count; i++)
                {
                    object sheet = GetProperty(sheets, "Item", i);
                    if (string.Equals((string)GetProperty(sheet, "Name"), sheetName, StringComparison.OrdinalIgnoreCase))
                    {
                        return sheet;
                    }

                    ReleaseComObject(sheet);
                }
            }
            finally
            {
                ReleaseComObject(sheets);
            }

            throw new ArgumentException("ワークシートが見つかりません: " + sheetName, "sheetName");
        }

        private object GetCell(string sheetName, int row, int column)
        {
            object sheet = GetSheet(sheetName);
            try
            {
                Guard.InRange(row, 1, GetMaxRow(sheet), "row");
                Guard.InRange(column, 1, MaxColumnNumber, "column");
                return GetCellOf(sheet, row, column);
            }
            finally
            {
                ReleaseComObject(sheet);
            }
        }

        private void ThrowIfDisposed()
        {
            if (disposed)
            {
                throw new ObjectDisposedException(GetType().FullName);
            }
        }
    }
}
