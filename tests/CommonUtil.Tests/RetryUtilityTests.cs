using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;

namespace CommonUtil.Tests
{
    public class RetryUtilityTests
    {
        private int callCount;

        [SetUp]
        public void SetUp()
        {
            callCount = 0;
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(3)]
        public void Execute_StopsWhenActionSucceeds(int failures)
        {
            RetryUtility.Execute(() => FailUntil(failures), 3, 0);
            Assert.AreEqual(failures + 1, callCount);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(3)]
        public void Execute_ReturnsResultWhenFuncSucceeds(int failures)
        {
            int result = RetryUtility.Execute(() => FailUntilAndReturn(failures), 3, 0);
            Assert.AreEqual(failures + 1, result);
            Assert.AreEqual(failures + 1, callCount);
        }

        [Test]
        public void Execute_ReturnsNullResultWithoutRetry()
        {
            string result = RetryUtility.Execute(
                () =>
                {
                    callCount++;
                    return (string)null;
                },
                3,
                0);
            Assert.AreEqual(null, result);
            Assert.AreEqual(1, callCount);
        }

        [TestCase(0)]
        [TestCase(2)]
        public void Execute_ThrowsLastExceptionWithStackTrace(int retryCount)
        {
            IOException actionError = Assert.Throws<IOException>(
                () => RetryUtility.Execute(() => FailUntil(int.MaxValue), retryCount, 0));
            Assert.AreEqual(retryCount + 1, callCount);
            Assert.AreEqual("失敗 " + (retryCount + 1), actionError.Message);
            Assert.IsTrue(actionError.StackTrace.Contains("FailUntil"), actionError.StackTrace);

            callCount = 0;
            IOException funcError = Assert.Throws<IOException>(
                () => RetryUtility.Execute(() => FailUntilAndReturn(int.MaxValue), retryCount, 0));
            Assert.AreEqual(retryCount + 1, callCount);
            Assert.AreEqual("失敗 " + (retryCount + 1), funcError.Message);
            Assert.IsTrue(funcError.StackTrace.Contains("FailUntil"), funcError.StackTrace);
        }

        [Test]
        public void Execute_WithTypes_RetriesOnlySpecifiedTypes()
        {
            // 指定した型と、その派生型は再試行する
            RetryUtility.Execute(() => FailUntil(2), 3, 0, typeof(IOException));
            Assert.AreEqual(3, callCount);

            callCount = 0;
            Assert.AreEqual(3, RetryUtility.Execute(() => FailUntilAndReturn(2), 3, 0, typeof(InvalidOperationException), typeof(SystemException)));

            // 対象外の例外は再試行しない
            callCount = 0;
            IOException error = Assert.Throws<IOException>(
                () => RetryUtility.Execute(() => FailUntil(2), 3, 0, typeof(FileNotFoundException), typeof(InvalidOperationException)));
            Assert.AreEqual(1, callCount);
            Assert.AreEqual("失敗 1", error.Message);
            Assert.IsTrue(error.StackTrace.Contains("FailUntil"), error.StackTrace);

            callCount = 0;
            Assert.Throws<IOException>(
                () => RetryUtility.Execute(() => FailUntilAndReturn(2), 3, 0, typeof(FileNotFoundException)));
            Assert.AreEqual(1, callCount);
        }

        [Test]
        public void Execute_WithCondition_RetriesOnlyWhileConditionIsTrue()
        {
            RetryUtility.Execute(() => FailUntil(2), 3, 0, ex => ex is IOException);
            Assert.AreEqual(3, callCount);

            // 途中で対象外の例外になった場合は、そこで打ち切る
            callCount = 0;
            IOException error = Assert.Throws<IOException>(
                () => RetryUtility.Execute(() => FailUntilAndReturn(3), 3, 0, ex => ex.Message == "失敗 1"));
            Assert.AreEqual(2, callCount);
            Assert.AreEqual("失敗 2", error.Message);
            Assert.IsTrue(error.StackTrace.Contains("FailUntil"), error.StackTrace);
        }

        [Test]
        public void Execute_WithCondition_IsNotEvaluatedAfterLastRetry()
        {
            int conditionCount = 0;
            Func<Exception, bool> shouldRetry = ex =>
            {
                conditionCount++;
                return true;
            };
            Assert.Throws<IOException>(() => RetryUtility.Execute(() => FailUntil(int.MaxValue), 2, 0, shouldRetry));
            Assert.AreEqual(3, callCount);
            Assert.AreEqual(2, conditionCount);
        }

