using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace CommonUtil.Tests
{
    public class GlobalStopWatchTests
    {
        // ストップウォッチは静的に保持されるため、テストごとに重複しない ID を使う
        private static string NewId()
        {
            return "test-" + Guid.NewGuid().ToString("N");
        }

        [Test]
        public void UnregisteredId_IsCreatedAndStarted()
        {
            string id = NewId();
            TimeSpan first = GlobalStopWatch.Elapsed(id);
            Thread.Sleep(30);
            Assert.IsTrue(GlobalStopWatch.Elapsed(id) > first);
        }

        [Test]
        public void Stop_KeepsElapsed()
        {
            string id = NewId();
            GlobalStopWatch.Start(id);
            Thread.Sleep(30);
            GlobalStopWatch.Stop(id);
            TimeSpan stopped = GlobalStopWatch.Elapsed(id);
            Assert.IsTrue(stopped.TotalMilliseconds >= 20);
            Thread.Sleep(30);
            Assert.AreEqual(stopped, GlobalStopWatch.Elapsed(id));
        }

        [Test]
        public void Start_AfterStop_Resumes()
        {
            string id = NewId();
            GlobalStopWatch.Stop(id);
            TimeSpan stopped = GlobalStopWatch.Elapsed(id);
            GlobalStopWatch.Start(id);
            Thread.Sleep(30);
            Assert.IsTrue(GlobalStopWatch.Elapsed(id) > stopped);
        }

        [Test]
        public void Reset_StopsAndClears()
        {
            string id = NewId();
            GlobalStopWatch.Start(id);
            Thread.Sleep(30);
            GlobalStopWatch.Reset(id);
            Assert.AreEqual(TimeSpan.Zero, GlobalStopWatch.Elapsed(id));
            Thread.Sleep(30);
            Assert.AreEqual(0L, GlobalStopWatch.ElapsedMilliseconds(id));
        }

        [Test]
        public void Restart_ClearsAndStarts()
        {
            string id = NewId();
            GlobalStopWatch.Start(id);
            Thread.Sleep(100);
            GlobalStopWatch.Stop(id);
            GlobalStopWatch.Restart(id);
            Assert.IsTrue(GlobalStopWatch.ElapsedMilliseconds(id) < 100);
            Thread.Sleep(30);
            Assert.IsTrue(GlobalStopWatch.Elapsed(id) > TimeSpan.Zero);
        }

        [Test]
        public void Ids_AreIndependent()
        {
            string id1 = NewId();
            string id2 = NewId();
            GlobalStopWatch.Start(id1);
            GlobalStopWatch.Reset(id2);
            Thread.Sleep(30);
            Assert.IsTrue(GlobalStopWatch.Elapsed(id1) > TimeSpan.Zero);
            Assert.AreEqual(TimeSpan.Zero, GlobalStopWatch.Elapsed(id2));
        }

        [Test]
        public void Ids_AreCaseSensitive()
        {
            string id = NewId();
            GlobalStopWatch.Start(id);
            Thread.Sleep(30);
            GlobalStopWatch.Reset(id.ToUpperInvariant());
            Assert.IsTrue(GlobalStopWatch.Elapsed(id) > TimeSpan.Zero);
            Assert.AreEqual(TimeSpan.Zero, GlobalStopWatch.Elapsed(id.ToUpperInvariant()));
        }

        [Test]
        public void ElapsedMilliseconds_MatchesElapsed()
        {
            string id = NewId();
            GlobalStopWatch.Start(id);
            Thread.Sleep(30);
            GlobalStopWatch.Stop(id);
            Assert.AreEqual(GlobalStopWatch.Elapsed(id).Ticks / TimeSpan.TicksPerMillisecond, GlobalStopWatch.ElapsedMilliseconds(id));
        }

        [Test]
        public void ConsoleWriteElapsedMs_WritesFormattedLine()
        {
            string id = NewId();
            GlobalStopWatch.Stop(id);
            long ms = GlobalStopWatch.ElapsedMilliseconds(id);

            Assert.AreEqual(string.Format("GSW[{0}] {1}ms 追加情報", id, ms) + Environment.NewLine, CaptureConsole(() => GlobalStopWatch.ConsoleWriteElapsedMs(id, "追加情報")));
            Assert.AreEqual(string.Format("GSW[{0}] {1}ms ", id, ms) + Environment.NewLine, CaptureConsole(() => GlobalStopWatch.ConsoleWriteElapsedMs(id)));
            Assert.AreEqual(string.Format("GSW[{0}] {1}ms ", id, ms) + Environment.NewLine, CaptureConsole(() => GlobalStopWatch.ConsoleWriteElapsedMs(id, null)));
        }

        [Test]
        public void NullId_Throws()
        {
            Assert.AreEqual("strID", Assert.Throws<ArgumentNullException>(() => GlobalStopWatch.Start(null)).ParamName);
            Assert.Throws<ArgumentNullException>(() => GlobalStopWatch.Stop(null));
            Assert.Throws<ArgumentNullException>(() => GlobalStopWatch.Reset(null));
            Assert.Throws<ArgumentNullException>(() => GlobalStopWatch.Restart(null));
            Assert.Throws<ArgumentNullException>(() => GlobalStopWatch.Elapsed(null));
            Assert.Throws<ArgumentNullException>(() => GlobalStopWatch.ElapsedMilliseconds(null));
            Assert.Throws<ArgumentNullException>(() => GlobalStopWatch.ConsoleWriteElapsedMs(null));
        }

        [Test]
        public void EmptyId_IsAllowed()
        {
            Assert.DoesNotThrow(() => GlobalStopWatch.ElapsedMilliseconds(string.Empty));
        }

        [Test]
        public void ConcurrentAccess_DoesNotThrow()
        {
            string sharedId = NewId();
            var errors = new List<Exception>();
            var threads = new List<Thread>();
            for (int i = 0; i < 8; i++)
            {
                string ownId = NewId();
                var thread = new Thread(() =>
                {
                    try
                    {
                        for (int j = 0; j < 500; j++)
                        {
                            // 新しい ID の登録と、同じ ID への同時操作を混ぜる
                            GlobalStopWatch.Start(ownId + j);
                            GlobalStopWatch.Restart(sharedId);
                            GlobalStopWatch.Stop(sharedId);
                            GlobalStopWatch.Start(sharedId);
                            GlobalStopWatch.Elapsed(sharedId);
                            GlobalStopWatch.Reset(ownId + j);
                        }
                    }
                    catch (Exception ex)
                    {
                        lock (errors)
                        {
                            errors.Add(ex);
                        }
                    }
                });
                threads.Add(thread);
                thread.Start();
            }

            foreach (Thread thread in threads)
            {
                thread.Join();
            }

            Assert.AreEqual(0, errors.Count);
        }

        [Test]
        public void CanBeInheritedButNotInstantiated()
        {
            // static class は継承できないため、protected コンストラクターを持つ通常のクラスにしている
            Assert.IsInheritable(typeof(GlobalStopWatch));
            Assert.IsFalse(typeof(GlobalStopWatch).IsAbstract);
            Assert.AreEqual(0, typeof(GlobalStopWatch).GetConstructors().Length);
        }

        [Test]
        public void DerivedClass_CanUseProtectedMembers()
        {
            string id = NewId();
            GlobalStopWatch.Start(id);
            Thread.Sleep(30);
            TimeSpan lap = DerivedGlobalStopWatch.Lap(id);
            Assert.IsTrue(lap > TimeSpan.Zero);
            Assert.IsTrue(GlobalStopWatch.Elapsed(id) < lap);
            Assert.AreEqual("strID", Assert.Throws<ArgumentNullException>(() => DerivedGlobalStopWatch.Lap(null)).ParamName);
        }

        private static string CaptureConsole(Action action)
        {
            TextWriter original = Console.Out;
            using (var writer = new StringWriter())
            {
                Console.SetOut(writer);
                try
                {
                    action();
                }
                finally
                {
                    Console.SetOut(original);
                }

                return writer.ToString();
            }
        }

        /// <summary>継承できることを確認するための派生クラス。</summary>
        private sealed class DerivedGlobalStopWatch : GlobalStopWatch
        {
            public static TimeSpan Lap(string strID)
            {
                lock (SyncRoot)
                {
                    Stopwatch sw = GetStopwatch(strID);
                    TimeSpan elapsed = sw.Elapsed;
                    sw.Restart();
                    return elapsed;
                }
            }
        }
    }
}
