// バージョン: 2.1.1（変更点は doc/src/DateTimeUtility/index.html の「更新履歴」を参照）

using System;

namespace CommonUtil
{
    /// <summary>
    /// 日付と時刻を扱うメソッドを提供します。
    /// </summary>
    public class DateTimeUtility
    {
        /// <summary>Unix 時間の基準日時（1970-01-01 00:00:00 UTC）。</summary>
        protected static readonly DateTime UnixEpoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected DateTimeUtility()
        {
        }

        /// <summary>
        /// 指定した日付の月の初日（時刻は 0 時）を返します。
        /// </summary>
        /// <param name="value">基準の日付。</param>
        /// <returns>月の初日。</returns>
        public static DateTime StartOfMonth(DateTime value)
        {
            return new DateTime(value.Year, value.Month, 1, 0, 0, 0, value.Kind);
        }

        /// <summary>
        /// 指定した日付の月の末日（時刻は 0 時）を返します。
        /// </summary>
        /// <param name="value">基準の日付。</param>
        /// <returns>月の末日。</returns>
        public static DateTime EndOfMonth(DateTime value)
        {
            return new DateTime(value.Year, value.Month, DateTime.DaysInMonth(value.Year, value.Month), 0, 0, 0, value.Kind);
        }

        /// <summary>
        /// 日時を Unix 時間（1970-01-01 00:00:00 UTC からの秒数）に変換します。
        /// </summary>
        /// <param name="value">変換する日時。</param>
        /// <returns>Unix 時間（秒）。</returns>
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

        /// <summary>
        /// 現在時刻（時・分・秒・ミリ秒）を表す文字列を返します。
        /// </summary>
        /// <returns>現在時刻の文字列。</returns>
        public static string GetNowDateTimeString()
        {
            return FormatTime(DateTime.Now);
        }

        /// <summary>
        /// 日時の時刻部分（時・分・秒・ミリ秒）を文字列にします。
        /// </summary>
        /// <param name="value">対象の日時。</param>
        /// <returns>時刻の文字列。</returns>
        protected static string FormatTime(DateTime value)
        {
            return string.Format("{0,2}:{1,2} {2,2}.{3,-3}sec", value.Hour, value.Minute, value.Second, value.Millisecond);
        }
    }
}
