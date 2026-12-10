using System;

namespace CSharpSamples.Tests
{
    /// <summary>
    /// アサーションが失敗したことを表す例外。
    /// </summary>
    [Serializable]
    public class AssertionException : Exception
    {
        /// <summary>
        /// 失敗の内容を指定して初期化する。
        /// </summary>
        /// <param name="message">失敗の内容。</param>
        public AssertionException(string message)
            : base(message)
        {
        }
    }
}
