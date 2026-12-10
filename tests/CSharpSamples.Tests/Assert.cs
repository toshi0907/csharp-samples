using System;
using System.Collections;
using System.Globalization;
using System.Reflection;

namespace CSharpSamples.Tests
{
    /// <summary>
    /// テストで使うアサーション。失敗すると <see cref="AssertionException"/> を投げる。
    /// </summary>
    public static class Assert
    {
        /// <summary>
        /// 2 つの値が等しいことを確認する。
        /// </summary>
        /// <param name="expected">期待する値。</param>
        /// <param name="actual">実際の値。</param>
        public static void AreEqual(object expected, object actual)
        {
            AreEqual(expected, actual, null);
        }

        /// <summary>
        /// 2 つの値が等しいことを確認する。
        /// </summary>
        /// <param name="expected">期待する値。</param>
        /// <param name="actual">実際の値。</param>
        /// <param name="message">失敗したときに表示するメッセージ。</param>
        public static void AreEqual(object expected, object actual, string message)
        {
            if (!AreValuesEqual(expected, actual))
            {
                Fail(string.Format("期待値: {0}、実際: {1}", Format(expected), Format(actual)), message);
            }
        }

        /// <summary>
        /// 2 つの値が等しくないことを確認する。
        /// </summary>
        /// <param name="notExpected">等しくないことを期待する値。</param>
        /// <param name="actual">実際の値。</param>
        public static void AreNotEqual(object notExpected, object actual)
        {
            if (AreValuesEqual(notExpected, actual))
            {
                Fail(string.Format("{0} 以外を期待しましたが、等しい値でした。", Format(actual)), null);
            }
        }

        /// <summary>
        /// 条件が true であることを確認する。
        /// </summary>
        /// <param name="condition">確認する条件。</param>
        public static void IsTrue(bool condition)
        {
            if (!condition)
            {
                Fail("true を期待しましたが、false でした。", null);
            }
        }

        /// <summary>
        /// 条件が true であることを確認する。
        /// </summary>
        /// <param name="condition">確認する条件。</param>
        /// <param name="message">失敗したときに表示するメッセージ。</param>
        public static void IsTrue(bool condition, string message)
        {
            if (!condition)
            {
                Fail("true を期待しましたが、false でした。", message);
            }
        }

        /// <summary>
        /// クラスが継承を前提にした作りになっていることを確認する。sealed（static class を含む）でないこと、
        /// そのクラスで宣言しているパブリックなインスタンス メソッドとプロパティが virtual（sealed override でない）であることを確認する。
        /// Dispose パターンの Dispose() は対象外とする。
        /// </summary>
        /// <param name="type">確認するクラス。</param>
        public static void IsInheritable(Type type)
        {
            if (type == null)
            {
                throw new ArgumentNullException("type");
            }

            if (type.IsSealed)
            {
                Fail(type.FullName + " は sealed（または static class）です。", null);
            }

            foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (method.Name == "Dispose" && method.GetParameters().Length == 0)
                {
                    continue;
                }

                if (!method.IsVirtual || method.IsFinal)
                {
                    Fail(string.Format("{0}.{1} が virtual ではありません。", type.FullName, method.Name), null);
                }
            }
        }

        /// <summary>
        /// 条件が false であることを確認する。
        /// </summary>
        /// <param name="condition">確認する条件。</param>
        public static void IsFalse(bool condition)
        {
            if (condition)
            {
                Fail("false を期待しましたが、true でした。", null);
            }
        }

        /// <summary>
        /// コレクションが空であることを確認する。
        /// </summary>
        /// <param name="collection">確認するコレクション。</param>
        public static void IsEmpty(IEnumerable collection)
        {
            if (collection == null)
            {
                Fail("空のコレクションを期待しましたが、null でした。", null);
            }

            if (collection.GetEnumerator().MoveNext())
            {
                Fail("空のコレクションを期待しましたが、要素がありました。", null);
            }
        }

