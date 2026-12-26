// バージョン: 1.0.1（変更点は doc/src/AssemblyUtility/index.html の「更新履歴」を参照）

using System;
using System.Globalization;
using System.IO;
using System.Reflection;

namespace CommonUtil
{
    /// <summary>
    /// アセンブリの情報を取得するメソッドを提供します。
    /// </summary>
    public class AssemblyUtility
    {
        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected AssemblyUtility()
        {
        }

        /// <summary>
        /// 実行中のアセンブリのビルド日付（ファイルの最終書き込み日時）を yyyyMMdd 形式の文字列で返します。
        /// </summary>
        /// <returns>ビルド日付の文字列。</returns>
        public static string GetBuildDateString()
        {
            // 和暦などのカルチャでも西暦になるよう、カルチャを固定する
            return GetBuildDateTime().ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// 実行中のアセンブリのビルド日時（ファイルの最終書き込み日時）を yyyyMMdd_HHmm_ss 形式の文字列で返します。
        /// </summary>
        /// <returns>ビルド日時の文字列。</returns>
        public static string GetBuildDateTimeString()
        {
            return GetBuildDateTime().ToString("yyyyMMdd_HHmm_ss", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// 実行中のアセンブリのビルド日時（ファイルの最終書き込み日時）を返します。
        /// </summary>
        /// <returns>ビルド日時（ローカル時刻）。</returns>
        protected static DateTime GetBuildDateTime()
        {
            return File.GetLastWriteTime(Assembly.GetExecutingAssembly().Location);
        }
    }
}
