using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

namespace CSharpSamples.Tests
{
    /// <summary>
    /// アセンブリ内の <see cref="TestAttribute"/> と <see cref="TestCaseAttribute"/> の付いたメソッドを探して実行する。
    /// </summary>
    public sealed class TestRunner
    {
        private readonly TextWriter output;

        /// <summary>
        /// 結果の出力先を指定して初期化する。
        /// </summary>
        /// <param name="output">結果の出力先。</param>
        public TestRunner(TextWriter output)
        {
            if (output == null)
            {
                throw new ArgumentNullException("output");
            }

            this.output = output;
        }

        /// <summary>
        /// テストを実行し、失敗した数を返す。
        /// </summary>
        /// <param name="assembly">テストを探すアセンブリ。</param>
        /// <param name="filters">実行するテストの名前（「クラス名.メソッド名」）に含まれる文字列。空なら全件を実行する。</param>
        /// <returns>失敗したテストの数。テストが 1 件も無いときは 1。</returns>
        public int Run(Assembly assembly, IList<string> filters)
        {
            if (assembly == null)
            {
                throw new ArgumentNullException("assembly");
            }

            int passed = 0;
            int failed = 0;

            foreach (Type type in assembly.GetTypes().Where(t => t.IsClass && !t.IsAbstract).OrderBy(t => t.FullName, StringComparer.Ordinal))
            {
                // public のインスタンス メソッド以外に付いた属性は実行できないので、見落とさないよう失敗として報告する
                foreach (MethodInfo invalid in type.GetMethods(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                    .Where(m => (m.IsStatic || !m.IsPublic) && (m.IsDefined(typeof(TestAttribute), false) || m.IsDefined(typeof(TestCaseAttribute), false)))
                    .Where(m => Matches(type.Name + "." + m.Name, filters)))
                {
                    failed++;
                    output.WriteLine("FAIL " + type.Name + "." + invalid.Name);
                    output.WriteLine("     テスト メソッドは public のインスタンス メソッドにしてください。");
                }

                MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Public);
                MethodInfo setUp = methods.FirstOrDefault(m => m.IsDefined(typeof(SetUpAttribute), false));
                MethodInfo tearDown = methods.FirstOrDefault(m => m.IsDefined(typeof(TearDownAttribute), false));

                foreach (MethodInfo method in methods.OrderBy(m => m.MetadataToken))
                {
                    foreach (object[] arguments in GetArgumentSets(method))
                    {
                        string name = type.Name + "." + method.Name;
                        if (!Matches(name, filters))
                        {
                            continue;
                        }

                        if (arguments.Length > 0)
                        {
                            name += "(" + string.Join(", ", arguments.Select(FormatArgument)) + ")";
                        }

                        string error = RunOne(type, method, arguments, setUp, tearDown);
                        if (error == null)
                        {
                            passed++;
                            output.WriteLine("PASS " + name);
                        }
                        else
                        {
                            failed++;
                            output.WriteLine("FAIL " + name);
                            output.WriteLine("     " + error.Replace(Environment.NewLine, Environment.NewLine + "     "));
                        }
                    }
                }
            }

            output.WriteLine();
            output.WriteLine("合計: {0}、成功: {1}、失敗: {2}", passed + failed, passed, failed);

            if (passed + failed == 0)
            {
                output.WriteLine("実行するテストがありません。");
                return 1;
            }

            return failed;
        }

        private static bool Matches(string name, IList<string> filters)
        {
            return filters == null || filters.Count == 0 || filters.Any(f => name.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static IEnumerable<object[]> GetArgumentSets(MethodInfo method)
        {
            if (method.IsDefined(typeof(TestAttribute), false))
            {
                yield return new object[0];
            }

            foreach (TestCaseAttribute testCase in method.GetCustomAttributes(typeof(TestCaseAttribute), false))
            {
                yield return testCase.Arguments;
            }
        }

        private static string RunOne(Type type, MethodInfo method, object[] arguments, MethodInfo setUp, MethodInfo tearDown)
        {
            string error = null;
            object instance = null;
            try
            {
                instance = Activator.CreateInstance(type);
                if (setUp != null)
                {
                    setUp.Invoke(instance, null);
                }

                method.Invoke(instance, ConvertArguments(method, arguments));
            }
            catch (Exception ex)
            {
                error = Describe(ex);
            }
            finally
            {
                if (instance != null && tearDown != null)
                {
                    try
                    {
                        tearDown.Invoke(instance, null);
                    }
                    catch (Exception ex)
                    {
                        error = (error == null ? string.Empty : error + Environment.NewLine) + "TearDown: " + Describe(ex);
                    }
                }
            }

            return error;
        }

        private static object[] ConvertArguments(MethodInfo method, object[] arguments)
        {
            ParameterInfo[] parameters = method.GetParameters();
            if (parameters.Length != arguments.Length)
            {
                throw new InvalidOperationException(string.Format("引数の数が合いません。メソッド: {0}、TestCase: {1}", parameters.Length, arguments.Length));
            }

            object[] converted = new object[arguments.Length];
            for (int i = 0; i < arguments.Length; i++)
            {
                object value = arguments[i];
                Type parameterType = parameters[i].ParameterType;
                if (value != null && !parameterType.IsInstanceOfType(value) && value is IConvertible)
                {
                    // 例: [TestCase(1)] を long や decimal の引数に渡す
                    value = Convert.ChangeType(value, parameterType, CultureInfo.InvariantCulture);
                }

                converted[i] = value;
            }

            return converted;
        }

        private static string Describe(Exception ex)
        {
            TargetInvocationException invocation = ex as TargetInvocationException;
            if (invocation != null && invocation.InnerException != null)
            {
                ex = invocation.InnerException;
            }

            if (ex is AssertionException)
            {
                return ex.Message;
            }

            return ex.ToString();
        }

        private static string FormatArgument(object value)
        {
            if (value == null)
            {
                return "null";
            }

            if (value is string)
            {
                return "\"" + value + "\"";
            }

            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }
    }
}
