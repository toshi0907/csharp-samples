using System;
using System.Reflection;

namespace CSharpSamples.Tests
{
    /// <summary>
    /// テストを実行するコンソール アプリケーションの入口。
    /// </summary>
    public static class Program
    {
        /// <summary>
        /// テストを実行する。失敗が無ければ 0、あれば 1 を返す。
        /// </summary>
        /// <param name="args">実行するテストの名前（「クラス名.メソッド名」）に含まれる文字列。省略すると全件を実行する。</param>
        /// <returns>終了コード。</returns>
        [STAThread]
        public static int Main(string[] args)
        {
            // Windows フォームのコントロールを扱うテストがあるので、STA スレッドで実行する
            int failed = new TestRunner(Console.Out).Run(Assembly.GetExecutingAssembly(), args);
            return failed == 0 ? 0 : 1;
        }
    }
}