        /// <summary>
        /// 2 つのコレクションが同じ順序で等しい要素を持つことを確認する。
        /// </summary>
        /// <param name="expected">期待するコレクション。</param>
        /// <param name="actual">実際のコレクション。</param>
        public static void SequenceEqual(IEnumerable expected, IEnumerable actual)
        {
            if (expected == null || actual == null)
            {
                AreEqual(expected, actual);
                return;
            }

            ArrayList expectedItems = new ArrayList();
            foreach (object item in expected)
            {
                expectedItems.Add(item);
            }

            ArrayList actualItems = new ArrayList();
            foreach (object item in actual)
            {
                actualItems.Add(item);
            }

            if (expectedItems.Count != actualItems.Count)
            {
                Fail(string.Format("要素数が違います。期待値: {0}、実際: {1}", expectedItems.Count, actualItems.Count), null);
            }

            for (int i = 0; i < expectedItems.Count; i++)
            {
                if (!AreValuesEqual(expectedItems[i], actualItems[i]))
                {
                    Fail(string.Format("[{0}] 番目の要素が違います。期待値: {1}、実際: {2}", i, Format(expectedItems[i]), Format(actualItems[i])), null);
                }
            }
        }

        /// <summary>
        /// 処理が指定した型の例外を投げることを確認する。派生型の例外は不一致とみなす。
        /// </summary>
        /// <typeparam name="T">期待する例外の型。</typeparam>
        /// <param name="action">実行する処理。</param>
        /// <returns>投げられた例外。</returns>
        public static T Throws<T>(Action action) where T : Exception
        {
            if (action == null)
            {
                throw new ArgumentNullException("action");
            }

            try
            {
                action();
            }
            catch (AssertionException)
            {
                throw;
            }
            catch (Exception ex)
            {
                if (ex.GetType() == typeof(T))
                {
                    return (T)ex;
                }

                Fail(string.Format("{0} を期待しましたが、{1} が投げられました: {2}", typeof(T).FullName, ex.GetType().FullName, ex.Message), null);
            }

            Fail(string.Format("{0} を期待しましたが、例外は投げられませんでした。", typeof(T).FullName), null);
            return null;
        }

        /// <summary>
        /// 処理が例外を投げないことを確認する。
        /// </summary>
        /// <param name="action">実行する処理。</param>
        public static void DoesNotThrow(Action action)
        {
            if (action == null)
            {
                throw new ArgumentNullException("action");
            }

            try
            {
                action();
            }
            catch (AssertionException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Fail(string.Format("例外を期待しませんでしたが、{0} が投げられました: {1}", ex.GetType().FullName, ex.Message), null);
            }
        }

        private static bool AreValuesEqual(object expected, object actual)
        {
            if (object.Equals(expected, actual))
            {
                return true;
            }

            // 1 と 1L のように型だけが違う数値は等しいとみなす
            if (IsNumeric(expected) && IsNumeric(actual))
            {
                if (expected is float || expected is double || actual is float || actual is double)
                {
                    return Convert.ToDouble(expected, CultureInfo.InvariantCulture) == Convert.ToDouble(actual, CultureInfo.InvariantCulture);
                }

                return Convert.ToDecimal(expected, CultureInfo.InvariantCulture) == Convert.ToDecimal(actual, CultureInfo.InvariantCulture);
            }

            return false;
        }

        private static bool IsNumeric(object value)
        {
            return value is sbyte || value is byte || value is short || value is ushort
                || value is int || value is uint || value is long || value is ulong
                || value is float || value is double || value is decimal;
        }

        private static void Fail(string detail, string message)
        {
            throw new AssertionException(string.IsNullOrEmpty(message) ? detail : message + " " + detail);
        }

        private static string Format(object value)
        {
            if (value == null)
            {
                return "null";
            }

            if (value is string)
            {
                return "\"" + value + "\"";
            }

            return string.Format("{0} ({1})", value, value.GetType().Name);
        }
    }
}
