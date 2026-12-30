using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace CommonUtil.Tests
{
    public class JsonUtilityTests
    {
        private const string SampleJson =
            "{\"name\":\"東京\",\"count\":3,\"big\":3000000000,\"rate\":1.5,\"ok\":true,\"none\":null,\"numberText\":\"12\","
            + "\"a\":{\"b\":[10,{\"c\":\"x\"}]},\"matrix\":[[1,2],[3,4]],\"person\":{\"name\":\"佐藤\",\"age\":20,\"tags\":[\"p\",\"q\"]}}";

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
        public void Serialize_ReturnsCompactJson()
        {
            var person = new Person { Name = "佐藤", Age = 20, Tags = new List<string> { "p", "q" } };
            Assert.AreEqual("{\"Name\":\"佐藤\",\"Age\":20,\"Tags\":[\"p\",\"q\"]}", JsonUtility.Serialize(person));
            Assert.AreEqual("null", JsonUtility.Serialize(null));
        }

        [Test]
        public void Serialize_Indented_ReturnsFormattedJson()
        {
            var value = new Dictionary<string, object>
            {
                { "a", new object[] { 1, "x,{:}\"\\" } },
                { "b", new object[0] }
            };
            string expected = string.Join(Environment.NewLine, new[]
            {
                "{",
                "  \"a\": [",
                "    1,",
                "    \"x,{:}\\\"\\\\\"",
                "  ],",
                "  \"b\": []",
                "}"
            });
            Assert.AreEqual(expected, JsonUtility.Serialize(value, true));
        }

        [Test]
        public void Serialize_CircularReference_Throws()
        {
            var node = new Node();
            node.Next = node;
            Assert.Throws<InvalidOperationException>(() => JsonUtility.Serialize(node));
        }

        [Test]
        public void Deserialize_ConvertsToType()
        {
            Person person = JsonUtility.Deserialize<Person>("{\"name\":\"佐藤\",\"Age\":20,\"Tags\":[\"p\",\"q\"],\"unknown\":1}");
            Assert.AreEqual("佐藤", person.Name);
            Assert.AreEqual(20, person.Age);
            Assert.SequenceEqual(new[] { "p", "q" }, person.Tags);
            Assert.SequenceEqual(new[] { 1, 2 }, JsonUtility.Deserialize<List<int>>("[1,2]"));
            Assert.AreEqual(null, JsonUtility.Deserialize<Person>("null"));
        }

        [Test]
        public void DateTime_UsesDateFormatAndIsReadAsUtc()
        {
            var date = new DateTime(2026, 12, 29, 1, 2, 3, DateTimeKind.Utc);
            string json = JsonUtility.Serialize(date);
            Assert.IsTrue(json.StartsWith("\"\\/Date(", StringComparison.Ordinal), json);

            DateTime actual = JsonUtility.Deserialize<DateTime>(json);
            Assert.AreEqual(date, actual);
            Assert.AreEqual(DateTimeKind.Utc, actual.Kind);
            Assert.AreEqual(date, JsonUtility.Deserialize<DateTime>("\"2026-12-29T01:02:03Z\"").ToUniversalTime());
        }

        [Test]
        public void LongerThanDefaultLimit_CanBeConverted()
        {
            // JavaScriptSerializer の既定の上限は 2,097,152 文字
            string text = new string('a', 2100000);
            string json = JsonUtility.Serialize(text);
            Assert.AreEqual(text.Length, JsonUtility.Deserialize<string>(json).Length);
        }

        [TestCase("")]
        [TestCase("  ")]
        [TestCase("{")]
        [TestCase("{\"a\":}")]
        [TestCase("[1,2")]
        [TestCase("[1] x")]
        [TestCase("\"abc")]
        public void InvalidJson_ThrowsFormatExceptionOrReturnsFalse(string json)
        {
            Assert.Throws<FormatException>(() => JsonUtility.Parse(json));
            Assert.Throws<FormatException>(() => JsonUtility.Deserialize<Person>(json));
            Assert.Throws<FormatException>(() => JsonUtility.Format(json));

            object root;
            Assert.IsFalse(JsonUtility.TryParse(json, out root));
            Assert.AreEqual(null, root);
            Person person;
            Assert.IsFalse(JsonUtility.TryDeserialize(json, out person));
            Assert.AreEqual(null, person);
        }

        [TestCase("\"abc\"")]
        [TestCase("{\"name\":\"dummy-secret\"")]
        [TestCase("{\"name\":dummy-secret}")]
        [TestCase("\"dummy-secret\"")]
        public void Deserialize_Failure_DoesNotExposeJson(string json)
        {
            FormatException ex = Assert.Throws<FormatException>(() => JsonUtility.Deserialize<int>(json));
            Assert.IsFalse(ex.ToString().Contains("dummy-secret"));
            Assert.AreEqual(null, ex.InnerException);
        }

        [TestCase("null")]
        [TestCase("1.5")]
        public void Deserialize_TypeMismatch_ThrowsFormatExceptionOrReturnsFalse(string json)
        {
            Assert.Throws<FormatException>(() => JsonUtility.Deserialize<int>(json));
            int value;
            Assert.IsFalse(JsonUtility.TryDeserialize(json, out value));
            Assert.AreEqual(0, value);
        }

        [Test]
        public void NullJson_ThrowsOrReturnsFalse()
        {
            Assert.Throws<ArgumentNullException>(() => JsonUtility.Deserialize<int>(null));
            Assert.Throws<ArgumentNullException>(() => JsonUtility.Parse(null));
            Assert.Throws<ArgumentNullException>(() => JsonUtility.Format(null));
            object root;
            Assert.IsFalse(JsonUtility.TryParse(null, out root));
        }

        [Test]
        public void TryDeserialize_ValidJson_ReturnsTrue()
        {
            int number;
            Assert.IsTrue(JsonUtility.TryDeserialize("5", out number));
            Assert.AreEqual(5, number);
            object root;
            Assert.IsTrue(JsonUtility.TryParse("null", out root));
            Assert.AreEqual(null, root);
        }

        [Test]
        public void GetValue_ReturnsValueAtPath()
        {
            object root = JsonUtility.Parse(SampleJson);
            Assert.AreEqual("東京", JsonUtility.GetValue<string>(root, "name"));
            Assert.AreEqual(3, JsonUtility.GetValue<int>(root, "count"));
            Assert.AreEqual(3000000000L, JsonUtility.GetValue<long>(root, "big"));
            Assert.AreEqual(1.5, JsonUtility.GetValue<double>(root, "rate"));
            Assert.AreEqual(1.5m, JsonUtility.GetValue<decimal>(root, "rate"));
            Assert.IsTrue(JsonUtility.GetValue<bool>(root, "ok"));
            Assert.AreEqual(12, JsonUtility.GetValue<int>(root, "numberText"));
            Assert.AreEqual("3", JsonUtility.GetValue<string>(root, "count"));
            Assert.AreEqual(10, JsonUtility.GetValue<int>(root, "a.b[0]"));
            Assert.AreEqual("x", JsonUtility.GetValue<string>(root, "a.b[1].c"));
            Assert.AreEqual(3, JsonUtility.GetValue<int>(root, "matrix[1][0]"));
            Assert.SequenceEqual(new[] { 1, 2 }, JsonUtility.GetValue<int[]>(root, "matrix[0]"));
            Assert.AreEqual(2, JsonUtility.GetValue<int>(JsonUtility.Parse("[1,2]"), "[1]"));

            Person person = JsonUtility.GetValue<Person>(root, "person");
            Assert.AreEqual("佐藤", person.Name);
            Assert.SequenceEqual(new[] { "p", "q" }, person.Tags);
        }

        [Test]
        public void GetValue_Null_IsConvertedOnlyToNullableType()
        {
            object root = JsonUtility.Parse(SampleJson);
            Assert.AreEqual(null, JsonUtility.GetValue<string>(root, "none"));
            Assert.AreEqual(null, JsonUtility.GetValue<int?>(root, "none"));
            Assert.AreEqual(null, JsonUtility.GetValue<string>(root, "none", "default"));
            Assert.AreEqual(-1, JsonUtility.GetValue<int>(root, "none", -1));
            Assert.Throws<FormatException>(() => JsonUtility.GetValue<int>(root, "none"));
        }

        [TestCase("missing")]
        [TestCase("Name")]
        [TestCase("name.x")]
        [TestCase("name[0]")]
        [TestCase("a.b[2]")]
        [TestCase("a.b.c")]
        [TestCase("a[0]")]
        [TestCase("none.x")]
        public void GetValue_Missing_ThrowsOrReturnsDefault(string path)
        {
            object root = JsonUtility.Parse(SampleJson);
            Assert.Throws<KeyNotFoundException>(() => JsonUtility.GetValue<object>(root, path));
            Assert.AreEqual(-1, JsonUtility.GetValue(root, path, -1));
            int value;
            Assert.IsFalse(JsonUtility.TryGetValue(root, path, out value));
            Assert.AreEqual(0, value);
        }

        [Test]
        public void GetValue_CannotConvert_ThrowsOrReturnsDefault()
        {
            object root = JsonUtility.Parse(SampleJson);
            Assert.Throws<FormatException>(() => JsonUtility.GetValue<int>(root, "name"));
            Assert.Throws<FormatException>(() => JsonUtility.GetValue<int>(root, "rate"));
            Assert.AreEqual(-1, JsonUtility.GetValue(root, "name", -1));
            int value;
            Assert.IsFalse(JsonUtility.TryGetValue(root, "name", out value));
            Assert.IsTrue(JsonUtility.TryGetValue(root, "count", out value));
            Assert.AreEqual(3, value);
        }

        [TestCase(".a")]
        [TestCase("a.")]
        [TestCase("a..b")]
        [TestCase("a.[0]")]
        [TestCase("a[")]
        [TestCase("a[]")]
        [TestCase("a[x]")]
        [TestCase("a[-1]")]
        [TestCase("a[0]b")]
        [TestCase("a]")]
        [TestCase("")]
        public void GetValue_InvalidPath_Throws(string path)
        {
            object root = JsonUtility.Parse(SampleJson);
            int value;
            Assert.Throws<ArgumentException>(() => JsonUtility.GetValue<int>(root, path));
            Assert.Throws<ArgumentException>(() => JsonUtility.GetValue(root, path, -1));
            Assert.Throws<ArgumentException>(() => JsonUtility.TryGetValue(root, path, out value));
        }

        [Test]
        public void GetValue_NullArguments()
        {
            Assert.Throws<ArgumentNullException>(() => JsonUtility.GetValue<int>(1, null));
            Assert.AreEqual(-1, JsonUtility.GetValue(null, "a", -1));
        }

        [Test]
        public void Format_KeepsValuesAndOrder()
        {
            string expected = string.Join(Environment.NewLine, new[]
            {
                "{",
                "  \"b\": 1.50,",
                "  \"a\": {},",
                "  \"c\": [",
                "    [],",
                "    \"x  y\"",
                "  ]",
                "}"
            });
            string json = " { \"b\" :1.50, \"a\":{ },\r\n\"c\":[ [\t], \"x  y\"] } ";
            Assert.AreEqual(expected, JsonUtility.Format(json));
            Assert.AreEqual(expected, JsonUtility.Format(expected));
            Assert.AreEqual("1", JsonUtility.Format(" 1 "));
        }

        [Test]
        public void WriteFile_CreatesDirectoryAndWritesUtf8WithoutBom()
        {
            string path = Path.Combine(workDirectory, "sub", "a.json");
            var value = new Dictionary<string, object> { { "名前", "東京" } };

            JsonUtility.WriteFile(path, value);
            Assert.SequenceEqual(Encoding.UTF8.GetBytes("{\"名前\":\"東京\"}"), File.ReadAllBytes(path));

            JsonUtility.WriteFile(path, value, true);
            Assert.AreEqual(JsonUtility.Serialize(value, true), File.ReadAllText(path));
            Assert.AreEqual("東京", JsonUtility.GetValue<string>(JsonUtility.ReadFile<object>(path), "名前"));
        }

        [Test]
        public void WriteFile_SerializationFails_KeepsExistingFile()
        {
            string path = Path.Combine(workDirectory, "a.json");
            JsonUtility.WriteFile(path, 1);
            var node = new Node();
            node.Next = node;
            Assert.Throws<InvalidOperationException>(() => JsonUtility.WriteFile(path, node));
            Assert.AreEqual("1", File.ReadAllText(path));
        }

        [Test]
        public void ReadFile_WithBom_CanRead()
        {
            string path = Path.Combine(workDirectory, "bom.json");
            Directory.CreateDirectory(workDirectory);
            File.WriteAllText(path, "{\"Name\":\"佐藤\"}", new UTF8Encoding(true));

            Assert.AreEqual("佐藤", JsonUtility.ReadFile<Person>(path).Name);
            Person person;
            Assert.IsTrue(JsonUtility.TryReadFile(path, out person));
            Assert.AreEqual("佐藤", person.Name);
        }

        [Test]
        public void ReadFile_InvalidOrMissing_ThrowsOrReturnsFalse()
        {
            Directory.CreateDirectory(workDirectory);
            string invalid = Path.Combine(workDirectory, "invalid.json");
            string missing = Path.Combine(workDirectory, "missing.json");
            File.WriteAllText(invalid, "{");

            Assert.Throws<FormatException>(() => JsonUtility.ReadFile<object>(invalid));
            Assert.Throws<FileNotFoundException>(() => JsonUtility.ReadFile<object>(missing));

            object value;
            Assert.IsFalse(JsonUtility.TryReadFile(invalid, out value));
            Assert.IsFalse(JsonUtility.TryReadFile(missing, out value));
            Assert.IsFalse(JsonUtility.TryReadFile(workDirectory, out value));
            Assert.AreEqual(null, value);
        }

        [Test]
        public void File_InvalidPath_Throws()
        {
            object value;
            Assert.Throws<ArgumentNullException>(() => JsonUtility.ReadFile<object>(null));
            Assert.Throws<ArgumentException>(() => JsonUtility.TryReadFile(string.Empty, out value));
            Assert.Throws<ArgumentNullException>(() => JsonUtility.WriteFile(null, 1));
        }

        [Test]
        public void SerializerBehavior_MatchesDocument()
        {
            // JavaScriptSerializer の動作のうち、ドキュメントに書いているものを確認する
            string json = JsonUtility.Serialize("<>&'");
            Assert.AreEqual("\"\\u003c\\u003e\\u0026\\u0027\"", json);
            Assert.AreEqual("<>&'", JsonUtility.Deserialize<string>(json));
            Assert.AreEqual("1", JsonUtility.Serialize(DayOfWeek.Monday));
            Assert.AreEqual("x", JsonUtility.GetValue<string>(JsonUtility.Parse("{'a':'x'}"), "a"));
            Assert.AreEqual(typeof(object[]), JsonUtility.Parse("[1]").GetType());
            Assert.AreEqual(typeof(Dictionary<string, object>), JsonUtility.Parse("{}").GetType());
        }

        [Test]
        public void TooDeep_Throws()
        {
            object value = 1;
            for (int i = 0; i < 200; i++)
            {
                value = new[] { value };
            }

            Assert.Throws<ArgumentException>(() => JsonUtility.Serialize(value));
            Assert.Throws<FormatException>(() => JsonUtility.Parse(new string('[', 200) + new string(']', 200)));
        }

        [Test]
        public void CanBeInheritedButNotInstantiated()
        {
            Assert.IsInheritable(typeof(JsonUtility));
            Assert.IsFalse(typeof(JsonUtility).IsAbstract);
            Assert.AreEqual(0, typeof(JsonUtility).GetConstructors().Length);
        }

        [Test]
        public void DerivedClass_CanUseProtectedMembers()
        {
            Assert.AreEqual(int.MaxValue, DerivedJsonUtility.GetMaxJsonLength());
            Assert.SequenceEqual(new object[] { "a", "b", 0 }, DerivedJsonUtility.Split("a.b[0]"));
        }

        public class Person
        {
            public string Name { get; set; }

            public int Age { get; set; }

            public List<string> Tags { get; set; }
        }

        public class Node
        {
            public Node Next { get; set; }
        }

        /// <summary>継承できることを確認するための派生クラス。</summary>
        private sealed class DerivedJsonUtility : JsonUtility
        {
            public static int GetMaxJsonLength()
            {
                JavaScriptSerializer serializer = CreateSerializer();
                return serializer.MaxJsonLength;
            }

            public static IList<object> Split(string path)
            {
                return SplitPath(path);
            }
        }
    }
}
