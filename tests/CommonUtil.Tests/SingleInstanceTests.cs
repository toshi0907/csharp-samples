using System;
using System.Diagnostics;
using System.Threading;

namespace CommonUtil.Tests
{
    public class SingleInstanceTests
    {
        private string name;

        [SetUp]
        public void SetUp()
        {
            name = "CommonUtil.Tests." + Guid.NewGuid().ToString("N");
        }

        [Test]
        public void Class_IsInheritable()
        {
            Assert.IsInheritable(typeof(SingleInstance));
        }

        [TestCase(SingleInstanceScope.Session)]
        [TestCase(SingleInstanceScope.Machine)]
        public void IsFirstInstance_SecondIsDuplicateUntilFirstIsDisposed(SingleInstanceScope scope)
        {
            using (var first = new SingleInstance(name, scope))
            {
                Assert.IsTrue(first.IsFirstInstance);
                Assert.AreEqual(name, first.Name);
                Assert.AreEqual(scope, first.Scope);

                using (var second = new SingleInstance(name, scope))
                {
                    Assert.IsFalse(second.IsFirstInstance);
                }

                // 二重起動と判定された側を破棄しても、最初の判定には影響しない
                using (var third = new SingleInstance(name, scope))
                {
                    Assert.IsFalse(third.IsFirstInstance);
                }
            }

            using (var next = new SingleInstance(name, scope))
            {
                Assert.IsTrue(next.IsFirstInstance);
            }
        }

        [Test]
        public void IsFirstInstance_DuplicateDoesNotBlockNextInstance()
        {
            var first = new SingleInstance(name);
            using (var second = new SingleInstance(name))
            {
                Assert.IsFalse(second.IsFirstInstance);
                first.Dispose();

                // 二重起動と判定された側が残っていても、次は起動できる
                using (var next = new SingleInstance(name))
                {
                    Assert.IsTrue(next.IsFirstInstance);
                }

                // 判定の結果は後から変わらない
                Assert.IsTrue(first.IsFirstInstance);
                Assert.IsFalse(second.IsFirstInstance);
            }
        }

        [Test]
        public void IsFirstInstance_DifferentNames_DoNotAffectEachOther()
        {
            using (var first = new SingleInstance(name + ".A"))
            using (var second = new SingleInstance(name + ".B"))
            {
                Assert.IsTrue(first.IsFirstInstance);
                Assert.IsTrue(second.IsFirstInstance);
            }
        }

        [Test]
        public void Constructor_DefaultScopeIsSession()
        {
            using (var first = new SingleInstance(name))
            using (var session = new SingleInstance(name, SingleInstanceScope.Session))
            using (var machine = new SingleInstance(name, SingleInstanceScope.Machine))
            {
                Assert.AreEqual(SingleInstanceScope.Session, first.Scope);
                Assert.IsFalse(session.IsFirstInstance);
                Assert.IsTrue(machine.IsFirstInstance);
            }
        }

        [Test]
        public void Dispose_FromAnotherThread_ReleasesName()
        {
            var first = new SingleInstance(name);
            var thread = new Thread(first.Dispose);
            thread.Start();
            thread.Join();

            using (var next = new SingleInstance(name))
            {
                Assert.IsTrue(next.IsFirstInstance);
            }
        }

        [Test]
        public void IsFirstInstance_OtherProcess_IsDuplicateUntilKilled()
        {
            using (Process process = StartOtherProcess())
            {
                try
                {
                    Assert.AreEqual("True", process.StandardOutput.ReadLine());
                    using (var second = new SingleInstance(name))
                    {
                        Assert.IsFalse(second.IsFirstInstance);
                    }
                }
                finally
                {
                    // 破棄せずに異常終了した状態にする
                    if (!process.HasExited)
                    {
                        process.Kill();
                    }

                    process.WaitForExit();
                }
            }

            using (var next = new SingleInstance(name))
            {
                Assert.IsTrue(next.IsFirstInstance);
            }
        }

