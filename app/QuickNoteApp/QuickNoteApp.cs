using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Configuration;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Windows.Forms;
using CommonUtil;

[assembly: AssemblyTitle("QuickNoteApp")]
[assembly: AssemblyProduct("QuickNoteApp")]
[assembly: ComVisible(false)]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace QuickNoteApp
{
    /// <summary>
    /// アプリケーションの入口です。
    /// </summary>
    public class Program
    {
        /// <summary>
        /// 設定を読み込み、メイン ウィンドウを表示します。
        /// </summary>
        [STAThread]
        public static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            NoteStore store;
            try
            {
                store = NoteStore.FromSettings();
                store.EnsureFolders();
            }
            catch (Exception ex)
            {
                if (!NoteStore.IsExpected(ex))
                {
                    throw;
                }

                // 意図しない場所に保存しないよう、設定に問題がある場合は既定のフォルダを使わずに終了する
                MessageBox.Show(
                    "保存フォルダーまたはごみ箱フォルダーを使えません。\nQuickNoteApp.exe.config の "
                        + NoteStore.SaveFolderKey + " と " + NoteStore.TrashFolderKey
                        + " に、書き込みできる別々のフォルダを絶対パスで設定してください（空の場合は、実行ファイルと同じフォルダの Notes と Trash）。",
                    "QuickNoteApp",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            Application.Run(new QuickNoteForm(store));
        }
    }

    /// <summary>
    /// メモのファイルを保存・取得・削除します。
    /// </summary>
    public class NoteStore
    {
        /// <summary>保存フォルダーの設定のキーです。</summary>
        public const string SaveFolderKey = "SaveFolderPath";

        /// <summary>ごみ箱フォルダーの設定のキーです。</summary>
        public const string TrashFolderKey = "TrashFolderPath";

        /// <summary>テキストメモの拡張子です。</summary>
        public const string TextExtension = ".txt";

        /// <summary>画像メモの拡張子です。</summary>
        public const string ImageExtension = ".png";

        private const int MaxFiles = 50;

        private readonly string trashFolder;

        /// <summary>
        /// フォルダを指定して作成します。
        /// </summary>
        /// <param name="saveFolder">保存フォルダーのパス。</param>
        /// <param name="trashFolder">ごみ箱フォルダーのパス。</param>
        public NoteStore(string saveFolder, string trashFolder)
        {
            SaveFolder = Normalize(saveFolder);
            this.trashFolder = Normalize(trashFolder);
            if (string.Equals(SaveFolder, this.trashFolder, StringComparison.OrdinalIgnoreCase))
            {
                // 同じフォルダでは、削除しても一覧に残り続ける
                throw new ArgumentException("保存フォルダーとごみ箱フォルダーには、別々のフォルダを指定してください。");
            }
        }

        /// <summary>保存フォルダーの絶対パスを取得します。</summary>
        public string SaveFolder { get; private set; }

        /// <summary>
        /// 設定ファイル（App.config）のフォルダを使って作成します。
        /// </summary>
        /// <returns>作成したインスタンス。</returns>
        public static NoteStore FromSettings()
        {
            return new NoteStore(GetFolder(SaveFolderKey, "Notes"), GetFolder(TrashFolderKey, "Trash"));
        }

        /// <summary>
        /// ファイル・画像・クリップボードの操作で起こり得る例外かどうかを返します。
        /// </summary>
        /// <param name="ex">発生した例外。</param>
        /// <returns>利用者に失敗を知らせて続けられる場合は true。</returns>
        public static bool IsExpected(Exception ex)
        {
            return ex is IOException
                || ex is UnauthorizedAccessException
                || ex is SecurityException
                || ex is ArgumentException
                || ex is NotSupportedException
                || ex is ConfigurationErrorsException
                || ex is ExternalException

                // GDI+ は、壊れた画像や大きすぎる画像でもこの例外にする
                || ex is OutOfMemoryException;
        }

        /// <summary>
        /// 現在の日時から、メモのファイル名を作成します。
        /// </summary>
        /// <param name="extension">拡張子。</param>
        /// <returns>ファイル名。</returns>
        public static string CreateFileName(string extension)
        {
            return "QuickNote_" + DateTime.Now.ToString("yyyyMMdd_HHmm_ss_fff", CultureInfo.InvariantCulture) + extension;
        }

        /// <summary>
        /// 保存フォルダーとごみ箱フォルダーが無ければ作成します。
        /// </summary>
        public void EnsureFolders()
        {
            Directory.CreateDirectory(SaveFolder);
            Directory.CreateDirectory(trashFolder);
        }

        /// <summary>
        /// メモのファイルを新しい順に返します。
        /// </summary>
        /// <param name="extension">メモの拡張子。</param>
        /// <returns>ファイルのパス（最大 50 件）。</returns>
        public string[] GetFiles(string extension)
        {
            // "*.txt" は ".txtx" などにも一致することがあるので、拡張子を確認する
            return Directory.GetFiles(SaveFolder, "*" + extension)
                .Where(path => string.Equals(Path.GetExtension(path), extension, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(path => path, StringComparer.OrdinalIgnoreCase)
                .Take(MaxFiles)
                .ToArray();
        }

        /// <summary>
        /// テキストメモを読み込みます。
        /// </summary>
        /// <param name="path">ファイルのパス。</param>
        /// <returns>テキスト ボックスに表示できるように、改行を CRLF に揃えた内容。</returns>
        public string ReadText(string path)
        {
            return string.Join("\r\n", StringUtility.SplitLines(FileUtility.ReadAllTextSharedUtf8OrShiftJis(path)));
        }

        /// <summary>
        /// テキストメモを保存します（同じ名前のファイルは上書き）。
        /// </summary>
        /// <param name="fileName">ファイル名。</param>
        /// <param name="text">保存する内容。</param>
        public void SaveText(string fileName, string text)
        {
            FileUtility.WriteAllTextAtomic(Path.Combine(SaveFolder, fileName), text, new UTF8Encoding(false));
        }

        /// <summary>
        /// 画像メモを PNG で保存します。
        /// </summary>
        /// <param name="image">保存する画像。</param>
        public void SaveImage(Image image)
        {
            ScreenCapture.Save(image, Path.Combine(SaveFolder, CreateFileName(ImageExtension)));
        }

        /// <summary>
        /// メモをごみ箱フォルダーへ移動します。
        /// </summary>
        /// <param name="path">ファイルのパス。</param>
        public void Delete(string path)
        {
            FileUtility.MoveToDirectory(path, trashFolder);
        }

        private static string GetFolder(string key, string defaultName)
        {
            string value = Environment.ExpandEnvironmentVariables(ConfigurationManager.AppSettings[key] ?? string.Empty).Trim();
            return value.Length == 0 ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, defaultName) : value;
        }

        private static string Normalize(string path)
        {
            // カレント ディレクトリやカレント ドライブによって場所が変わるパス（"a"、"\a"、"C:a"）は使わない
            string root = Path.GetPathRoot(path);
            if (root.Length < 3)
            {
                throw new ArgumentException("フォルダは絶対パスで指定してください。");
            }

            string fullPath = Path.GetFullPath(path);
            return fullPath.Length > root.Length ? fullPath.TrimEnd('\\', '/') : fullPath;
        }
    }

    /// <summary>
    /// メモを上から順に並べて表示するタブです。
    /// </summary>
    [DesignerCategory("Code")]
    public class NoteListPage : TabPage
    {
        private const int HeaderHeight = 20;
        private const int DeleteButtonWidth = 30;
        private const int FileButtonLeft = 40;
        private const int RowGap = 5;
        private const int MinContentWidth = 100;

        private readonly List<NoteRow> rows = new List<NoteRow>();
        private int layoutWidth;

        /// <summary>
        /// タブを作成します。
        /// </summary>
        /// <param name="name">コントロールの名前。</param>
        /// <param name="text">タブに表示する文字列。</param>
        public NoteListPage(string name, string text)
            : base(text)
        {
            Name = name;
            AutoScroll = true;
            UseVisualStyleBackColor = true;
        }

        /// <summary>
        /// 表示しているメモを入れ替え、先頭を表示します。
        /// </summary>
        /// <param name="newRows">表示するメモ。</param>
        public void SetRows(IEnumerable<NoteRow> newRows)
        {
            SuspendLayout();
            foreach (NoteRow row in rows)
            {
                foreach (Control control in new[] { row.DeleteButton, row.FileButton, row.Content })
                {
                    Controls.Remove(control);
                    control.Dispose();
                }
            }

            rows.Clear();
            rows.AddRange(newRows);
            foreach (NoteRow row in rows)
            {
                Controls.AddRange(new[] { row.DeleteButton, row.FileButton, row.Content });
            }

            LayoutRows();
            ResumeLayout();
            AutoScrollPosition = Point.Empty;
        }

        /// <summary>
        /// 一覧をスクロールします。
        /// </summary>
        /// <param name="delta">マウス ホイールの回転量（正の値は上方向）。</param>
        public void ScrollByWheel(int delta)
        {
            AutoScrollPosition = new Point(0, -AutoScrollPosition.Y - delta);
        }

        /// <summary>
        /// 幅が変わった場合に、メモを並べ直します。
        /// </summary>
        /// <param name="e">イベントのデータ。</param>
        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);

            if (GetContentWidth() != layoutWidth)
            {
                SuspendLayout();
                LayoutRows();
                ResumeLayout();
            }
        }

        private int GetContentWidth()
        {
            // スクロール バーの表示の有無で折り返しが変わらないよう、常にスクロール バーの分を空ける
            return Math.Max(MinContentWidth, Width - SystemInformation.VerticalScrollBarWidth - 4);
        }

        private void LayoutRows()
        {
            layoutWidth = GetContentWidth();
            int top = AutoScrollPosition.Y;
            foreach (NoteRow row in rows)
            {
                row.DeleteButton.SetBounds(0, top, DeleteButtonWidth, HeaderHeight);
                row.FileButton.SetBounds(FileButtonLeft, top, layoutWidth - FileButtonLeft, HeaderHeight);
                top += HeaderHeight;

                int height = row.GetContentHeight(layoutWidth);
                row.Content.SetBounds(0, top, layoutWidth, height);
                top += height + RowGap;
            }
        }
    }

    /// <summary>
    /// 一覧に表示するメモ 1 件分のコントロールです。
    /// </summary>
    public class NoteRow
    {
        /// <summary>削除ボタンを取得または設定します。</summary>
        public Control DeleteButton { get; set; }

        /// <summary>ファイル名のボタンを取得または設定します。</summary>
        public Control FileButton { get; set; }

        /// <summary>メモの内容を表示するコントロールを取得または設定します。</summary>
        public Control Content { get; set; }

        /// <summary>幅から内容の高さを求める処理を取得または設定します。</summary>
        public Func<int, int> GetContentHeight { get; set; }
    }

    /// <summary>
    /// メモの入力と一覧を表示するウィンドウです。
    /// </summary>
    [DesignerCategory("Code")]
    public class QuickNoteForm : Form
    {
        private const int PictureHeight = 200;
        private const int ErrorLabelHeight = 20;

        // 50 件を並べても、コントロールの座標の上限（32767）を超えない高さ
        private const int MaxTextHeight = 600;

        // これより長いメモは必ず MaxTextHeight を超えるとみなし、高さの計算に時間をかけない
        private const int MaxMeasureLength = 30000;

        private readonly NoteStore store;
        private readonly Font noteFont = new Font("BIZ UDゴシック", 8f);
        private readonly TextBox inputBox;
        private readonly Label fileNameLabel;
        private readonly Label statusLabel;
        private readonly NoteListPage textPage = new NoteListPage("TextPage", "テキスト");
        private readonly NoteListPage imagePage = new NoteListPage("ImagePage", "画像");

        /// <summary>
        /// ウィンドウを作成します。
        /// </summary>
        /// <param name="store">メモの保存先。</param>
        public QuickNoteForm(NoteStore store)
        {
            this.store = store;

            Text = "QuickNoteApp";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(480, 640);
            MinimumSize = new Size(360, 360);

            // 既定の上限（32767 文字）では、長い文章の貼り付けが途中で切れる
            inputBox = new TextBox
            {
                Name = "InputBox",
                Dock = DockStyle.Fill,
                Multiline = true,
                AcceptsReturn = true,
                MaxLength = 0,
                ScrollBars = ScrollBars.Vertical
            };
            inputBox.KeyDown += InputBox_KeyDown;

            fileNameLabel = CreateLabel("FileNameLabel");
            statusLabel = CreateLabel("StatusLabel");
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 32, WrapContents = false };
            buttons.Controls.Add(CreateButton("SaveButton", "保存", SaveText));
            buttons.Controls.Add(CreateButton("NewButton", "新規", ClearStatusAndStartNewNote));
            buttons.Controls.Add(CreateButton("SaveImageButton", "画像保存", SaveImage));
            buttons.Controls.Add(CreateButton("OpenFolderButton", "フォルダを開く", OpenFolder));

            var tabs = new TabControl { Name = "Tabs", Dock = DockStyle.Fill };
            tabs.TabPages.Add(textPage);
            tabs.TabPages.Add(imagePage);

            // 分割位置は大きさが決まった後でないと設定できないので、先に大きさを指定する
            var split = new SplitContainer
            {
                Size = ClientSize,
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                FixedPanel = FixedPanel.Panel1,
                Panel1MinSize = 120,
                Panel2MinSize = 100,
                SplitterDistance = 220,
                TabStop = false
            };

            // 後から追加したものが先に配置されるので、残りの領域を使う入力欄を最初に追加する
            split.Panel1.Controls.Add(inputBox);
            split.Panel1.Controls.Add(fileNameLabel);
            split.Panel1.Controls.Add(buttons);
            split.Panel1.Controls.Add(statusLabel);
            split.Panel2.Controls.Add(tabs);
            Controls.Add(split);
        }

        /// <summary>
        /// 新しいメモの準備と、一覧の表示をします。
        /// </summary>
        /// <param name="e">イベントのデータ。</param>
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            StartNewNote();
            ActiveControl = inputBox;
        }

        /// <summary>
        /// フォントを解放します。
        /// </summary>
        /// <param name="disposing">Dispose から呼ばれた場合は true。</param>
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                noteFont.Dispose();
            }
        }

        private void InputBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && (e.Control || e.Shift))
            {
                // 改行が入力されないようにする
                e.SuppressKeyPress = true;
                SaveText();
            }
        }

        private void ClearStatusAndStartNewNote()
        {
            statusLabel.Text = string.Empty;
            StartNewNote();
        }

        private void StartNewNote()
        {
            fileNameLabel.Text = NoteStore.CreateFileName(NoteStore.TextExtension);
            Run("一覧の表示", () =>
            {
                store.EnsureFolders();
                ShowTexts();
                ShowImages();
            });
        }

        private void SaveText()
        {
            if (inputBox.Text.Length == 0)
            {
                statusLabel.Text = "入力欄が空のため、保存していません。";
                return;
            }

            Run("保存", () =>
            {
                store.SaveText(fileNameLabel.Text, inputBox.Text);
                statusLabel.Text = "保存しました。";
                ShowTexts();
            });
        }

        private void SaveImage()
        {
            Run("画像の保存", () =>
            {
                Image image;
                if (!ClipboardUtility.TryGetImage(out image))
                {
                    statusLabel.Text = "クリップボードを読み取れませんでした。";
                    return;
                }

                if (image == null)
                {
                    statusLabel.Text = "クリップボードに画像がありません。";
                    return;
                }

                using (image)
                {
                    store.SaveImage(image);
                }

                statusLabel.Text = "画像を保存しました。";

                // 取り込み元のアプリと同じく、画像を保存した後のテキストは新しいメモとして扱う
                StartNewNote();
            });
        }

        private void OpenFolder()
        {
            Run("フォルダの表示", () =>
            {
                store.EnsureFolders();
                ProcessUtility.OpenDirByExplorer(store.SaveFolder);
            });
        }

        private void LoadText(string path)
        {
            Run("読み込み", () =>
            {
                inputBox.Text = store.ReadText(path);
                fileNameLabel.Text = Path.GetFileName(path);
                statusLabel.Text = "読み込みました。";
            });
        }

        private void CopyImage(string path)
        {
            Run("画像のコピー", () =>
            {
                using (Bitmap image = ImageUtility.LoadWithoutLock(path))
                {
                    statusLabel.Text = ClipboardUtility.TrySetImage(image)
                        ? "画像をクリップボードにコピーしました。"
                        : "画像のコピーに失敗しました。";
                }
            });
        }

        private void DeleteNote(string path, Action showNotes)
        {
            Run("削除", () =>
            {
                store.Delete(path);
                statusLabel.Text = "ごみ箱フォルダーへ移動しました。";
            });

            // ファイルが既に無かった場合も、一覧から消えるように表示し直す
            Run("一覧の表示", showNotes);
        }

        private void ShowTexts()
        {
            textPage.SetRows(store.GetFiles(NoteStore.TextExtension).Select(path => CreateRow(path, CreateTextContent, LoadText, ShowTexts)).ToList());
        }

        private void ShowImages()
        {
            imagePage.SetRows(store.GetFiles(NoteStore.ImageExtension).Select(path => CreateRow(path, CreateImageContent, null, ShowImages)).ToList());
        }

        private NoteRow CreateRow(string path, Action<NoteRow, string> createContent, Action<string> select, Action showNotes)
        {
            Button deleteButton = CreateFlatButton("DeleteButton", "x");
            deleteButton.Click += delegate { DeleteNote(path, showNotes); };
            Button fileButton = CreateFlatButton("FileButton", Path.GetFileName(path));
            fileButton.Enabled = select != null;
            fileButton.Click += delegate { select(path); };

            var row = new NoteRow { DeleteButton = deleteButton, FileButton = fileButton };
            try
            {
                createContent(row, path);
            }
            catch (Exception ex)
            {
                if (!NoteStore.IsExpected(ex))
                {
                    throw;
                }

                // 読み込めないファイルが 1 つあっても、ほかのメモは表示する
                row.Content = new Label { Name = "ErrorLabel", Text = "読み込めませんでした。" };
                row.GetContentHeight = width => ErrorLabelHeight;
            }

            return row;
        }

        private void CreateTextContent(NoteRow row, string path)
        {
            string text = store.ReadText(path);
            var box = new TextBox
            {
                Name = "NoteBox",
                Multiline = true,
                ReadOnly = true,
                MaxLength = 0,
                Font = noteFont,
                Text = text
            };
            box.MouseWheel += (sender, e) =>
            {
                // テキスト ボックスの中ではなく、一覧をスクロールする
                ((HandledMouseEventArgs)e).Handled = true;
                textPage.ScrollByWheel(e.Delta);
            };
            row.Content = box;
            row.GetContentHeight = width =>
            {
                int height = MeasureTextHeight(box, text, width);
                box.ScrollBars = height > MaxTextHeight ? ScrollBars.Vertical : ScrollBars.None;
                return Math.Min(height, MaxTextHeight);
            };
        }

        private void CreateImageContent(NoteRow row, string path)
        {
            Bitmap thumbnail;
            using (Bitmap image = ImageUtility.LoadWithoutLock(path))
            {
                // 最大 50 件の画像を元の大きさのまま保持すると、メモリが不足することがある
                thumbnail = ImageUtility.CreateThumbnail(image, int.MaxValue, PictureHeight);
            }

            var picture = new PictureBox
            {
                Name = "NotePicture",
                Image = thumbnail,
                SizeMode = PictureBoxSizeMode.Zoom,
                Cursor = Cursors.Hand
            };
            picture.Click += delegate { CopyImage(path); };
            picture.Disposed += delegate { thumbnail.Dispose(); };
            row.Content = picture;
            row.GetContentHeight = width => PictureHeight;
        }

        private static int MeasureTextHeight(TextBox box, string text, int width)
        {
            if (text.Length > MaxMeasureLength)
            {
                return int.MaxValue;
            }

            // 枠と、テキスト ボックスの内側の余白の分だけ狭くして、折り返した高さを求める
            const int HorizontalPadding = 10;
            const int VerticalPadding = 8;
            const TextFormatFlags Flags = TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix
                | TextFormatFlags.NoPadding | TextFormatFlags.ExpandTabs;
            int height = TextRenderer.MeasureText(text, box.Font, new Size(width - HorizontalPadding, int.MaxValue), Flags).Height;
            return Math.Max(height, box.Font.Height) + VerticalPadding;
        }

        private void Run(string operation, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                if (!NoteStore.IsExpected(ex))
                {
                    throw;
                }

                // 例外のメッセージにはパスなどが含まれるので、失敗したことだけを表示する
                statusLabel.Text = operation + "に失敗しました。";
            }
        }

        private static Label CreateLabel(string name)
        {
            return new Label
            {
                Name = name,
                Dock = DockStyle.Bottom,
                Height = 20,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,

                // 名前に含まれる & をそのまま表示する
                UseMnemonic = false
            };
        }

        private static Button CreateButton(string name, string text, Action click)
        {
            var button = new Button { Name = name, Text = text, Width = 100 };
            button.Click += delegate { click(); };
            return button;
        }

        private static Button CreateFlatButton(string name, string text)
        {
            return new Button { Name = name, Text = text, FlatStyle = FlatStyle.Flat, UseMnemonic = false };
        }
    }
}