        [Test]
        public void Execute_WaitsForIntervalBeforeEachRetry()
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            RetryUtility.Execute(() => FailUntil(2), 5, 100);

            // タイマーの精度による誤差を見込む
            Assert.IsTrue(stopwatch.ElapsedMilliseconds >= 150, stopwatch.ElapsedMilliseconds + "ms");
        }

        [Test]
        public void Execute_DoesNotWaitWhenNotRetrying()
        {
            // 待つ場合はテストが終わらなくなる長さの間隔を指定する
            RetryUtility.Execute(() => FailUntil(0), 3, int.MaxValue);
            Assert.Throws<IOException>(() => RetryUtility.Execute(() => FailUntil(int.MaxValue), 0, int.MaxValue));
            Assert.Throws<IOException>(() => RetryUtility.Execute(() => FailUntil(int.MaxValue), 3, int.MaxValue, ex => false));
        }

        [Test]
        public void Execute_InvalidArguments_ThrowsWithoutExecuting()
        {
            Action action = () => callCount++;
            Func<int> func = () => ++callCount;

            Assert.AreEqual("action", Assert.Throws<ArgumentNullException>(() => RetryUtility.Execute((Action)null, 1, 0)).ParamName);
            Assert.AreEqual("func", Assert.Throws<ArgumentNullException>(() => RetryUtility.Execute((Func<int>)null, 1, 0)).ParamName);
            Assert.AreEqual("retryCount", Assert.Throws<ArgumentOutOfRangeException>(() => RetryUtility.Execute(action, -1, 0)).ParamName);
            Assert.AreEqual("retryCount", Assert.Throws<ArgumentOutOfRangeException>(() => RetryUtility.Execute(func, -1, 0)).ParamName);
            Assert.AreEqual("retryInterval", Assert.Throws<ArgumentOutOfRangeException>(() => RetryUtility.Execute(action, 0, -1)).ParamName);
            Assert.AreEqual("retryInterval", Assert.Throws<ArgumentOutOfRangeException>(() => RetryUtility.Execute(func, 0, -1)).ParamName);
            Assert.AreEqual("shouldRetry", Assert.Throws<ArgumentNullException>(() => RetryUtility.Execute(action, 1, 0, (Func<Exception, bool>)null)).ParamName);
            Assert.AreEqual("shouldRetry", Assert.Throws<ArgumentNullException>(() => RetryUtility.Execute(func, 1, 0, (Func<Exception, bool>)null)).ParamName);
            Assert.AreEqual("exceptionTypes", Assert.Throws<ArgumentNullException>(() => RetryUtility.Execute(action, 1, 0, (Type[])null)).ParamName);
            Assert.AreEqual("exceptionTypes", Assert.Throws<ArgumentNullException>(() => RetryUtility.Execute(func, 1, 0, typeof(IOException), null)).ParamName);
            Assert.AreEqual("exceptionTypes", Assert.Throws<ArgumentException>(() => RetryUtility.Execute(action, 1, 0, new Type[0])).ParamName);
            Assert.AreEqual("exceptionTypes", Assert.Throws<ArgumentException>(() => RetryUtility.Execute(func, 1, 0, typeof(string))).ParamName);
            Assert.AreEqual(0, callCount);
        }

        [Test]
        public void RetryUtility_CanBeInherited()
        {
            Assert.IsInheritable(typeof(RetryUtility));
            Assert.AreEqual(3, DerivedRetryUtility.ExecuteFileAccess(() => FailUntilAndReturn(2)));
            Assert.IsTrue(DerivedRetryUtility.IsFileError(new FileNotFoundException()));
            Assert.IsFalse(DerivedRetryUtility.IsFileError(new InvalidOperationException()));
        }

        /// <summary>
        /// 指定した回数だけ失敗し、その後は成功する。
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void FailUntil(int failures)
        {
            callCount++;
            if (callCount <= failures)
            {
                throw new IOException("失敗 " + callCount);
            }
        }

        private int FailUntilAndReturn(int failures)
        {
            FailUntil(failures);
            return callCount;
        }

        private class DerivedRetryUtility : RetryUtility
        {
            protected DerivedRetryUtility()
            {
            }

            public static T ExecuteFileAccess<T>(Func<T> func)
            {
                return Execute(func, 3, 0, IsFileError);
            }

            public static bool IsFileError(Exception exception)
            {
                return IsInstanceOfAny(exception, typeof(IOException), typeof(UnauthorizedAccessException));
            }
        }
    }
}
