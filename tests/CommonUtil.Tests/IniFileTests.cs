using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace CommonUtil.Tests
{
    public class IniFileTests
    {
        private string workDirectory;
        private string path;

        [SetUp]
        public void SetUp()
        {
            workDirectory = Path.Combine(Path.GetTempPath(), "CommonUtil.Tests." + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(workDirectory);
            path = Path.Combine(workDirectory, "settings.ini");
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
        public void SaveAndLoad_ReturnsSameValues()
        {
            var ini = new IniFile();
            ini.SetString("画面", "タイトル", "設定①のテスト😀");
            ini.SetInt32("数値", "int", int.MinValue);
            ini.SetInt64("数値", "long", long.MaxValue);
            ini.SetDouble("数値", "double", 0.1);
            ini.SetBoolean("真偽値", "a", true);
            ini.SetBoolean("真偽値", "b", false);
            ini.SetString("", "共通", "x");
            ini.Save(path);

            IniFile loaded = IniFile.Load(path);
            Assert.AreEqual("設定①のテスト😀", loaded.GetString("画面", "タイトル", null));
            Assert.AreEqual(int.MinValue, loaded.GetInt32("数値", "int", 0));
            Assert.AreEqual(long.MaxValue, loaded.GetInt64("数値", "long", 0));
            Assert.AreEqual(0.1, loaded.GetDouble("数値", "double", 0));
            Assert.AreEqual(true, loaded.GetBoolean("真偽値", "a", false));
            Assert.AreEqual(false, loaded.GetBoolean("真偽値", "b", true));
            Assert.AreEqual("x", loaded.GetString("", "共通", null));
        }

        [TestCase("")]
        [TestCase(" ")]
        [TestCase(" a ")]
        [TestCase("\ta")]
        [TestCase("　全角の空白　")]
        [TestCase("\"")]
        [TestCase("\"\"")]
        [TestCase("\"a\"")]
        [TestCase("\"a\" \"b\"")]
        [TestCase("\"a")]
        [TestCase("a\"")]
        [TestCase(" \"a\" ")]
        [TestCase("; a")]
        [TestCase("# a")]
        [TestCase("a ; b")]
        [TestCase("a=b=c")]
        [TestCase("=")]
        [TestCase("[a]")]
        [TestCase("C:\\temp\\new")]
        public void SetString_RoundTrips(string value)
        {
            var ini = new IniFile();
            ini.SetString("s", "new", value);
            ini.SetString("s", "changed", "before");
            ini.SetString("s", "changed", value);
            Assert.AreEqual(value, ini.GetString("s", "new", null));
            ini.Save(path);

            IniFile loaded = IniFile.Load(path);
            Assert.AreEqual(value, loaded.GetString("s", "new", null));
            Assert.AreEqual(value, loaded.GetString("s", "changed", null));
            Assert.AreEqual(2, loaded.GetKeys("s").Count);
        }

        [TestCase(0.0)]
        [TestCase(-1.5)]
        [TestCase(0.1)]
        [TestCase(0.84551240822557006)]
        [TestCase(double.MaxValue)]
        [TestCase(double.MinValue)]
        [TestCase(double.Epsilon)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.NegativeInfinity)]
        public void SetDouble_RoundTrips(double value)
        {
            var ini = new IniFile();
            ini.SetDouble("s", "k", value);
            Assert.AreEqual(value, ini.GetDouble("s", "k", 123));
        }

        [Test]
        public void Get_ReturnsDefaultWhenMissing()
        {
            IniFile ini = Parse("[s]\nk=1\n");
            Assert.AreEqual("既定", ini.GetString("s", "none", "既定"));
            Assert.AreEqual(null, ini.GetString("none", "k", null));
            Assert.AreEqual(5, ini.GetInt32("", "k", 5));
            Assert.AreEqual(6L, ini.GetInt64("s", "none", 6));
            Assert.AreEqual(1.5, ini.GetDouble("s", "none", 1.5));
            Assert.AreEqual(true, ini.GetBoolean("s", "none", true));
        }

        [TestCase("abc")]
        [TestCase("")]
        [TestCase("1,000")]
        [TestCase("99999999999999999999x")]
        public void Get_ReturnsDefaultWhenNotConvertible(string value)
        {
            var ini = new IniFile();
            ini.SetString("s", "k", value);
            Assert.AreEqual(5, ini.GetInt32("s", "k", 5));
            Assert.AreEqual(6L, ini.GetInt64("s", "k", 6));
            Assert.AreEqual(1.5, ini.GetDouble("s", "k", 1.5));
            Assert.AreEqual(true, ini.GetBoolean("s", "k", true));
        }

        [Test]
        public void GetInt32_ReturnsDefaultWhenOutOfRangeOrFraction()
        {
            IniFile ini = Parse("[s]\na=2147483648\nb=1.5\n");
            Assert.AreEqual(5, ini.GetInt32("s", "a", 5));
            Assert.AreEqual(2147483648L, ini.GetInt64("s", "a", 0));
            Assert.AreEqual(5, ini.GetInt32("s", "b", 5));
        }

        [TestCase("true", true)]
        [TestCase("TRUE", true)]
        [TestCase("Yes", true)]
        [TestCase("on", true)]
        [TestCase("1", true)]
        [TestCase("False", false)]
        [TestCase("no", false)]
        [TestCase("OFF", false)]
        [TestCase("0", false)]
        public void GetBoolean_AcceptsCommonNotations(string value, bool expected)
        {
            IniFile ini = Parse("[s]\nk=" + value + "\n");
            Assert.AreEqual(expected, ini.GetBoolean("s", "k", !expected));
        }

        [Test]
        public void Numbers_DoNotDependOnCurrentCulture()
        {
            CultureInfo original = Thread.CurrentThread.CurrentCulture;
            try
            {
                var culture = new CultureInfo("de-DE");
                culture.NumberFormat.NegativeSign = "~";
                Thread.CurrentThread.CurrentCulture = culture;

                var ini = new TestIniFile();
                ini.SetDouble("s", "d", -1.5);
                ini.SetInt32("s", "i", -2);
                Assert.AreEqual(Lines("[s]", "d=-1.5", "i=-2"), ini.Text);
                Assert.AreEqual(-1.5, ini.GetDouble("s", "d", 0));
                Assert.AreEqual(-2, ini.GetInt32("s", "i", 0));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = original;
            }
        }

        [Test]
        public void Load_ParsesLines()
        {
            IniFile ini = Parse(
                "global = 0\n; comment=1\n  # comment=2\n [ Sec A ] ; 説明\n  Key One =  a b  \nquoted = \" x \"\n"
                + "=no key\nno equal\nempty=\n[broken\n[b]\nk=v ; not comment");
            Assert.SequenceEqual(new[] { "", "Sec A", "b" }, ini.GetSectionNames());
            Assert.SequenceEqual(new[] { "global" }, ini.GetKeys(""));
            Assert.SequenceEqual(new[] { "Key One", "quoted", "empty" }, ini.GetKeys("Sec A"));
            Assert.AreEqual("a b", ini.GetString("Sec A", "Key One", null));
            Assert.AreEqual(" x ", ini.GetString("Sec A", "quoted", null));
            Assert.AreEqual("", ini.GetString("Sec A", "empty", null));
            Assert.AreEqual("v ; not comment", ini.GetString("b", "k", null));
        }

        [Test]
        public void Names_IgnoreCase()
        {
            var ini = new TestIniFile("[Main]\nKey=1\n");
            Assert.AreEqual("1", ini.GetString("MAIN", "kEY", null));
            ini.SetString("main", "KEY", "2");
            Assert.AreEqual("[Main]\nKey=2\n", ini.Text);
            Assert.IsTrue(ini.ContainsSection("mAIN"));
            Assert.IsTrue(ini.RemoveKey("main", "key"));
            Assert.IsTrue(ini.RemoveSection("main"));
        }

        [Test]
        public void Duplicates_UseFirstKeyAndRemoveAll()
        {
            const string text = "[a]\nk=1\nk=2\n[b]\nx=1\n[A]\nk=3\nn=4\n";
            var ini = new TestIniFile(text);
            Assert.SequenceEqual(new[] { "a", "b" }, ini.GetSectionNames());
            Assert.SequenceEqual(new[] { "k", "n" }, ini.GetKeys("a"));
            Assert.AreEqual("1", ini.GetString("a", "k", null));
            Assert.AreEqual("4", ini.GetString("a", "n", null));

            ini.SetString("a", "k", "9");
            Assert.AreEqual("[a]\nk=9\nk=2\n[b]\nx=1\n[A]\nk=3\nn=4\n", ini.Text);

            Assert.IsTrue(ini.RemoveKey("a", "k"));
            Assert.IsFalse(ini.ContainsKey("a", "k"));

            ini = new TestIniFile(text);
            Assert.IsTrue(ini.RemoveSection("a"));
            Assert.AreEqual("[b]\nx=1\n", ini.Text);
        }

        [Test]
        public void Save_KeepsUnchangedTextExactly()
        {
            const string text = "; 先頭\r\n\r\n  [ a ]  ; x\r\n k  =  \"v\"  \n\n# c\r不明な行\r\n[b]\r\n\r\n";
            byte[] bytes = new UTF8Encoding(false).GetBytes(text);
            File.WriteAllBytes(path, bytes);

            IniFile ini = IniFile.Load(path);
            ini.SetString("a", "k", "v");
            ini.Save(path);
            Assert.SequenceEqual(bytes, File.ReadAllBytes(path));
        }

        [Test]
        public void SetString_KeepsCommentsBlankLinesAndOrder()
        {
            var ini = new TestIniFile("; 先頭\n\n[a]\n; k の説明\nk = 1\nl=2\n\n; b の説明\n[b]\nm=3");
            ini.SetString("a", "k", "x");
            ini.SetString("a", "new", "y");
            ini.SetString("b", "n", "4");
            ini.SetString("c", "o", "5");
            Assert.AreEqual(
                "; 先頭\n\n[a]\n; k の説明\nk = x\nl=2\nnew=y\n\n; b の説明\n[b]\nm=3\nn=4\n\n[c]\no=5\n",
                ini.Text);
        }

        [Test]
        public void SetString_AddsKeyToSectionWithoutKeys()
        {
            var ini = new TestIniFile("; 先頭\n[a]\n\n[b]");
            ini.SetString("a", "k", "1");
            ini.SetString("b", "k", "2");
            ini.SetString("", "g", "0");
            Assert.AreEqual("g=0\n; 先頭\n[a]\nk=1\n\n[b]\nk=2\n", ini.Text);
        }

        [Test]
        public void SetString_CreatesText()
        {
            var ini = new TestIniFile();
            ini.SetString("a", "k", "1");
            ini.SetString("b", "k", " 2");
            Assert.AreEqual(Lines("[a]", "k=1", "", "[b]", "k=\" 2\""), ini.Text);
        }

        [Test]
        public void RemoveKey_RemovesOnlyKeyLine()
        {
            var ini = new TestIniFile("[a]\n; 説明\nk=1\nl=2\n");
            Assert.IsTrue(ini.RemoveKey("a", "k"));
            Assert.IsFalse(ini.RemoveKey("a", "k"));
            Assert.IsFalse(ini.RemoveKey("none", "l"));
            Assert.AreEqual("[a]\n; 説明\nl=2\n", ini.Text);
        }

        [Test]
        public void RemoveSection_KeepsCommentOfNextSection()
        {
            var ini = new TestIniFile("g=0\n[a]\n; a の説明\nk=1\n\n; b の説明\n; 2 行目\n[b]\nk=2\n; 末尾\n");
            Assert.IsTrue(ini.RemoveSection("a"));
            Assert.IsFalse(ini.RemoveSection("a"));
            Assert.AreEqual("g=0\n; b の説明\n; 2 行目\n[b]\nk=2\n; 末尾\n", ini.Text);

            // 見出しより上のコメントは、削除するセクションの説明でも残す
            Assert.IsTrue(ini.RemoveSection("b"));
            Assert.AreEqual("g=0\n; b の説明\n; 2 行目\n", ini.Text);
        }

        [Test]
        public void RemoveSection_EmptyNameRemovesOnlyKeys()
        {
            var ini = new TestIniFile("; 先頭\ng=0\n\n[a]\nk=1\n");
            Assert.IsTrue(ini.ContainsSection(""));
            Assert.IsTrue(ini.RemoveSection(""));
            Assert.IsFalse(ini.RemoveSection(""));
            Assert.IsFalse(ini.ContainsSection(""));
            Assert.AreEqual("; 先頭\n\n[a]\nk=1\n", ini.Text);
        }

        [Test]
        public void ContainsSectionAndKey_ReturnWhetherExists()
        {
            IniFile ini = Parse("[a]\nk=\n[empty]\n");
            Assert.IsTrue(ini.ContainsKey("a", "k"));
            Assert.IsFalse(ini.ContainsKey("a", "x"));
            Assert.IsTrue(ini.ContainsSection("empty"));
            Assert.IsFalse(ini.ContainsSection("x"));
            Assert.IsEmpty(ini.GetKeys("empty"));
            Assert.IsEmpty(ini.GetKeys("x"));
            Assert.IsEmpty(new IniFile().GetSectionNames());
        }

        [Test]
        public void Encoding_IsUsedForLoadAndSave()
        {
            Encoding shiftJis = Encoding.GetEncoding(932);
            var ini = new IniFile();
            ini.SetString("設定", "名前", "日本語");
            ini.Save(path, shiftJis);
            Assert.AreEqual(shiftJis, ini.Encoding);
            Assert.AreEqual(Lines("[設定]", "名前=日本語"), shiftJis.GetString(File.ReadAllBytes(path)));

            // 文字コードを指定しない保存では、読み込んだときの文字コードを使う
            IniFile loaded = IniFile.Load(path, shiftJis);
            loaded.SetString("設定", "名前", "変更");
            loaded.Save(path);
            Assert.AreEqual("変更", IniFile.Load(path, shiftJis).GetString("設定", "名前", null));
        }

        [Test]
        public void Save_KeepsBomOfLoadedFile()
        {
            File.WriteAllText(path, "[a]\nk=1\n", new UTF8Encoding(true));
            IniFile ini = IniFile.Load(path);
            Assert.SequenceEqual(new[] { "a" }, ini.GetSectionNames());
            ini.Save(path);
            Assert.AreEqual((byte)0xEF, File.ReadAllBytes(path)[0]);

            File.WriteAllText(path, "[a]\nk=1\n", Encoding.Unicode);
            ini = IniFile.Load(path);
            Assert.AreEqual("1", ini.GetString("a", "k", null));
            ini.Save(path);
            Assert.AreEqual("[a]\nk=1\n", File.ReadAllText(path, Encoding.Unicode));

            new IniFile().Save(path);
            Assert.AreEqual(0, File.ReadAllBytes(path).Length);
        }

        [Test]
        public void Save_CreatesDirectoryAndLeavesNoTemporaryFile()
        {
            string target = Path.Combine(workDirectory, "x", "y", "a.ini");
            var ini = new IniFile();
            ini.SetInt32("a", "k", 1);
            ini.Save(target);
            ini.SetInt32("a", "k", 2);
            ini.Save(target);
            Assert.AreEqual(2, IniFile.Load(target).GetInt32("a", "k", 0));
            Assert.SequenceEqual(new[] { target }, Directory.GetFiles(Path.GetDirectoryName(target)));
        }

        [Test]
        public void Load_ThrowsWhenFileDoesNotExist()
        {
            Assert.Throws<FileNotFoundException>(() => IniFile.Load(path));
        }

        [TestCase("a\nb")]
        [TestCase("a\r")]
        public void SetString_ThrowsWhenValueContainsNewLine(string value)
        {
            var ini = new IniFile();
            Assert.Throws<ArgumentException>(() => ini.SetString("s", "k", value));
            Assert.IsFalse(ini.ContainsSection("s"));
        }

        [TestCase("a]")]
        [TestCase(" a")]
        [TestCase("a\nb")]
        public void SetString_ThrowsWhenSectionIsInvalid(string section)
        {
            Assert.Throws<ArgumentException>(() => new IniFile().SetString(section, "k", "v"));
        }

        [TestCase("")]
        [TestCase("a=b")]
        [TestCase("a ")]
        [TestCase(";a")]
        [TestCase("#a")]
        [TestCase("[a")]
        [TestCase("a\nb")]
        public void SetString_ThrowsWhenKeyIsInvalid(string key)
        {
            Assert.Throws<ArgumentException>(() => new IniFile().SetString("s", key, "v"));
        }

        [Test]
        public void Methods_ThrowWhenArgumentIsNullOrEmpty()
        {
            var ini = new IniFile();
            Assert.Throws<ArgumentNullException>(() => IniFile.Load(null));
            Assert.Throws<ArgumentException>(() => IniFile.Load(""));
            Assert.Throws<ArgumentNullException>(() => IniFile.Load(path, null));
            Assert.Throws<ArgumentNullException>(() => ini.Save(null));
            Assert.Throws<ArgumentException>(() => ini.Save(""));
            Assert.Throws<ArgumentNullException>(() => ini.Save(path, null));
            Assert.Throws<ArgumentNullException>(() => ini.Encoding = null);
            Assert.Throws<ArgumentNullException>(() => ini.GetString(null, "k", ""));
            Assert.Throws<ArgumentNullException>(() => ini.GetString("s", null, ""));
            Assert.Throws<ArgumentException>(() => ini.GetString("s", "", ""));
            Assert.Throws<ArgumentNullException>(() => ini.SetString(null, "k", "v"));
            Assert.Throws<ArgumentNullException>(() => ini.SetString("s", null, "v"));
            Assert.Throws<ArgumentNullException>(() => ini.SetString("s", "k", null));
            Assert.Throws<ArgumentNullException>(() => ini.GetKeys(null));
            Assert.Throws<ArgumentNullException>(() => ini.ContainsSection(null));
            Assert.Throws<ArgumentNullException>(() => ini.ContainsKey("s", null));
            Assert.Throws<ArgumentNullException>(() => ini.RemoveKey("s", null));
            Assert.Throws<ArgumentNullException>(() => ini.RemoveSection(null));
        }

        [Test]
        public void IniFile_IsInheritable()
        {
            Assert.IsInheritable(typeof(IniFile));

            File.WriteAllText(path, "[a]\nk=有効\n");
            TestIniFile ini = TestIniFile.LoadTest(path);
            Assert.AreEqual(true, ini.GetBoolean("a", "k", false));
            Assert.AreEqual("[a]\nk=有効\n", ini.Text);
        }

        private static IniFile Parse(string text)
        {
            return new TestIniFile(text);
        }

        private static string Lines(params string[] lines)
        {
            return string.Join(Environment.NewLine, lines) + Environment.NewLine;
        }

        private class TestIniFile : IniFile
        {
            public TestIniFile()
            {
            }

            public TestIniFile(string text)
            {
                SetText(text);
            }

            public string Text
            {
                get { return GetText(); }
            }

            public static TestIniFile LoadTest(string path)
            {
                return Load(path, Encoding.UTF8, () => new TestIniFile());
            }

            protected override bool TryParseBoolean(string text, out bool value)
            {
                value = text == "有効";
                return value || base.TryParseBoolean(text, out value);
            }
        }
    }
}
