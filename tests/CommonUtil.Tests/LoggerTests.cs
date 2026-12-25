using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace CommonUtil.Tests
{
    public class LoggerTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 25, 1, 2, 3, 45);

        private string workDirectory;

        [SetUp]
        public void SetUp()
        {
            workDirectory = Path.Combine(Path.GetTempPath(), "CommonUtil.Tests." + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(workDirectory))
            {
                Directory.Delete(workDirectory, true);
            }
        }

        [Test]
        public void Write_CreatesDirectoryAndAppendsFormattedLines()
        {
            var logger = new TestLogger(Path.Combine(workDirectory, "a", "b"), "app");
            logger.Debug("デバッグ");
            logger.Info("情報");
            logger.Warn("警告");
            logger.Error("エラー");
            logger.Write(LogLevel.Info, null);

            string path = Path.Combine(workDirectory, "a", "b", "app_20261225.log");
            Assert.AreEqual(path, logger.GetFilePath(Now));
            Assert.AreEqual(
                Lines(
                    "2026-12-25 01:02:03.045 [DEBUG] デバッグ",
                    "2026-12-25 01:02:03.045 [INFO] 情報",
                    "2026-12-25 01:02:03.045 [WARN] 警告",
                    "2026-12-25 01:02:03.045 [ERROR] エラー",
                    "2026-12-25 01:02:03.045 [INFO] "),
                Encoding.UTF8.GetString(File.ReadAllBytes(path)));
        }

        [Test]
        public void Write_DoesNotDependOnCurrentCulture()
        {
            CultureInfo original = Thread.CurrentThread.CurrentCulture;
            try
            {
                // 和暦を使うカルチャでも西暦で出力する
                var culture = new CultureInfo("ja-JP");
                culture.DateTimeFormat.Calendar = new JapaneseCalendar();
                culture.DateTimeFormat.TimeSeparator = ".";
                Thread.CurrentThread.CurrentCulture = culture;

                var logger = new TestLogger(workDirectory, "app");
                logger.Info("a");
                Assert.AreEqual(Lines("2026-12-25 01:02:03.045 [INFO] a"), Read("app_20261225.log"));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = original;
            }
        }

        [Test]
        public void Write_DateChanged_SwitchesFile()
        {
            var logger = new TestLogger(workDirectory, "app");
            logger.CurrentTime = new DateTime(2026, 12, 31, 23, 59, 59, 999);
            logger.Info("前日");
            logger.CurrentTime = new DateTime(2027, 1, 1);
            logger.Info("翌日");

            Assert.AreEqual(Lines("2026-12-31 23:59:59.999 [INFO] 前日"), Read("app_20261231.log"));
            Assert.AreEqual(Lines("2027-01-01 00:00:00.000 [INFO] 翌日"), Read("app_20270101.log"));
        }

        [TestCase(LogLevel.Debug, "DEBUG,INFO,WARN,ERROR")]
        [TestCase(LogLevel.Info, "INFO,WARN,ERROR")]
        [TestCase(LogLevel.Warn, "WARN,ERROR")]
        [TestCase(LogLevel.Error, "ERROR")]
        public void Write_BelowMinimumLevel_IsNotWritten(LogLevel minimumLevel, string expected)
        {
            var logger = new TestLogger(workDirectory, "app", minimumLevel);
            Assert.AreEqual(minimumLevel, logger.MinimumLevel);
            WriteAllLevels(logger);
            Assert.AreEqual(expected, ReadLevels());
        }

        [Test]
        public void MinimumLevel_CanBeChanged()
        {
            var logger = new TestLogger(workDirectory, "app");
            Assert.AreEqual(LogLevel.Debug, logger.MinimumLevel);
            logger.MinimumLevel = LogLevel.Error;
            logger.Warn("a");
            Assert.IsFalse(Directory.Exists(workDirectory));

            logger.MinimumLevel = LogLevel.Warn;
            WriteAllLevels(logger);
            Assert.AreEqual("WARN,ERROR", ReadLevels());
        }

        [Test]
        public void Write_WithException_WritesTypeMessageAndStackTrace()
        {
            Exception exception = CreateThrownException();
            var logger = new TestLogger(workDirectory, "app");
            logger.Error("失敗", exception);
            logger.Warn("注意", exception);
            logger.Write(LogLevel.Info, "情報", exception);
            logger.Error("例外なし", null);

            string text = Read("app_20261225.log");
            Assert.AreEqual(
                Lines(
                    "2026-12-25 01:02:03.045 [ERROR] 失敗",
                    exception.ToString(),
                    "2026-12-25 01:02:03.045 [WARN] 注意",
                    exception.ToString(),
                    "2026-12-25 01:02:03.045 [INFO] 情報",
                    exception.ToString(),
                    "2026-12-25 01:02:03.045 [ERROR] 例外なし"),
                text);
            Assert.IsTrue(text.Contains("System.InvalidOperationException"), text);
            Assert.IsTrue(text.Contains("外側"), text);
            Assert.IsTrue(text.Contains("System.IO.IOException"), text);
            Assert.IsTrue(text.Contains("内側"), text);
            Assert.IsTrue(text.Contains("CreateThrownException"), text);
        }

        [Test]
        public void Write_FromMultipleThreads_KeepsAllLines()
        {
            const int ThreadCount = 8;
            const int LineCount = 100;

            // 同じファイルに出力する Logger が複数ある場合も確認する
            var loggers = new[] { new TestLogger(workDirectory, "app"), new TestLogger(workDirectory, "app") };
            var errors = new List<Exception>();
            foreach (TestLogger logger in loggers)
            {
                logger.ErrorOccurred += (sender, e) =>
                {
                    lock (errors)
                    {
                        errors.Add(e.Exception);
                    }
                };
            }

            string padding = new string('あ', 500);
            var expected = new List<string>();
            var threads = new List<Thread>();
            using (var start = new ManualResetEvent(false))
            {
                for (int i = 0; i < ThreadCount; i++)
                {
                    int id = i;
                    for (int j = 0; j < LineCount; j++)
                    {
                        expected.Add("2026-12-25 01:02:03.045 [INFO] " + id + "-" + j + padding);
                    }

                    var thread = new Thread(() =>
                    {
                        start.WaitOne();
                        for (int j = 0; j < LineCount; j++)
                        {
                            loggers[id % loggers.Length].Info(id + "-" + j + padding);
                        }
                    });
                    thread.IsBackground = true;
                    thread.Start();
                    threads.Add(thread);
                }

                start.Set();
                foreach (Thread thread in threads)
                {
                    Assert.IsTrue(thread.Join(60000), "書き込みが終わりません。");
                }
            }

            Assert.IsEmpty(errors);
            var actual = new List<string>(File.ReadAllLines(Path.Combine(workDirectory, "app_20261225.log")));
            expected.Sort(StringComparer.Ordinal);
            actual.Sort(StringComparer.Ordinal);
            Assert.SequenceEqual(expected, actual);
        }

        [Test]
        public void Write_FileIsLocked_RaisesEventWithoutThrowing()
        {
            var logger = new TestLogger(workDirectory, "app");
            var errors = new List<LogErrorEventArgs>();
            logger.Info("1");
            string path = logger.GetFilePath(Now);
            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                // イベントを登録していなくても例外は投げない
                Assert.DoesNotThrow(() => logger.Info("2"));

                logger.ErrorOccurred += (sender, e) =>
                {
                    Assert.IsTrue(object.ReferenceEquals(logger, sender));
                    errors.Add(e);
                };
                Assert.DoesNotThrow(() => logger.Info("3"));
            }

            logger.Info("4");
            Assert.AreEqual(1, errors.Count);
            Assert.IsTrue(errors[0].Exception is IOException);
            Assert.AreEqual(path, errors[0].FilePath);
            Assert.AreEqual(Lines("2026-12-25 01:02:03.045 [INFO] 3"), errors[0].Text);
            Assert.AreEqual(
                Lines("2026-12-25 01:02:03.045 [INFO] 1", "2026-12-25 01:02:03.045 [INFO] 4"),
                Read("app_20261225.log"));
        }

        [Test]
        public void DeleteOldFiles_DeletesOnlyExpiredLogFiles()
        {
            string[] expired = { "app_20261217.log", "APP_20250101.LOG" };
            string[] kept =
            {
                "app_20261218.log", "app_20261225.log", "app_20261226.log",
                "app_sub_20200101.log", "other_20200101.log", "app20200101.log", "app_.log", "app.log",
                "app_20200101.txt", "app_20200101.log1", "app_20200101.log.bak", "app_202001011.log", "app_2020010.log",
                "app_20201301.log", "app_2020 101.log", "my_app_20200101.log"
            };
            Directory.CreateDirectory(Path.Combine(workDirectory, "sub"));
            foreach (string fileName in expired)
            {
                File.WriteAllText(Path.Combine(workDirectory, fileName), "x");
            }

            foreach (string fileName in kept)
            {
                File.WriteAllText(Path.Combine(workDirectory, fileName), "x");
            }

            File.WriteAllText(Path.Combine(workDirectory, "sub", "app_20200101.log"), "x");
            Directory.CreateDirectory(Path.Combine(workDirectory, "app_20200102.log"));

            var logger = new TestLogger(workDirectory, "app");
            Assert.AreEqual(2, logger.DeleteOldFiles(7));

            var actual = new List<string>();
            foreach (string path in Directory.GetFiles(workDirectory))
            {
                actual.Add(Path.GetFileName(path));
            }

            Array.Sort(kept, StringComparer.Ordinal);
            actual.Sort(StringComparer.Ordinal);
            Assert.SequenceEqual(kept, actual);
            Assert.IsTrue(File.Exists(Path.Combine(workDirectory, "sub", "app_20200101.log")));
            Assert.IsTrue(Directory.Exists(Path.Combine(workDirectory, "app_20200102.log")));
        }

        [TestCase(0, 1)]
        [TestCase(1, 0)]
        [TestCase(int.MaxValue, 0)]
        public void DeleteOldFiles_RetentionDaysBoundary(int retentionDays, int expected)
        {
            var logger = new TestLogger(workDirectory, "app");
            logger.Info("今日");
            logger.CurrentTime = Now.AddDays(-1);
            logger.Info("昨日");
            logger.CurrentTime = Now;

            Assert.AreEqual(expected, logger.DeleteOldFiles(retentionDays));
            Assert.IsTrue(File.Exists(logger.GetFilePath(Now)));
        }

        [Test]
        public void DeleteOldFiles_DirectoryNotFound_ReturnsZero()
        {
            var logger = new TestLogger(workDirectory, "app");
            logger.ErrorOccurred += (sender, e) => { throw e.Exception; };
            Assert.AreEqual(0, logger.DeleteOldFiles(0));
            Assert.IsFalse(Directory.Exists(workDirectory));
        }

        [Test]
        public void DeleteOldFiles_FileInUse_RaisesEventAndContinues()
        {
            Directory.CreateDirectory(workDirectory);
            string locked = Path.Combine(workDirectory, "app_20260101.log");
            string deletable = Path.Combine(workDirectory, "app_20260102.log");
            File.WriteAllText(locked, "x");
            File.WriteAllText(deletable, "x");

            var logger = new TestLogger(workDirectory, "app");
            var errors = new List<LogErrorEventArgs>();
            logger.ErrorOccurred += (sender, e) => errors.Add(e);
            using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Assert.AreEqual(1, logger.DeleteOldFiles(7));
            }

            Assert.IsTrue(File.Exists(locked));
            Assert.IsFalse(File.Exists(deletable));
            Assert.AreEqual(1, errors.Count);
            Assert.IsTrue(errors[0].Exception is IOException);
            Assert.AreEqual(locked, errors[0].FilePath);
            Assert.AreEqual(null, errors[0].Text);
        }

        [Test]
        public void Constructor_RelativePath_IsConvertedToFullPath()
        {
            var logger = new Logger("logs", "app");
            Assert.AreEqual(Path.GetFullPath("logs"), logger.DirectoryPath);
            Assert.AreEqual("app", logger.Name);
        }

        [Test]
        public void InvalidArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => new Logger(null, "app"));
            Assert.Throws<ArgumentException>(() => new Logger(string.Empty, "app"));
            Assert.Throws<ArgumentNullException>(() => new Logger(workDirectory, null));
            Assert.Throws<ArgumentException>(() => new Logger(workDirectory, string.Empty));
            Assert.Throws<ArgumentException>(() => new Logger(workDirectory, "a/b"));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Logger(workDirectory, "app", (LogLevel)4));

            var logger = new TestLogger(workDirectory, "app", LogLevel.Error);
            Assert.Throws<ArgumentOutOfRangeException>(() => logger.MinimumLevel = (LogLevel)(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => logger.Write((LogLevel)(-1), "a"));
            Assert.Throws<ArgumentOutOfRangeException>(() => logger.DeleteOldFiles(-1));
            Assert.Throws<ArgumentNullException>(() => new LogErrorEventArgs(null, "a", "b"));
        }

        [Test]
        public void CanBeInherited()
        {
            Assert.IsInheritable(typeof(Logger));
            Assert.IsInheritable(typeof(LogErrorEventArgs));
        }

        [Test]
        public void DerivedClass_CanOverrideFormatAndOutput()
        {
            var logger = new MemoryLogger(workDirectory, "app");
            logger.Info("a");
            logger.Error("b");
            Assert.AreEqual("Info:a;Error:b;", logger.Output.ToString());
            Assert.IsFalse(Directory.Exists(workDirectory));
        }

        [Test]
        public void DerivedClass_FormatThrows_RaisesEvent()
        {
            var logger = new MemoryLogger(workDirectory, "app");
            var errors = new List<LogErrorEventArgs>();
            logger.ErrorOccurred += (sender, e) => errors.Add(e);
            Assert.DoesNotThrow(() => logger.Info(null));
            Assert.AreEqual(1, errors.Count);
            Assert.IsTrue(errors[0].Exception is NullReferenceException);
            Assert.AreEqual(null, errors[0].Text);
        }

        private static void WriteAllLevels(Logger logger)
        {
            logger.Debug("a");
            logger.Info("a");
            logger.Warn("a");
            logger.Error("a");
        }

        private static string Lines(params string[] lines)
        {
            return string.Join(Environment.NewLine, lines) + Environment.NewLine;
        }

        private static Exception CreateThrownException()
        {
            try
            {
                throw new InvalidOperationException("外側", new IOException("内側"));
            }
            catch (InvalidOperationException ex)
            {
                return ex;
            }
        }

        private string Read(string fileName)
        {
            return File.ReadAllText(Path.Combine(workDirectory, fileName), Encoding.UTF8);
        }

        private string ReadLevels()
        {
            var levels = new List<string>();
            foreach (string line in File.ReadAllLines(Path.Combine(workDirectory, "app_20261225.log")))
            {
                levels.Add(line.Split('[', ']')[1]);
            }

            return string.Join(",", levels);
        }

        /// <summary>現在の日時を指定できる派生クラス。</summary>
        private class TestLogger : Logger
        {
            public TestLogger(string directoryPath, string name)
                : base(directoryPath, name)
            {
                CurrentTime = Now;
            }

            public TestLogger(string directoryPath, string name, LogLevel minimumLevel)
                : base(directoryPath, name, minimumLevel)
            {
                CurrentTime = Now;
            }

            public DateTime CurrentTime { get; set; }

            protected override DateTime GetNow()
            {
                return CurrentTime;
            }
        }

        /// <summary>形式と出力先を変える派生クラス。</summary>
        private class MemoryLogger : Logger
        {
            private readonly StringBuilder output = new StringBuilder();

            public MemoryLogger(string directoryPath, string name)
                : base(directoryPath, name)
            {
            }

            public StringBuilder Output
            {
                get { return output; }
            }

            protected override string FormatEntry(DateTime time, LogLevel level, string message, Exception exception)
            {
                return level + ":" + message.Trim() + ";";
            }

            protected override void AppendText(string path, string text)
            {
                output.Append(text);
            }
        }
    }
}
