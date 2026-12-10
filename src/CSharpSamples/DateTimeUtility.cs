using System;

namespace CSharpSamples
{
    /// <summary>
    /// 日付と時刻を扱うメソッドを提供します。
    /// </summary>
    public class DateTimeUtility
    {
        /// <summary>Unix 時間の基準日時（1970-01-01 00:00:00 UTC）。</summary>
        protected static readonly DateTime UnixEpoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。このクラスは静的メソッドだけを持つため、インスタンスは作りません。
        /// </summary>
        protected DateTimeUtility()
        {
        }

        /// <summary>
        /// 指定した日付の月の初日（時刻は 0 時）を返します。
        /// </summary>
        /// <param name="value">基準の日付。</param>
        /// <returns>月の初日。<see cref="DateTime.Kind"/> は <paramref name="value"/> と同じです。</returns>
        public static DateTime StartOfMonth(DateTime value)
        {
            return new DateTime(value.Year, value.Month, 1, 0, 0, 0, value.Kind);
        }

        /// <summary>
        /// 指定した日付の月の末日（時刻は 0 時）を返します。
        /// </summary>
        /// <param name="value">基準の日付。</param>
        /// <returns>月の末日。<see cref="DateTime.Kind"/> は <paramref name="value"/> と同じです。</returns>
        public static DateTime EndOfMonth(DateTime value)
        {
            return new DateTime(value.Year, value.Month, DateTime.DaysInMonth(value.Year, value.Month), 0, 0, 0, value.Kind);
        }

        /// <summary>
        /// 日時を Unix 時間（1970-01-01 00:00:00 UTC からの秒数）に変換します。
        /// <see cref="DateTimeKind.Unspecified"/> の値はローカル時刻として扱います。
        /// </summary>
        /// <param name="value">変換する日時。</param>
        /// <returns>Unix 時間（秒）。1 秒未満は切り捨てます。</returns>
        public static long ToUnixTimeSeconds(DateTime value)
        {
            DateTime utc = value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime();
            long ticks = utc.Ticks - UnixEpoch.Ticks;
            long seconds = ticks / TimeSpan.TicksPerSecond;
            if (ticks < 0 && ticks % TimeSpan.TicksPerSecond != 0)
            {
                seconds--;
            }

            return seconds;
        }

        /// <summary>
        /// Unix 時間（1970-01-01 00:00:00 UTC からの秒数）を UTC の日時に変換します。
        /// </summary>
        /// <param name="seconds">Unix 時間（秒）。</param>
        /// <returns><see cref="DateTimeKind.Utc"/> の日時。</returns>
        public static DateTime FromUnixTimeSeconds(long seconds)
        {
            return UnixEpoch.AddSeconds(seconds);
        }

        /// <summary>
        /// 誕生日と基準日から満年齢を求めます。
        /// </summary>
        /// <param name="birthDate">誕生日。</param>
        /// <param name="today">基準日。</param>
        /// <returns>満年齢。</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="today"/> が <paramref name="birthDate"/> より前の場合。</exception>
        public static int GetAge(DateTime birthDate, DateTime today)
        {
            if (today.Date < birthDate.Date)
            {
                throw new ArgumentOutOfRangeException("today", today, "基準日は誕生日以降の日付を指定してください。");
            }

            int age = today.Year - birthDate.Year;
            if (today.Month < birthDate.Month || (today.Month == birthDate.Month && today.Day < birthDate.Day))
            {
                age--;
            }

            return age;
        }
    }
}
