using System;

namespace CSharpSamples.Tests
{
    /// <summary>
    /// 引数付きのテスト メソッドに、1 回分の引数を指定する属性。複数付けると、その回数だけテストを実行する。
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class TestCaseAttribute : Attribute
    {
        private readonly object[] arguments;

        /// <summary>
        /// テスト メソッドに渡す引数を指定して初期化する。
        /// </summary>
        /// <param name="arguments">テスト メソッドに渡す引数。</param>
        public TestCaseAttribute(params object[] arguments)
        {
            // [TestCase(null)] と書くと配列自体が null になるので、null 1 個の引数として扱う
            this.arguments = arguments ?? new object[] { null };
        }

        /// <summary>
        /// テスト メソッドに渡す引数を取得する。
        /// </summary>
        public object[] Arguments
        {
            get { return (object[])arguments.Clone(); }
        }
    }
}
