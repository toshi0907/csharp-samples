// バージョン: 2.0.1（変更点は doc/src/ConsoleUtility/index.html の「更新履歴」を参照）

using System;
using System.IO;
using System.Text;

namespace CommonUtil
{
    /// <summary>
    /// コンソール出力を扱うメソッドを提供します。
    /// </summary>
    public class ConsoleUtility
    {
        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected ConsoleUtility()
        {
        }

        /// <summary>
        /// コンソールの標準出力を、指定したファイルへの出力に切り替えます。
        /// </summary>
        /// <param name="strFilePath">出力先のファイルのパス。</param>
        /// <param name="append">既にあるファイルに追記する場合は true、上書きする場合は false。</param>
        public static void SetLogRedirect(string strFilePath, bool append = false)
        {
            ThrowIfNullOrEmpty(strFilePath, "strFilePath");

            // 切り替えた後も標準出力として使い続けるため、ここでは閉じない
            // 既定のエンコーディングは不正な文字（片方だけのサロゲートなど）で例外を投げるため、置き換えるものを指定する
            var writer = new StreamWriter(strFilePath, append, new UTF8Encoding(false));
            writer.AutoFlush = true;
            Console.SetOut(TextWriter.Synchronized(writer));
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

        /// <summary>
        /// 文字列が null または空文字列の場合に例外を投げます。
        /// </summary>
        private static void ThrowIfNullOrEmpty(string value, string paramName)
        {
            ThrowIfNull(value, paramName);
            if (value.Length == 0)
            {
                throw new ArgumentException("空文字列は指定できません。", paramName);
            }
        }
    }
}
