// バージョン: 1.0.1（変更点は doc/src/SingleInstance/index.html の「更新履歴」を参照）

using System;
using System.Threading;

namespace CommonUtil
{
    /// <summary>
    /// 名前付きの Mutex を使って、アプリの二重起動を判定します。
    /// </summary>
    public class SingleInstance : IDisposable
    {
        private readonly string name;
        private readonly SingleInstanceScope scope;
        private readonly bool isFirstInstance;
        private readonly Mutex mutex;
        private bool disposed;

        /// <summary>
        /// ログオン中のセッション内で、最初に起動したかどうかを判定します。
        /// </summary>
        /// <param name="name">アプリごとの名前。</param>
        public SingleInstance(string name)
            : this(name, SingleInstanceScope.Session)
        {
        }

        /// <summary>
        /// 範囲を指定して、最初に起動したかどうかを判定します。
        /// </summary>
        /// <param name="name">アプリごとの名前。</param>
        /// <param name="scope">判定する範囲。</param>
        public SingleInstance(string name, SingleInstanceScope scope)
        {
            string mutexName = GetMutexName(name, scope);
            this.name = name;
            this.scope = scope;
            mutex = TryCreateMutex(mutexName);
            isFirstInstance = mutex != null;
        }

        /// <summary>
        /// アプリごとの名前を取得します。
        /// </summary>
        public virtual string Name
        {
            get { return name; }
        }

        /// <summary>
        /// 判定する範囲を取得します。
        /// </summary>
        public virtual SingleInstanceScope Scope
        {
            get { return scope; }
        }

        /// <summary>
        /// 最初に起動したかどうか（二重起動の場合は false）を取得します。
        /// </summary>
        public virtual bool IsFirstInstance
        {
            get { return isFirstInstance; }
        }

        /// <summary>
        /// 破棄済みかどうかを返します。
        /// </summary>
        protected bool IsDisposed
        {
            get { return disposed; }
        }

        /// <summary>
        /// 破棄して、次のプロセスが起動できるようにします。
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Mutex を解放します。
        /// </summary>
        /// <param name="disposing"><see cref="Dispose()"/> から呼ばれた場合は true、ファイナライザーから呼ばれた場合は false。</param>
        protected virtual void Dispose(bool disposing)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            if (disposing && mutex != null)
            {
                mutex.Dispose();
            }
        }

        /// <summary>
        /// 破棄済みの場合に <see cref="ObjectDisposedException"/> を投げます。
        /// </summary>
        protected void ThrowIfDisposed()
        {
            if (disposed)
            {
                throw new ObjectDisposedException(GetType().FullName);
            }
        }

        /// <summary>
        /// 範囲を表す接頭辞を付けた、Mutex の名前を返します。
        /// </summary>
        /// <param name="name">アプリごとの名前。</param>
        /// <param name="scope">判定する範囲。</param>
        /// <returns>Mutex の名前。</returns>
        protected static string GetMutexName(string name, SingleInstanceScope scope)
        {
            ThrowIfNullOrEmpty(name, "name");
            ThrowIfOutOfRange((int)scope, (int)SingleInstanceScope.Session, (int)SingleInstanceScope.Machine, "scope");
            if (name.IndexOf('\\') >= 0)
            {
                throw new ArgumentException("名前に \\ は使えません。", "name");
            }

            return (scope == SingleInstanceScope.Machine ? @"Global\" : @"Local\") + name;
        }

        /// <summary>
        /// 名前付きの Mutex を作成し、既に存在する場合は null を返します。
        /// </summary>
        /// <param name="mutexName">Mutex の名前。</param>
        /// <returns>作成した Mutex。既に存在する場合は null。</returns>
        protected static Mutex TryCreateMutex(string mutexName)
        {
            ThrowIfNullOrEmpty(mutexName, "mutexName");
            Mutex created;
            bool createdNew;
            try
            {
                // 所有権はスレッドに結び付き、同じスレッドでは何度でも取得できてしまうので、存在するかどうかで判定する
                created = new Mutex(false, mutexName, out createdNew);
            }
            catch (UnauthorizedAccessException)
            {
                // 別のユーザーが作成した Mutex は開けないことがあるが、存在はしている
                return null;
            }

            if (createdNew)
            {
                return created;
            }

            // 開いたままにすると、最初のプロセスの終了後も Mutex が残ってしまう
            created.Dispose();
            return null;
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

    /// <summary>
    /// 二重起動を判定する範囲を表します。
    /// </summary>
    public enum SingleInstanceScope
    {
        /// <summary>
        /// ログオン中のセッション内です。
        /// </summary>
        Session = 0,

        /// <summary>
        /// PC 全体（すべてのセッション）です。
        /// </summary>
        Machine = 1
    }
}
