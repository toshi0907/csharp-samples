// バージョン: 1.0.1（変更点は doc/src/GlobalStopWatch/index.html の「更新履歴」を参照）

using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace CommonUtil
{
    /// <summary>
    /// ID（文字列）ごとにストップウォッチを管理して経過時間を計測します。
    /// </summary>
    public class GlobalStopWatch
    {
        private static readonly object syncRoot = new object();

        private static readonly Dictionary<string, Stopwatch> dicSw = new Dictionary<string, Stopwatch>();

        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected GlobalStopWatch()
        {
        }

        /// <summary>
        /// ストップウォッチの操作を排他するためのロック オブジェクトを取得します。
        /// </summary>
        protected static object SyncRoot
        {
            get { return syncRoot; }
        }

        /// <summary>
        /// 指定した ID のストップウォッチの計測を開始（再開）します。
        /// </summary>
        /// <param name="strID">ストップウォッチの ID。</param>
        public static void Start(string strID)
        {
            lock (syncRoot)
            {
                GetStopwatch(strID).Start();
            }
        }

        /// <summary>
        /// 指定した ID のストップウォッチの計測を停止します。
        /// </summary>
        /// <param name="strID">ストップウォッチの ID。</param>
        public static void Stop(string strID)
        {
            lock (syncRoot)
            {
                GetStopwatch(strID).Stop();
            }
        }

        /// <summary>
        /// 指定した ID のストップウォッチを停止し、経過時間を 0 にします。
        /// </summary>
        /// <param name="strID">ストップウォッチの ID。</param>
        public static void Reset(string strID)
        {
            lock (syncRoot)
            {
                GetStopwatch(strID).Reset();
            }
        }

        /// <summary>
        /// 指定した ID のストップウォッチの経過時間を 0 にして計測を開始します。
        /// </summary>
        /// <param name="strID">ストップウォッチの ID。</param>
        public static void Restart(string strID)
        {
            lock (syncRoot)
            {
                GetStopwatch(strID).Restart();
            }
        }

        /// <summary>
        /// 指定した ID のストップウォッチの経過時間を返します。
        /// </summary>
        /// <param name="strID">ストップウォッチの ID。</param>
        /// <returns>経過時間。</returns>
        public static TimeSpan Elapsed(string strID)
        {
            lock (syncRoot)
            {
                return GetStopwatch(strID).Elapsed;
            }
        }

        /// <summary>
        /// 指定した ID のストップウォッチの経過時間をミリ秒で返します。
        /// </summary>
        /// <param name="strID">ストップウォッチの ID。</param>
        /// <returns>経過時間（ミリ秒）。</returns>
        public static long ElapsedMilliseconds(string strID)
        {
            lock (syncRoot)
            {
                return GetStopwatch(strID).ElapsedMilliseconds;
            }
        }

        /// <summary>
        /// 指定した ID のストップウォッチの経過時間（ミリ秒）をコンソールに出力します。
        /// </summary>
        /// <param name="strID">ストップウォッチの ID。</param>
        /// <param name="strAdditionalInfo">経過時間の後ろに出力する追加情報。</param>
        public static void ConsoleWriteElapsedMs(string strID, string strAdditionalInfo = "")
        {
            // 出力中に他のスレッドを待たせないよう、経過時間の取得だけをロックする
            long elapsedMilliseconds = ElapsedMilliseconds(strID);
            Console.WriteLine("GSW[{0}] {1}ms {2}", strID, elapsedMilliseconds, strAdditionalInfo);
        }

        /// <summary>
        /// 指定した ID のストップウォッチを返します。未登録の場合は新しく作成して計測を開始し、登録します。
        /// </summary>
        /// <param name="strID">ストップウォッチの ID。</param>
        /// <returns>指定した ID のストップウォッチ。</returns>
        protected static Stopwatch GetStopwatch(string strID)
        {
            ThrowIfNull(strID, "strID");

            lock (syncRoot)
            {
                Stopwatch sw;
                if (!dicSw.TryGetValue(strID, out sw))
                {
                    sw = new Stopwatch();
                    sw.Start();
                    dicSw.Add(strID, sw);
                }

                return sw;
            }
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
    }
}
