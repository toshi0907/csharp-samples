// バージョン: 1.0.1（変更点は doc/src/Logger/index.html の「更新履歴」を参照）

using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace CommonUtil
{
    /// <summary>
    /// ログを日付別のファイルに出力します。
    /// </summary>
    public class Logger
    {
        /// <summary>
        /// ログファイルの拡張子です。
        /// </summary>
        protected const string FileExtension = ".log";

        /// <summary>
        /// ログファイルの名前に付ける日付の書式です。
        /// </summary>
        protected const string FileDateFormat = "yyyyMMdd";

        // 同じファイルに出力する Logger が複数あっても行が混ざらないよう、すべてのインスタンスで共有する
        private static readonly object SyncRoot = new object();

        private readonly string directoryPath;
        private readonly string name;
        private volatile LogLevel minimumLevel;

        /// <summary>
        /// すべてのレベルのログを出力するインスタンスを初期化します。
        /// </summary>
        /// <param name="directoryPath">ログファイルを置くフォルダのパス。</param>
        /// <param name="name">ログファイルの名前の先頭に付ける名前。</param>
        public Logger(string directoryPath, string name)
            : this(directoryPath, name, LogLevel.Debug)
        {
        }

        /// <summary>
        /// 出力する最低のレベルを指定してインスタンスを初期化します。
        /// </summary>
        /// <param name="directoryPath">ログファイルを置くフォルダのパス。</param>
        /// <param name="name">ログファイルの名前の先頭に付ける名前。</param>
        /// <param name="minimumLevel">出力する最低のレベル。</param>
        public Logger(string directoryPath, string name, LogLevel minimumLevel)
        {
            ThrowIfNullOrEmpty(directoryPath, "directoryPath");
            ThrowIfNullOrEmpty(name, "name");
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                throw new ArgumentException("ファイル名に使えない文字が含まれています。", "name");
            }

            ThrowIfInvalidLevel(minimumLevel, "minimumLevel");

            // 後でカレント ディレクトリが変わっても出力先が変わらないよう、絶対パスにしておく
            this.directoryPath = Path.GetFullPath(directoryPath);
            this.name = name;
            this.minimumLevel = minimumLevel;
        }

        /// <summary>
        /// ログの書き込みや古いログファイルの削除に失敗したときに発生します。
        /// </summary>
        public virtual event EventHandler<LogErrorEventArgs> ErrorOccurred;

        /// <summary>
        /// ログファイルを置くフォルダの絶対パスを取得します。
        /// </summary>
        public virtual string DirectoryPath
        {
            get { return directoryPath; }
        }

        /// <summary>
        /// ログファイルの名前の先頭に付ける名前を取得します。
        /// </summary>
        public virtual string Name
        {
            get { return name; }
        }

        /// <summary>
        /// 出力する最低のレベルを取得または設定します。
        /// </summary>
        public virtual LogLevel MinimumLevel
        {
            get
            {
                return minimumLevel;
            }

            set
            {
                ThrowIfInvalidLevel(value, "value");
                minimumLevel = value;
            }
        }

        /// <summary>
        /// Debug レベルのログを出力します。
        /// </summary>
        /// <param name="message">メッセージ。</param>
        public virtual void Debug(string message)
        {
            Write(LogLevel.Debug, message, null);
        }

        /// <summary>
        /// Info レベルのログを出力します。
        /// </summary>
        /// <param name="message">メッセージ。</param>
        public virtual void Info(string message)
        {
            Write(LogLevel.Info, message, null);
        }

        /// <summary>
        /// Warn レベルのログを出力します。
        /// </summary>
        /// <param name="message">メッセージ。</param>
        public virtual void Warn(string message)
        {
            Write(LogLevel.Warn, message, null);
        }

        /// <summary>
        /// Warn レベルのログを、例外の内容を付けて出力します。
        /// </summary>
        /// <param name="message">メッセージ。</param>
        /// <param name="exception">内容を出力する例外。</param>
        public virtual void Warn(string message, Exception exception)
        {
            Write(LogLevel.Warn, message, exception);
        }

        /// <summary>
        /// Error レベルのログを出力します。
        /// </summary>
        /// <param name="message">メッセージ。</param>
        public virtual void Error(string message)
        {
            Write(LogLevel.Error, message, null);
        }

        /// <summary>
        /// Error レベルのログを、例外の内容を付けて出力します。
        /// </summary>
        /// <param name="message">メッセージ。</param>
        /// <param name="exception">内容を出力する例外。</param>
        public virtual void Error(string message, Exception exception)
        {
            Write(LogLevel.Error, message, exception);
        }

        /// <summary>
        /// 指定したレベルのログを出力します。
        /// </summary>
        /// <param name="level">ログのレベル。</param>
        /// <param name="message">メッセージ。</param>
        public virtual void Write(LogLevel level, string message)
        {
            Write(level, message, null);
        }

        /// <summary>
        /// 指定したレベルのログを、例外の内容を付けて出力します。
        /// </summary>
        /// <param name="level">ログのレベル。</param>
        /// <param name="message">メッセージ。</param>
        /// <param name="exception">内容を出力する例外。null の場合はメッセージだけを出力する。</param>
        public virtual void Write(LogLevel level, string message, Exception exception)
        {
            ThrowIfInvalidLevel(level, "level");
            if (level < MinimumLevel)
            {
                return;
            }

            string path = null;
            string text = null;
            Exception error = null;
            try
            {
                lock (SyncRoot)
                {
                    // 行が時刻の順に並ぶよう、ロックの中で時刻を取得する
                    DateTime now = GetNow();
                    path = GetFilePath(now);
                    text = FormatEntry(now, level, message, exception);
                    AppendText(path, text);
                }
            }
            catch (Exception ex)
            {
                error = ex;
            }

            // 他のスレッドを待たせないよう、ロックの外で通知する
            if (error != null)
            {
                OnErrorOccurred(new LogErrorEventArgs(error, path, text));
            }
        }

        /// <summary>
        /// 指定した日付のログファイルのパスを返します。
        /// </summary>
        /// <param name="date">ログの日付。</param>
        /// <returns>ログファイルの絶対パス。</returns>
        public virtual string GetFilePath(DateTime date)
        {
            return Path.Combine(DirectoryPath, Name + "_" + date.ToString(FileDateFormat, CultureInfo.InvariantCulture) + FileExtension);
        }

        /// <summary>
        /// 保存日数を過ぎたログファイルを削除します。
        /// </summary>
        /// <param name="retentionDays">保存日数（今日より前の何日分を残すか）。</param>
        /// <returns>削除したファイルの数。</returns>
        public virtual int DeleteOldFiles(int retentionDays)
        {
            ThrowIfOutOfRange(retentionDays, 0, int.MaxValue, "retentionDays");

            string[] paths;
            try
            {
                if (!Directory.Exists(DirectoryPath))
                {
                    return 0;
                }

                paths = Directory.GetFiles(DirectoryPath);
            }
            catch (Exception ex)
            {
                OnErrorOccurred(new LogErrorEventArgs(ex, DirectoryPath, null));
                return 0;
            }

            DateTime today = GetNow().Date;
            int count = 0;
            foreach (string path in paths)
            {
                DateTime date;
                if (!TryGetFileDate(path, out date) || (today - date).Days <= retentionDays)
                {
                    continue;
                }

                Exception error = null;
                try
                {
                    File.Delete(path);
                    count++;
                }
                catch (Exception ex)
                {
                    error = ex;
                }

                if (error != null)
                {
                    OnErrorOccurred(new LogErrorEventArgs(error, path, null));
                }
            }

            return count;
        }

        /// <summary>
        /// ログの日時に使う現在の日時を返します。
        /// </summary>
        /// <returns>現在の日時。</returns>
        protected virtual DateTime GetNow()
        {
            return DateTime.Now;
        }

        /// <summary>
        /// ログ 1 件分の文字列（末尾の改行を含む）を作成します。
        /// </summary>
        /// <param name="time">ログの日時。</param>
        /// <param name="level">ログのレベル。</param>
        /// <param name="message">メッセージ。</param>
        /// <param name="exception">内容を出力する例外。無い場合は null。</param>
        /// <returns>ファイルに書き込む文字列。</returns>
        protected virtual string FormatEntry(DateTime time, LogLevel level, string message, Exception exception)
        {
            var builder = new StringBuilder();
            builder.Append(time.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture));
            builder.Append(" [").Append(level.ToString().ToUpperInvariant()).Append("] ");
            builder.Append(message).Append(Environment.NewLine);
            if (exception != null)
            {
                builder.Append(exception).Append(Environment.NewLine);
            }

            return builder.ToString();
        }

        /// <summary>
        /// ファイルの末尾に文字列を書き込みます。
        /// </summary>
        /// <param name="path">書き込むファイルのパス。</param>
        /// <param name="text">書き込む文字列。</param>
        protected virtual void AppendText(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            byte[] bytes = new UTF8Encoding(false).GetBytes(text);
            using (var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read))
            {
                stream.Write(bytes, 0, bytes.Length);
            }
        }

        /// <summary>
        /// パスがこのインスタンスのログファイルの場合に、ファイル名から日付を取得します。
        /// </summary>
        /// <param name="path">ファイルのパス。</param>
        /// <param name="date">ログの日付。</param>
        /// <returns>このインスタンスのログファイルの場合は true。</returns>
        protected virtual bool TryGetFileDate(string path, out DateTime date)
        {
            ThrowIfNull(path, "path");
            date = DateTime.MinValue;
            string fileName = Path.GetFileName(path);
            string prefix = Name + "_";

            // 長さも確認し、「<名前>_sub_yyyyMMdd.log」のような別のログや、日付の後に文字があるファイルを除く
            return fileName.Length == prefix.Length + FileDateFormat.Length + FileExtension.Length
                && fileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && fileName.EndsWith(FileExtension, StringComparison.OrdinalIgnoreCase)
                && DateTime.TryParseExact(
                    fileName.Substring(prefix.Length, FileDateFormat.Length),
                    FileDateFormat,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out date);
        }

        /// <summary>
        /// <see cref="ErrorOccurred"/> イベントを発生させます。
        /// </summary>
        /// <param name="e">失敗の内容。</param>
        protected virtual void OnErrorOccurred(LogErrorEventArgs e)
        {
            EventHandler<LogErrorEventArgs> handler = ErrorOccurred;
            if (handler != null)
            {
                handler(this, e);
            }
        }

        /// <summary>
        /// レベルが定義されていない値の場合に例外を投げます。
        /// </summary>
        private static void ThrowIfInvalidLevel(LogLevel level, string paramName)
        {
            ThrowIfOutOfRange((int)level, (int)LogLevel.Debug, (int)LogLevel.Error, paramName);
        }

        /// <summary>
        /// 値が null の場合に <see cref="ArgumentNullException"/> を投げます。
        /// </summary>
        private static void ThrowIfNull(object value, string paramName)
        {
            if (value == null)
            {
                throw new ArgumentNullException(paramName);
            }
        }

        /// <summary>
        /// 文字列が null または空文字列の場合に例外を投げます。
        /// </summary>
        private static void ThrowIfNullOrEmpty(string value, string paramName)
        {
            ThrowIfNull(value, paramName);
            if (value.Length == 0)
            {
                throw new ArgumentException("空文字列は指定できません。", paramName);
            }
        }

        /// <summary>
        /// 値が範囲外の場合に <see cref="ArgumentOutOfRangeException"/> を投げます。
        /// </summary>
        private static void ThrowIfOutOfRange(int value, int min, int max, string paramName)
        {
            if (value < min || value > max)
            {
                throw new ArgumentOutOfRangeException(
                    paramName,
                    value,
                    string.Format("{0} 以上 {1} 以下の値を指定してください。", min, max));
            }
        }
    }

    /// <summary>
    /// ログのレベルを表します。
    /// </summary>
    public enum LogLevel
    {
        /// <summary>
        /// 開発時の調査に使う詳細な情報です。
        /// </summary>
        Debug = 0,

        /// <summary>
        /// 通常の動作の記録です。
        /// </summary>
        Info = 1,

        /// <summary>
        /// 処理は続けられるが注意が必要な状態です。
        /// </summary>
        Warn = 2,

        /// <summary>
        /// 処理の失敗です。
        /// </summary>
        Error = 3
    }

    /// <summary>
    /// ログの書き込みや古いログファイルの削除に失敗した内容を表します。
    /// </summary>
    public class LogErrorEventArgs : EventArgs
    {
        private readonly Exception exception;
        private readonly string filePath;
        private readonly string text;

        /// <summary>
        /// 失敗の内容を指定してインスタンスを初期化します。
        /// </summary>
        /// <param name="exception">失敗の原因の例外。</param>
        /// <param name="filePath">対象のファイルのパス。</param>
        /// <param name="text">書き込めなかった文字列。</param>
        public LogErrorEventArgs(Exception exception, string filePath, string text)
        {
            if (exception == null)
            {
                throw new ArgumentNullException("exception");
            }

            this.exception = exception;
            this.filePath = filePath;
            this.text = text;
        }

        /// <summary>
        /// 失敗の原因の例外を取得します。
        /// </summary>
        public virtual Exception Exception
        {
            get { return exception; }
        }

        /// <summary>
        /// 対象のファイルのパスを取得します。
        /// </summary>
        public virtual string FilePath
        {
            get { return filePath; }
        }

        /// <summary>
        /// 書き込めなかった文字列を取得します。
        /// </summary>
        public virtual string Text
        {
            get { return text; }
        }
    }
}
