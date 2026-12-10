using System;
using System.IO;

namespace CSharpSamples.Tests
{
    // Excel が必要な操作は CI で実行できないため、Excel を起動せずに確認できる部分をテストする
    public class ExcelFileTests
    {
        [TestCase(1, "A")]
        [TestCase(26, "Z")]
        [TestCase(27, "AA")]
        [TestCase(52, "AZ")]
        [TestCase(53, "BA")]
        [TestCase(702, "ZZ")]
        [TestCase(703, "AAA")]
        [TestCase(16384, "XFD")]
        public void ColumnNumberToName_ReturnsName(int number, string expected)
        {
            Assert.AreEqual(expected, ExcelFile.ColumnNumberToName(number));
        }

        [TestCase(0)]
        [TestCase(16385)]
        public void ColumnNumberToName_OutOfRange_Throws(int number)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ExcelFile.ColumnNumberToName(number));
        }

        [TestCase("A", 1)]
        [TestCase("z", 26)]
        [TestCase("aA", 27)]
        [TestCase("XFD", 16384)]
        public void ColumnNameToNumber_ReturnsNumber(string name, int expected)
        {
            Assert.AreEqual(expected, ExcelFile.ColumnNameToNumber(name));
        }

        [TestCase("A1")]
        [TestCase("Ａ")]
        [TestCase("XFE")]
        [TestCase("AAAAAAAAAAAAAAAAAAAA")]
        public void ColumnNameToNumber_Invalid_Throws(string name)
        {
            Assert.Throws<ArgumentException>(() => ExcelFile.ColumnNameToNumber(name));
        }

        [Test]
        public void ColumnNameToNumber_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => ExcelFile.ColumnNameToNumber(null));
        }

        [Test]
        public void ColumnNumberToName_RoundTrip()
        {
            for (int i = 1; i <= ExcelFile.MaxColumnNumber; i++)
            {
                Assert.AreEqual(i, ExcelFile.ColumnNameToNumber(ExcelFile.ColumnNumberToName(i)));
            }
        }

        [TestCase(1, 1, "A1")]
        [TestCase(3, 2, "B3")]
        [TestCase(1048576, 16384, "XFD1048576")]
        public void ToAddress_ReturnsAddress(int row, int column, string expected)
        {
            Assert.AreEqual(expected, ExcelFile.ToAddress(row, column));
        }

        [TestCase(0, 1)]
        [TestCase(1, 0)]
        public void ToAddress_OutOfRange_Throws(int row, int column)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ExcelFile.ToAddress(row, column));
        }

        [Test]
        public void ToZeroBasedArray_Scalar_ReturnsOneByOne()
        {
            object[,] result = ExcelFile.ToZeroBasedArray("abc");
            Assert.AreEqual(1, result.GetLength(0));
            Assert.AreEqual(1, result.GetLength(1));
            Assert.AreEqual("abc", result[0, 0]);
        }

        [Test]
        public void ToZeroBasedArray_Null_ReturnsOneByOneNull()
        {
            object[,] result = ExcelFile.ToZeroBasedArray(null);
            Assert.AreEqual(1, result.Length);
            Assert.AreEqual(null, result[0, 0]);
        }

        [Test]
        public void ToZeroBasedArray_OneBasedArray_ShiftsIndexes()
        {
            // Excel の Range.Value は添字が 1 から始まる配列を返す
            var source = (object[,])Array.CreateInstance(typeof(object), new[] { 2, 3 }, new[] { 1, 1 });
            source[1, 1] = "a";
            source[1, 3] = 1.5;
            source[2, 2] = "b";

            object[,] result = ExcelFile.ToZeroBasedArray(source);

            Assert.AreEqual(0, result.GetLowerBound(0));
            Assert.AreEqual(0, result.GetLowerBound(1));
            Assert.AreEqual(2, result.GetLength(0));
            Assert.AreEqual(3, result.GetLength(1));
            Assert.AreEqual("a", result[0, 0]);
            Assert.AreEqual(1.5, result[0, 2]);
            Assert.AreEqual("b", result[1, 1]);
            Assert.AreEqual(null, result[1, 0]);
        }

        [Test]
        public void ToZeroBasedArray_OneDimensionalArray_Throws()
        {
            Assert.Throws<ArgumentException>(() => ExcelFile.ToZeroBasedArray(new object[] { 1, 2 }));
        }

        [TestCase("a.xlsx", 51)]
        [TestCase("a.XLSM", 52)]
        [TestCase(@"C:\data\a.xls", 56)]
        [TestCase("a.csv", 6)]
        public void GetFileFormat_ReturnsFormat(string path, int expected)
        {
            Assert.AreEqual(expected, ExcelFile.GetFileFormat(path));
        }

        [TestCase("a.txt")]
        [TestCase("a")]
        public void GetFileFormat_Unsupported_Throws(string path)
        {
            Assert.Throws<NotSupportedException>(() => ExcelFile.GetFileFormat(path));
        }

        [Test]
        public void Open_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => ExcelFile.Open(null, true));
        }

        [Test]
        public void Open_Empty_Throws()
        {
            Assert.Throws<ArgumentException>(() => ExcelFile.Open("", true));
        }

        [Test]
        public void Open_MissingFile_ThrowsBeforeStartingExcel()
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".xlsx");
            Assert.Throws<FileNotFoundException>(() => ExcelFile.Open(path, true));
        }
    }
}
