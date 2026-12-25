using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Windows.Forms;
using CommonUtil;

[assembly: AssemblyTitle("CsvToPlantUml")]
[assembly: AssemblyProduct("CsvToPlantUml")]
[assembly: ComVisible(false)]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace CsvToPlantUml
{
    /// <summary>
    /// アプリケーションの入口です。
    /// </summary>
    public class Program
    {
        /// <summary>
        /// メイン ウィンドウを表示します。
        /// </summary>
        [STAThread]
        public static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    /// <summary>
    /// CSV を PlantUML のタイミングチャートに変換します。
    /// </summary>
    public class TimingChartConverter
    {
        /// <summary>
        /// データの CSV と系列名から、PlantUML のタイミングチャートを作ります。
        /// </summary>
        /// <param name="dataCsv">データの CSV（1 列目は時刻、2 列目以降は各系列の値）。</param>
        /// <param name="namesCsv">カンマ区切りの系列名（先頭の要素は時刻の列の名前として読み飛ばす）。</param>
        /// <param name="seriesCount">系列の数。</param>
        /// <returns>PlantUML のテキスト。</returns>
        public static string Convert(string dataCsv, string namesCsv, out int seriesCount)
        {
            List<string> names = ReadNames(namesCsv);
            List<DataRow> rows = ReadRows(dataCsv);
            seriesCount = 0;
            foreach (DataRow row in rows)
            {
                seriesCount = Math.Max(seriesCount, row.Values.Length);
            }

            var builder = new StringBuilder();
            builder.AppendLine("@startuml");
            if (rows.Count > 0)
            {
                AppendSeries(builder, names, seriesCount);
                AppendChanges(builder, rows, seriesCount);
            }

            builder.AppendLine("@enduml");
            return builder.ToString();
        }

        private static List<string> ReadNames(string namesCsv)
        {
            string[] fields;
            try
            {
                fields = CsvUtility.ParseLine(namesCsv.Trim());
            }
            catch (FormatException ex)
            {
                throw new FormatException("系列名のファイル: " + ex.Message, ex);
            }

            var names = new List<string>();
            for (int i = 1; i < fields.Length; i++)
            {
                // PlantUML の "..." の中に書けない改行と二重引用符は置き換える
                string name = fields[i].Trim().Trim('"');
                names.Add(string.Join(" ", StringUtility.SplitLines(name)).Replace('"', '\''));
            }

            return names;
        }

        private static List<DataRow> ReadRows(string dataCsv)
        {
            var rows = new List<DataRow>();
            bool isFirst = true;
            string[] lines = StringUtility.SplitLines(dataCsv);
            for (int i = 0; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i]))
                {
                    continue;
                }

                string[] fields;
                try
                {
                    fields = CsvUtility.ParseLine(lines[i]);
                }
                catch (FormatException ex)
                {
                    throw new FormatException("データの CSV ファイルの " + (i + 1) + " 行目: " + ex.Message, ex);
                }

                if (fields.Length < 2)
                {
                    continue;
                }

                long time;
                if (long.TryParse(fields[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out time))
                {
                    rows.Add(new DataRow(time, fields));
                }
                else if (!isFirst)
                {
                    throw new FormatException("データの CSV ファイルの " + (i + 1) + " 行目: 時刻（1 列目）が整数ではありません。");
                }

                // 時刻が整数でなくてもよいのは、ヘッダーとして読み飛ばす先頭の行だけ
                isFirst = false;
            }

            return rows;
        }

        private static void AppendSeries(StringBuilder builder, List<string> names, int seriesCount)
        {
            for (int i = 0; i < seriesCount; i++)
            {
                string id = GetSeriesId(i);
                string name = i < names.Count ? StringUtility.DefaultIfEmpty(names[i], "---") : id;
                builder.Append("robust \"").Append(name).Append("\" as ").AppendLine(id);
            }

            builder.AppendLine();
        }

        private static void AppendChanges(StringBuilder builder, List<DataRow> rows, int seriesCount)
        {
            var previous = new bool?[seriesCount];
            foreach (DataRow row in rows)
            {
                bool changed = false;
                for (int i = 0; i < seriesCount; i++)
                {
                    // 列が足りない行は 0 で補う
                    bool value = i < row.Values.Length && row.Values[i];
                    if (previous[i] == value)
                    {
                        continue;
                    }

                    if (!changed)
                    {
                        builder.Append('@').AppendLine(row.Time.ToString(CultureInfo.InvariantCulture));
                        changed = true;
                    }

                    builder.Append(GetSeriesId(i)).Append(" is ").AppendLine(value ? "1" : "0");
                    previous[i] = value;
                }

                if (changed)
                {
                    builder.AppendLine();
                }
            }
        }

        private static string GetSeriesId(int index)
        {
            return "CH" + (index + 1).ToString(CultureInfo.InvariantCulture);
        }

        private class DataRow
        {
            public DataRow(long time, string[] fields)
            {
                Time = time;
                Values = new bool[fields.Length - 1];
                for (int i = 0; i < Values.Length; i++)
                {
                    // 0 以外はすべて 1 として扱う
                    Values[i] = fields[i + 1].Trim() != "0";
                }
            }

            public long Time { get; private set; }

            public bool[] Values { get; private set; }
        }
    }

    /// <summary>
    /// ファイルを選んでタイミングチャートを作成するウィンドウです。
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")]
    public class MainForm : Form
    {
        private const int ShiftJisCodePage = 932;

        private readonly TextBox dataPathBox;
        private readonly TextBox namesPathBox;
        private readonly TextBox outputBox;
        private readonly Button copyButton;
        private readonly Button saveButton;
        private readonly Label statusLabel;
        private string convertedPath;

        /// <summary>
        /// ウィンドウを作成します。
        /// </summary>
        public MainForm()
        {
            var inputPanel = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, Padding = new Padding(4) };
            inputPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            inputPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            inputPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            dataPathBox = AddPathRow(inputPanel, 0, "データの CSV ファイル");
            namesPathBox = AddPathRow(inputPanel, 1, "系列名のファイル（省略可）");

            outputBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                BackColor = SystemColors.Window,
                ScrollBars = ScrollBars.Both,
                WordWrap = false
            };

            var convertButton = new Button { Text = "作成", AutoSize = true };
            convertButton.Click += (sender, e) => ConvertFiles();
            copyButton = new Button { Text = "コピー", AutoSize = true, Enabled = false };
            copyButton.Click += (sender, e) => CopyOutput();
            saveButton = new Button { Text = "保存...", AutoSize = true, Enabled = false };
            saveButton.Click += (sender, e) => SaveOutput();
            statusLabel = new Label { AutoSize = true, Anchor = AnchorStyles.Left };

            var buttonPanel = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(4) };
            buttonPanel.Controls.AddRange(new Control[] { convertButton, copyButton, saveButton, statusLabel });

            Text = "CSV から PlantUML タイミングチャートを作成";
            ClientSize = new Size(720, 480);
            StartPosition = FormStartPosition.CenterScreen;
            AcceptButton = convertButton;

            // Dock は後に追加したものから配置されるので、Fill のコントロールを先に追加する
            Controls.Add(outputBox);
            Controls.Add(buttonPanel);
            Controls.Add(inputPanel);
            inputPanel.TabIndex = 0;
            buttonPanel.TabIndex = 1;
            outputBox.TabIndex = 2;
        }

        private static TextBox AddPathRow(TableLayoutPanel panel, int row, string caption)
        {
            var label = new Label { Text = caption, AutoSize = true, Anchor = AnchorStyles.Left };
            var pathBox = new TextBox { Anchor = AnchorStyles.Left | AnchorStyles.Right, AllowDrop = true };
            pathBox.DragEnter += (sender, e) =>
            {
                e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            };
            pathBox.DragDrop += (sender, e) =>
            {
                var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (paths != null && paths.Length > 0)
                {
                    pathBox.Text = paths[0];
                }
            };

            var browseButton = new Button { Text = "参照...", AutoSize = true };
            browseButton.Click += (sender, e) => BrowseFile(pathBox, caption);

            panel.Controls.Add(label, 0, row);
            panel.Controls.Add(pathBox, 1, row);
            panel.Controls.Add(browseButton, 2, row);
            return pathBox;
        }

        private static void BrowseFile(TextBox pathBox, string title)
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = title;
                dialog.Filter = "CSV・テキスト ファイル (*.csv;*.txt)|*.csv;*.txt|すべてのファイル (*.*)|*.*";
                if (dialog.ShowDialog(pathBox.FindForm()) == DialogResult.OK)
                {
                    pathBox.Text = dialog.FileName;
                }
            }
        }

        private static string ReadFile(string path)
        {
            try
            {
                return FileUtility.ReadAllTextShared(path, new UTF8Encoding(false, true));
            }
            catch (DecoderFallbackException)
            {
                // UTF-8 として読めないファイルは、日本語版の Excel などが保存した Shift_JIS とみなす
                return FileUtility.ReadAllTextShared(path, Encoding.GetEncoding(ShiftJisCodePage));
            }
        }

        private static string GetPath(TextBox pathBox)
        {
            // エクスプローラーの「パスのコピー」で付く二重引用符を取り除く
            return pathBox.Text.Trim().Trim('"');
        }

        private static bool IsExpected(Exception ex)
        {
            return ex is IOException
                || ex is UnauthorizedAccessException
                || ex is SecurityException
                || ex is FormatException
                || ex is ArgumentException
                || ex is NotSupportedException;
        }

        private void ConvertFiles()
        {
            // 失敗したときに前の結果をコピー・保存しないよう、先に消す
            SetOutput(string.Empty);
            statusLabel.Text = string.Empty;

            string dataPath = GetPath(dataPathBox);
            string namesPath = GetPath(namesPathBox);
            if (dataPath.Length == 0)
            {
                ShowError("データの CSV ファイルを指定してください。");
                return;
            }

            try
            {
                string names = namesPath.Length == 0 ? string.Empty : ReadFile(namesPath);
                int seriesCount;
                string output = TimingChartConverter.Convert(ReadFile(dataPath), names, out seriesCount);
                convertedPath = Path.GetFullPath(dataPath);
                SetOutput(output);

                // 出力は改行で終わるので、最後の空の行は数えない
                int lineCount = StringUtility.SplitLines(output).Length - 1;
                statusLabel.Text = "作成しました（" + lineCount + " 行、" + seriesCount + " 系列）。";
            }
            catch (Exception ex)
            {
                if (!IsExpected(ex))
                {
                    throw;
                }

                ShowError(ex.Message);
            }
        }

        private void SetOutput(string output)
        {
            outputBox.Text = output;
            copyButton.Enabled = output.Length > 0;
            saveButton.Enabled = output.Length > 0;
        }

        private void CopyOutput()
        {
            statusLabel.Text = ClipboardUtility.TrySetText(outputBox.Text)
                ? "クリップボードにコピーしました。"
                : "クリップボードにコピーできませんでした。";
        }

        private void SaveOutput()
        {
            using (var dialog = new SaveFileDialog())
            {
                dialog.Filter = "PlantUML ファイル (*.puml)|*.puml|すべてのファイル (*.*)|*.*";
                dialog.InitialDirectory = Path.GetDirectoryName(convertedPath);
                dialog.FileName = Path.GetFileNameWithoutExtension(convertedPath) + ".puml";
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    FileUtility.WriteAllTextAtomic(dialog.FileName, outputBox.Text, new UTF8Encoding(false));
                    statusLabel.Text = "保存しました: " + Path.GetFileName(dialog.FileName);
                }
                catch (Exception ex)
                {
                    if (!IsExpected(ex))
                    {
                        throw;
                    }

                    ShowError(ex.Message);
                }
            }
        }

        private void ShowError(string message)
        {
            MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
