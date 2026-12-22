using System;

namespace CommonUtil.Tests
{
    public class DateTimeUtilityTests
    {
        [Test]
        public void StartOfMonth_ReturnsFirstDay()
        {
            Assert.AreEqual(new DateTime(2024, 2, 1), DateTimeUtility.StartOfMonth(new DateTime(2024, 2, 15, 13, 45, 0)));
        }

        [TestCase(2024, 2, 29)]
        [TestCase(2023, 2, 28)]
        [TestCase(2024, 12, 31)]
        public void EndOfMonth_ReturnsLastDay(int year, int month, int expectedDay)
        {
            Assert.AreEqual(new DateTime(year, month, expectedDay), DateTimeUtility.EndOfMonth(new DateTime(year, month, 10, 8, 0, 0)));
        }

        [Test]
        public void StartOfMonth_KeepsKind()
        {
            Assert.AreEqual(DateTimeKind.Utc, DateTimeUtility.StartOfMonth(new DateTime(2024, 2, 15, 0, 0, 0, DateTimeKind.Utc)).Kind);
        }

        [Test]
        public void ToUnixTimeSeconds_Utc()
        {
            Assert.AreEqual(1700000000L, DateTimeUtility.ToUnixTimeSeconds(new DateTime(2023, 11, 14, 22, 13, 20, DateTimeKind.Utc)));
        }

        [Test]
        public void ToUnixTimeSeconds_BeforeEpoch_RoundsDown()
        {
            Assert.AreEqual(-1L, DateTimeUtility.ToUnixTimeSeconds(new DateTime(1969, 12, 31, 23, 59, 59, 500, DateTimeKind.Utc)));
        }

        [Test]
        public void FromUnixTimeSeconds_ReturnsUtc()
        {
            DateTime result = DateTimeUtility.FromUnixTimeSeconds(1700000000L);
            Assert.AreEqual(new DateTime(2023, 11, 14, 22, 13, 20), result);
            Assert.AreEqual(DateTimeKind.Utc, result.Kind);
        }

        [Test]
        public void ToUnixTimeSeconds_Local_RoundTrips()
        {
            DateTime local = new DateTime(2024, 5, 1, 9, 0, 0, DateTimeKind.Local);
            Assert.AreEqual(local, DateTimeUtility.FromUnixTimeSeconds(DateTimeUtility.ToUnixTimeSeconds(local)).ToLocalTime());
        }

        [TestCase("2000-04-10", "2024-04-09", 23)]
        [TestCase("2000-04-10", "2024-04-10", 24)]
        [TestCase("2000-02-29", "2023-02-28", 22)]
        [TestCase("2000-02-29", "2023-03-01", 23)]
        public void GetAge(string birthDate, string today, int expected)
        {
            Assert.AreEqual(expected, DateTimeUtility.GetAge(DateTime.Parse(birthDate), DateTime.Parse(today)));
        }

        [Test]
        public void GetAge_TodayBeforeBirthDate_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => DateTimeUtility.GetAge(new DateTime(2000, 1, 2), new DateTime(2000, 1, 1)));
        }

        [TestCase(13, 45, 27, 123, "13:45 27.123sec")]
        [TestCase(9, 5, 3, 7, " 9: 5  3.7  sec")]
        [TestCase(0, 0, 0, 0, " 0: 0  0.0  sec")]
        public void FormatTime_PadsWithSpaces(int hour, int minute, int second, int millisecond, string expected)
        {
            Assert.AreEqual(expected, DerivedDateTimeUtility.CallFormatTime(new DateTime(2024, 2, 15, hour, minute, second, millisecond)));
        }

        [Test]
        public void GetNowDateTimeString_ReturnsCurrentTime()
        {
            DateTime before = DateTime.Now;
            string text = DateTimeUtility.GetNowDateTimeString();
            DateTime after = DateTime.Now;

            // 呼び出しの前後の時刻の間にある（1 ミリ秒ずつ書式化して一致するものを探す）
            bool found = DerivedDateTimeUtility.CallFormatTime(after) == text;
            for (DateTime time = before; !found && time <= after; time = time.AddMilliseconds(1))
            {
                found = DerivedDateTimeUtility.CallFormatTime(time) == text;
            }

            Assert.IsTrue(found, text);
        }

        [Test]
        public void CanBeInheritedButNotInstantiated()
        {
            // static class は継承できないため、protected コンストラクターを持つ通常のクラスにしている
            Assert.IsInheritable(typeof(DateTimeUtility));
            Assert.IsFalse(typeof(DateTimeUtility).IsAbstract);
            Assert.AreEqual(0, typeof(DateTimeUtility).GetConstructors().Length);
        }

        [Test]
        public void DerivedClass_CanUseProtectedMembers()
        {
            Assert.AreEqual(DateTimeUtility.FromUnixTimeSeconds(0), DerivedDateTimeUtility.GetUnixEpoch());
            Assert.AreEqual(new DateTime(2024, 3, 1), DerivedDateTimeUtility.StartOfNextMonth(new DateTime(2024, 2, 15)));
        }

        /// <summary>継承できることを確認するための派生クラス。</summary>
        private sealed class DerivedDateTimeUtility : DateTimeUtility
        {
            public static DateTime GetUnixEpoch()
            {
                return UnixEpoch;
            }

            public static string CallFormatTime(DateTime value)
            {
                return FormatTime(value);
            }

            public static DateTime StartOfNextMonth(DateTime value)
            {
                return StartOfMonth(value).AddMonths(1);
            }
        }
    }
}