        [Test]
        public void IsFirstInstance_OtherProcess_DetectsThisProcess()
        {
            using (var first = new SingleInstance(name))
            using (Process process = StartOtherProcess())
            {
                Assert.IsTrue(first.IsFirstInstance);
                try
                {
                    Assert.AreEqual("False", process.StandardOutput.ReadLine());
                }
                finally
                {
                    if (!process.HasExited)
                    {
                        process.Kill();
                    }

                    process.WaitForExit();
                }
            }
        }

        [Test]
        public void Constructor_InvalidArguments_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new SingleInstance(null));
            Assert.Throws<ArgumentException>(() => new SingleInstance(string.Empty));
            Assert.Throws<ArgumentException>(() => new SingleInstance(@"Global\" + name));
            Assert.Throws<ArgumentException>(() => new SingleInstance(new string('a', 300)));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SingleInstance(name, (SingleInstanceScope)(-1)));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SingleInstance(name, (SingleInstanceScope)2));
        }

        [Test]
        public void Constructor_NameUsedByOtherKindOfObject_Throws()
        {
            using (new EventWaitHandle(false, EventResetMode.ManualReset, @"Local\" + name))
            {
                Assert.Throws<WaitHandleCannotBeOpenedException>(() => new SingleInstance(name));
            }
        }

        [Test]
        public void DerivedClass_CanUseProtectedMembers()
        {
            Assert.AreEqual(@"Local\a", DerivedSingleInstance.CallGetMutexName("a", SingleInstanceScope.Session));
            Assert.AreEqual(@"Global\a", DerivedSingleInstance.CallGetMutexName("a", SingleInstanceScope.Machine));

            using (Mutex mutex = DerivedSingleInstance.CallTryCreateMutex(@"Local\" + name))
            {
                Assert.IsTrue(mutex != null);
                Assert.AreEqual(null, DerivedSingleInstance.CallTryCreateMutex(@"Local\" + name));
            }

            var instance = new DerivedSingleInstance(name);
            Assert.IsTrue(instance.IsFirstInstance);
            Assert.IsFalse(instance.IsDisposedForTest);
            Assert.DoesNotThrow(instance.CallThrowIfDisposed);

            instance.Dispose();
            instance.Dispose();
            Assert.AreEqual(2, instance.DisposeCount);
            Assert.IsTrue(instance.IsDisposedForTest);
            Assert.Throws<ObjectDisposedException>(instance.CallThrowIfDisposed);
        }

        /// <summary>
        /// 別のプロセスで SingleInstance を作成し、判定の結果を出力したまま待機させる。
        /// </summary>
        private Process StartOtherProcess()
        {
            string command = string.Format(
                "$ErrorActionPreference = 'Stop'; Add-Type -LiteralPath '{0}'; $s = New-Object CommonUtil.SingleInstance '{1}'; [Console]::Out.WriteLine($s.IsFirstInstance); Start-Sleep -Seconds 60; $s.Dispose()",
                typeof(SingleInstance).Assembly.Location.Replace("'", "''"),
                name);
            var startInfo = new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -Command \"" + command + "\"");
            startInfo.UseShellExecute = false;
            startInfo.CreateNoWindow = true;
            startInfo.RedirectStandardOutput = true;
            return Process.Start(startInfo);
        }

        private class DerivedSingleInstance : SingleInstance
        {
            public DerivedSingleInstance(string name)
                : base(name)
            {
            }

            public int DisposeCount { get; private set; }

            public bool IsDisposedForTest
            {
                get { return IsDisposed; }
            }

            public static string CallGetMutexName(string name, SingleInstanceScope scope)
            {
                return GetMutexName(name, scope);
            }

            public static Mutex CallTryCreateMutex(string mutexName)
            {
                return TryCreateMutex(mutexName);
            }

            public void CallThrowIfDisposed()
            {
                ThrowIfDisposed();
            }

            protected override void Dispose(bool disposing)
            {
                DisposeCount++;
                base.Dispose(disposing);
            }
        }
    }
}
