using System;
using System.Globalization;
using System.IO;
using System.Threading;

namespace CommonUtil.Tests
{
    public class AssemblyUtilityTests
    {
        private string assemblyPath;
        private DateTime lastWriteTime;
        private CultureInfo originalCulture;

        [SetUp]
        public void SetUp()
        {
            assemblyPath = typeof(AssemblyUtility).Assembly.Location;
            lastWriteTime = File.GetLastWriteTime(assemblyPath);
            originalCulture = Thread.CurrentThread.CurrentCulture;
        }

        [TearDown]
        public void TearDown()
        {
            Thread.CurrentThread.CurrentCulture = originalCulture;
        }

        [Test]
        public void GetBuildDateString_ReturnsLastWriteDate()
        {
            string expected = lastWriteTime.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            Assert.AreEqual(expected, AssemblyUtility.GetBuildDateString());
        }

        [Test]
        public void GetBuildDateTimeString_ReturnsLastWriteDateTime()
        {
            string expected = lastWriteTime.ToString("yyyyMMdd_HHmm_ss", CultureInfo.InvariantCulture);
            Assert.AreEqual(expected, AssemblyUtility.GetBuildDateTimeString());
        }

        [Test]
        public void GetBuildStrings_NonGregorianCulture_UseGregorianYear()
        {
            // 既定の暦が仏暦のカルチャ（西暦 + 543 年）
            Thread.CurrentThread.CurrentCulture = new CultureInfo("th-TH");
            string year = lastWriteTime.Year.ToString("0000", CultureInfo.InvariantCulture);
            Assert.AreEqual(year, AssemblyUtility.GetBuildDateString().Substring(0, 4));
            Assert.AreEqual(year, AssemblyUtility.GetBuildDateTimeString().Substring(0, 4));
        }

        [Test]
        public void CanBeInheritedButNotInstantiated()
        {
            // static class は継承できないため、protected コンストラクターを持つ通常のクラスにしている
            Assert.IsInheritable(typeof(AssemblyUtility));
            Assert.IsFalse(typeof(AssemblyUtility).IsAbstract);
            Assert.AreEqual(0, typeof(AssemblyUtility).GetConstructors().Length);
        }

        [Test]
        public void DerivedClass_CanUseBuildDateTime()
        {
            Assert.AreEqual(lastWriteTime, DerivedAssemblyUtility.GetValue());
        }

        /// <summary>継承できることを確認するための派生クラス。</summary>
        private sealed class DerivedAssemblyUtility : AssemblyUtility
        {
            public static DateTime GetValue()
            {
                return GetBuildDateTime();
            }
        }
    }
}
