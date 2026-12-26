// バージョン: 1.0.1（変更点は doc/src/RetryUtility/index.html の「更新履歴」を参照）

using System;
using System.Threading;

namespace CommonUtil
{
    /// <summary>
    /// 失敗した処理を、回数と間隔を指定して再試行するメソッドを提供します。
    /// </summary>
    public class RetryUtility
    {
        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected RetryUtility()
        {
        }

        /// <summary>
        /// 処理を実行し、例外が発生した場合は再試行します。
        /// </summary>
        /// <param name="action">実行する処理。</param>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        public static void Execute(Action action, int retryCount, int retryInterval)
        {
            Execute(action, retryCount, retryInterval, ex => true);
        }

        /// <summary>
        /// 処理を実行し、指定した型の例外が発生した場合は再試行します。
        /// </summary>
        /// <param name="action">実行する処理。</param>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        /// <param name="exceptionTypes">再試行の対象にする例外の型。</param>
        public static void Execute(Action action, int retryCount, int retryInterval, params Type[] exceptionTypes)
        {
            ThrowIfInvalidExceptionTypes(exceptionTypes);
            Execute(action, retryCount, retryInterval, ex => IsInstanceOfAny(ex, exceptionTypes));
        }

        /// <summary>
        /// 処理を実行し、条件を満たす例外が発生した場合は再試行します。
        /// </summary>
        /// <param name="action">実行する処理。</param>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        /// <param name="shouldRetry">例外を受け取り、再試行の対象にする場合は true を返す処理。</param>
        public static void Execute(Action action, int retryCount, int retryInterval, Func<Exception, bool> shouldRetry)
        {
            ThrowIfNull(action, "action");
            Func<object> func = () =>
            {
                action();
                return null;
            };
            Execute(func, retryCount, retryInterval, shouldRetry);
        }

        /// <summary>
        /// 処理を実行して結果を返し、例外が発生した場合は再試行します。
        /// </summary>
        /// <typeparam name="T">結果の型。</typeparam>
        /// <param name="func">実行する処理。</param>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        /// <returns>成功した処理の結果。</returns>
        public static T Execute<T>(Func<T> func, int retryCount, int retryInterval)
        {
            return Execute(func, retryCount, retryInterval, ex => true);
        }

        /// <summary>
        /// 処理を実行して結果を返し、指定した型の例外が発生した場合は再試行します。
        /// </summary>
        /// <typeparam name="T">結果の型。</typeparam>
        /// <param name="func">実行する処理。</param>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        /// <param name="exceptionTypes">再試行の対象にする例外の型。</param>
        /// <returns>成功した処理の結果。</returns>
        public static T Execute<T>(Func<T> func, int retryCount, int retryInterval, params Type[] exceptionTypes)
        {
            ThrowIfInvalidExceptionTypes(exceptionTypes);
            return Execute(func, retryCount, retryInterval, ex => IsInstanceOfAny(ex, exceptionTypes));
        }

        /// <summary>
        /// 処理を実行して結果を返し、条件を満たす例外が発生した場合は再試行します。
        /// </summary>
        /// <typeparam name="T">結果の型。</typeparam>
        /// <param name="func">実行する処理。</param>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        /// <param name="shouldRetry">例外を受け取り、再試行の対象にする場合は true を返す処理。</param>
        /// <returns>成功した処理の結果。</returns>
        public static T Execute<T>(Func<T> func, int retryCount, int retryInterval, Func<Exception, bool> shouldRetry)
        {
            ThrowIfNull(func, "func");
            ThrowIfOutOfRange(retryCount, 0, int.MaxValue, "retryCount");
            ThrowIfOutOfRange(retryInterval, 0, int.MaxValue, "retryInterval");
            ThrowIfNull(shouldRetry, "shouldRetry");

            int remaining = retryCount;
            while (true)
            {
                try
                {
                    return func();
                }
                catch (Exception ex)
                {
                    if (remaining == 0 || !shouldRetry(ex))
                    {
                        // スタックトレースを保つため、ex を指定せずに投げ直す
                        throw;
                    }
                }

                remaining--;
                Thread.Sleep(retryInterval);
            }
        }

        /// <summary>
        /// 例外が、指定した型のいずれか（派生型を含む）かどうかを返します。
        /// </summary>
        /// <param name="exception">判定する例外。</param>
        /// <param name="exceptionTypes">例外の型。</param>
        /// <returns>いずれかの型に当てはまる場合は true。</returns>
        protected static bool IsInstanceOfAny(Exception exception, params Type[] exceptionTypes)
        {
            ThrowIfNull(exception, "exception");
            ThrowIfInvalidExceptionTypes(exceptionTypes);
            foreach (Type type in exceptionTypes)
            {
                if (type.IsInstanceOfType(exception))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 例外の型の指定が正しくない場合に例外を投げます。
        /// </summary>
        private static void ThrowIfInvalidExceptionTypes(Type[] exceptionTypes)
        {
            ThrowIfNull(exceptionTypes, "exceptionTypes");
            if (exceptionTypes.Length == 0)
            {
                throw new ArgumentException("例外の型を 1 つ以上指定してください。", "exceptionTypes");
            }

            foreach (Type type in exceptionTypes)
            {
                ThrowIfNull(type, "exceptionTypes");
                if (!typeof(Exception).IsAssignableFrom(type))
                {
                    throw new ArgumentException("Exception またはその派生型を指定してください。", "exceptionTypes");
                }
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

        /// <summary>
        /// 値が範囲外の場合に <see cref="ArgumentOutOfRangeException"/> を投げます。
        /// </summary>
        private static void ThrowIfOutOfRange(int value, int min, int max, string paramName)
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
