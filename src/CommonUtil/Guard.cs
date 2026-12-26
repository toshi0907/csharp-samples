// バージョン: 2.0.1（変更点は doc/src/Guard/index.html の「更新履歴」を参照）

using System;

namespace CommonUtil
{
    /// <summary>
    /// 引数の検証を行い、条件を満たさない場合に例外を投げるメソッドを提供します。
    /// </summary>
    public class Guard
    {
        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected Guard()
        {
        }

        /// <summary>
        /// 値が null でないことを確認します。
        /// </summary>
        /// <param name="value">検証する値。</param>
        /// <param name="paramName">引数名。</param>
        public static void NotNull(object value, string paramName)
        {
            if (value == null)
            {
                throw new ArgumentNullException(paramName);
            }
        }

        /// <summary>
        /// 文字列が null でも空文字列でもないことを確認します。
        /// </summary>
        /// <param name="value">検証する文字列。</param>
        /// <param name="paramName">引数名。</param>
        public static void NotNullOrEmpty(string value, string paramName)
        {
            NotNull(value, paramName);
            if (value.Length == 0)
            {
                throw new ArgumentException("空文字列は指定できません。", paramName);
            }
        }

        /// <summary>
        /// 文字列が null でも空白文字だけでもないことを確認します。
        /// </summary>
        /// <param name="value">検証する文字列。</param>
        /// <param name="paramName">引数名。</param>
        public static void NotNullOrWhiteSpace(string value, string paramName)
        {
            NotNull(value, paramName);
            if (value.Trim().Length == 0)
            {
                throw new ArgumentException("空文字列または空白文字だけの文字列は指定できません。", paramName);
            }
        }

        /// <summary>
        /// 値が指定した範囲（両端を含む）にあることを確認します。
        /// </summary>
        /// <param name="value">検証する値。</param>
        /// <param name="min">最小値。</param>
        /// <param name="max">最大値。</param>
        /// <param name="paramName">引数名。</param>
        public static void InRange(int value, int min, int max, string paramName)
        {
            if (value < min || value > max)
            {
                throw new ArgumentOutOfRangeException(
                    paramName,
                    value,
                    string.Format("{0} 以上 {1} 以下の値を指定してください。", min, max));
            }
        }
    }
}
