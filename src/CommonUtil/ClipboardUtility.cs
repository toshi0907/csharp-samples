// バージョン: 3.0.0（変更点は doc/src/ClipboardUtility/index.html の「更新履歴」を参照）

using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace CommonUtil
{
    /// <summary>
    /// クリップボードのテキスト・画像・ファイルのドロップリストを、再試行しながら取得・設定するメソッドを提供します。
    /// </summary>
    public class ClipboardUtility
    {
        /// <summary>
        /// 再試行する回数の既定値です。
        /// </summary>
        public const int DefaultRetryCount = 10;

        /// <summary>
        /// 再試行する間隔（ミリ秒）の既定値です。
        /// </summary>
        public const int DefaultRetryInterval = 100;

        /// <summary>
        /// ほかのデバイスへの同期を許可するかどうかを Windows に知らせる、クリップボード形式の名前です。
        /// </summary>
        protected const string CloudUploadFormat = "CanUploadToCloudClipboard";

        /// <summary>
        /// クリップボードのデータが正しくないことを表す HRESULT（CLIPBRD_E_BAD_DATA）です。
        /// </summary>
        private const int ClipboardBadData = unchecked((int)0x800401D3);

        /// <summary>
        /// 共有の STA スレッドで実行する処理です。
        /// </summary>
        private static readonly Queue<Action> StaActions = new Queue<Action>();

        /// <summary>
        /// 共有の STA スレッドです。
        /// </summary>
        private static Thread staThread;

        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected ClipboardUtility()
        {
        }

        /// <summary>
        /// クリップボードにテキストがあるかどうかを返します。
        /// </summary>
        /// <returns>テキストがある場合は true。</returns>
        public static bool ContainsText()
        {
            return ContainsFormat(DataFormats.UnicodeText);
        }

        /// <summary>
        /// クリップボードのテキストを取得します。
        /// </summary>
        /// <returns>テキスト。無い場合は空文字列。</returns>
        public static string GetText()
        {
            return GetText(DefaultRetryCount, DefaultRetryInterval);
        }

        /// <summary>
        /// 再試行の回数と間隔を指定して、クリップボードのテキストを取得します。
        /// </summary>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        /// <returns>テキスト。無い場合は空文字列。</returns>
        public static string GetText(int retryCount, int retryInterval)
        {
            string result = string.Empty;
            ExecuteRead(() => { result = ReadText(); }, retryCount, retryInterval);
            return result;
        }

        /// <summary>
        /// クリップボードのテキストを取得し、読み取れたかどうかを返します。
        /// </summary>
        /// <param name="text">取得したテキスト。</param>
        /// <returns>クリップボードを読み取れた場合は true。</returns>
        public static bool TryGetText(out string text)
        {
            return TryGetText(out text, DefaultRetryCount, DefaultRetryInterval);
        }

        /// <summary>
        /// 再試行の回数と間隔を指定して、クリップボードのテキストを取得し、読み取れたかどうかを返します。
        /// </summary>
        /// <param name="text">取得したテキスト。</param>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        /// <returns>クリップボードを読み取れた場合は true。</returns>
        public static bool TryGetText(out string text, int retryCount, int retryInterval)
        {
            // out 引数はラムダ式の中で使えないため、ローカル変数で受け取る
            string result = string.Empty;
            bool succeeded = TryExecute(() => ExecuteRead(() => { result = ReadText(); }, retryCount, retryInterval), 0, 0);
            text = result;
            return succeeded;
        }

        /// <summary>
        /// クリップボードにテキストを設定します。
        /// </summary>
        /// <param name="text">設定するテキスト。</param>
        public static void SetText(string text)
        {
            SetText(text, DefaultRetryCount, DefaultRetryInterval);
        }

        /// <summary>
        /// 再試行の回数と間隔を指定して、クリップボードにテキストを設定します。
        /// </summary>
        /// <param name="text">設定するテキスト。</param>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        public static void SetText(string text, int retryCount, int retryInterval)
        {
            ThrowIfNullOrEmpty(text, "text");
            DataObject data = CreateDataObject();
            data.SetText(text, TextDataFormat.UnicodeText);
            WriteDataObject(data, retryCount, retryInterval);
        }

        /// <summary>
        /// クリップボードにテキストを設定し、成功したかどうかを返します。
        /// </summary>
        /// <param name="text">設定するテキスト。</param>
        /// <returns>クリップボードに設定できた場合は true。</returns>
        public static bool TrySetText(string text)
        {
            return TrySetText(text, DefaultRetryCount, DefaultRetryInterval);
        }

        /// <summary>
        /// 再試行の回数と間隔を指定して、クリップボードにテキストを設定し、成功したかどうかを返します。
        /// </summary>
        /// <param name="text">設定するテキスト。</param>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        /// <returns>クリップボードに設定できた場合は true。</returns>
        public static bool TrySetText(string text, int retryCount, int retryInterval)
        {
            return TryExecute(() => SetText(text, retryCount, retryInterval), 0, 0);
        }

        /// <summary>
        /// クリップボードに画像があるかどうかを返します。
        /// </summary>
        /// <returns>画像がある場合は true。</returns>
        public static bool ContainsImage()
        {
            return ContainsFormat(DataFormats.Bitmap);
        }

        /// <summary>
        /// クリップボードの画像を取得します。
        /// </summary>
        /// <returns>画像。無い場合は null。</returns>
        public static Image GetImage()
        {
            return GetImage(DefaultRetryCount, DefaultRetryInterval);
        }

        /// <summary>
        /// 再試行の回数と間隔を指定して、クリップボードの画像を取得します。
        /// </summary>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        /// <returns>画像。無い場合は null。</returns>
        public static Image GetImage(int retryCount, int retryInterval)
        {
            Image result = null;
            ExecuteRead(() => { result = ReadImage(); }, retryCount, retryInterval);
            return result;
        }

        /// <summary>
        /// クリップボードの画像を取得し、読み取れたかどうかを返します。
        /// </summary>
        /// <param name="image">取得した画像。</param>
        /// <returns>クリップボードを読み取れた場合は true。</returns>
        public static bool TryGetImage(out Image image)
        {
            return TryGetImage(out image, DefaultRetryCount, DefaultRetryInterval);
        }

        /// <summary>
        /// 再試行の回数と間隔を指定して、クリップボードの画像を取得し、読み取れたかどうかを返します。
        /// </summary>
        /// <param name="image">取得した画像。</param>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        /// <returns>クリップボードを読み取れた場合は true。</returns>
        public static bool TryGetImage(out Image image, int retryCount, int retryInterval)
        {
            // out 引数はラムダ式の中で使えないため、ローカル変数で受け取る
            Image result = null;
            bool succeeded = TryExecute(() => ExecuteRead(() => { result = ReadImage(); }, retryCount, retryInterval), 0, 0);
            image = result;
            return succeeded;
        }

        /// <summary>
        /// クリップボードに画像を設定します。
        /// </summary>
        /// <param name="image">設定する画像。</param>
        public static void SetImage(Image image)
        {
            SetImage(image, DefaultRetryCount, DefaultRetryInterval);
        }

        /// <summary>
        /// 再試行の回数と間隔を指定して、クリップボードに画像を設定します。
        /// </summary>
        /// <param name="image">設定する画像。</param>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        public static void SetImage(Image image, int retryCount, int retryInterval)
        {
            ThrowIfNull(image, "image");
            ThrowIfInvalidRetry(retryCount, retryInterval);
            WriteImage(CreateOpaqueCopy(image), retryCount, retryInterval);
        }

        /// <summary>
        /// クリップボードに画像を設定し、成功したかどうかを返します。
        /// </summary>
        /// <param name="image">設定する画像。</param>
        /// <returns>クリップボードに設定できた場合は true。</returns>
        public static bool TrySetImage(Image image)
        {
            return TrySetImage(image, DefaultRetryCount, DefaultRetryInterval);
        }

        /// <summary>
        /// 再試行の回数と間隔を指定して、クリップボードに画像を設定し、成功したかどうかを返します。
        /// </summary>
        /// <param name="image">設定する画像。</param>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        /// <returns>クリップボードに設定できた場合は true。</returns>
        public static bool TrySetImage(Image image, int retryCount, int retryInterval)
        {
            ThrowIfNull(image, "image");
            ThrowIfInvalidRetry(retryCount, retryInterval);

            // 元の画像の問題による例外まで false にしないよう、コピーは TryExecute の外で作る
            Bitmap copy = CreateOpaqueCopy(image);
            return TryExecute(() => WriteImage(copy, retryCount, retryInterval), 0, 0);
        }

        /// <summary>
        /// クリップボードにファイルのドロップリストがあるかどうかを返します。
        /// </summary>
        /// <returns>ファイルのドロップリストがある場合は true。</returns>
        public static bool ContainsFileDropList()
        {
            return ContainsFormat(DataFormats.FileDrop);
        }

        /// <summary>
        /// クリップボードのファイルのドロップリストを取得します。
        /// </summary>
        /// <returns>ファイルやフォルダのパスの一覧。無い場合は空の一覧。</returns>
        public static IList<string> GetFileDropList()
        {
            return GetFileDropList(DefaultRetryCount, DefaultRetryInterval);
        }

        /// <summary>
        /// 再試行の回数と間隔を指定して、クリップボードのファイルのドロップリストを取得します。
        /// </summary>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        /// <returns>ファイルやフォルダのパスの一覧。無い場合は空の一覧。</returns>
        public static IList<string> GetFileDropList(int retryCount, int retryInterval)
        {
            IList<string> result = new List<string>();
            ExecuteRead(() => { result = ReadFileDropList(); }, retryCount, retryInterval);
            return result;
        }

        /// <summary>
        /// クリップボードのファイルのドロップリストを取得し、読み取れたかどうかを返します。
        /// </summary>
        /// <param name="paths">取得したファイルのドロップリスト。</param>
        /// <returns>クリップボードを読み取れた場合は true。</returns>
        public static bool TryGetFileDropList(out IList<string> paths)
        {
            return TryGetFileDropList(out paths, DefaultRetryCount, DefaultRetryInterval);
        }

        /// <summary>
        /// 再試行の回数と間隔を指定して、クリップボードのファイルのドロップリストを取得し、読み取れたかどうかを返します。
        /// </summary>
        /// <param name="paths">取得したファイルのドロップリスト。</param>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        /// <returns>クリップボードを読み取れた場合は true。</returns>
        public static bool TryGetFileDropList(out IList<string> paths, int retryCount, int retryInterval)
        {
            // out 引数はラムダ式の中で使えないため、ローカル変数で受け取る
            IList<string> result = new List<string>();
            bool succeeded = TryExecute(() => ExecuteRead(() => { result = ReadFileDropList(); }, retryCount, retryInterval), 0, 0);
            paths = result;
            return succeeded;
        }

        /// <summary>
        /// クリップボードにファイルのドロップリストを設定します。
        /// </summary>
        /// <param name="paths">設定するファイルやフォルダのパス。</param>
        public static void SetFileDropList(IEnumerable<string> paths)
        {
            SetFileDropList(paths, DefaultRetryCount, DefaultRetryInterval);
        }

        /// <summary>
        /// 再試行の回数と間隔を指定して、クリップボードにファイルのドロップリストを設定します。
        /// </summary>
        /// <param name="paths">設定するファイルやフォルダのパス。</param>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        public static void SetFileDropList(IEnumerable<string> paths, int retryCount, int retryInterval)
        {
            StringCollection fullPaths = ToFullPaths(paths);
            DataObject data = CreateDataObject();
            data.SetFileDropList(fullPaths);
            WriteDataObject(data, retryCount, retryInterval);
        }

        /// <summary>
        /// クリップボードにファイルのドロップリストを設定し、成功したかどうかを返します。
        /// </summary>
        /// <param name="paths">設定するファイルやフォルダのパス。</param>
        /// <returns>クリップボードに設定できた場合は true。</returns>
        public static bool TrySetFileDropList(IEnumerable<string> paths)
        {
            return TrySetFileDropList(paths, DefaultRetryCount, DefaultRetryInterval);
        }

        /// <summary>
        /// 再試行の回数と間隔を指定して、クリップボードにファイルのドロップリストを設定し、成功したかどうかを返します。
        /// </summary>
        /// <param name="paths">設定するファイルやフォルダのパス。</param>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        /// <returns>クリップボードに設定できた場合は true。</returns>
        public static bool TrySetFileDropList(IEnumerable<string> paths, int retryCount, int retryInterval)
        {
            return TryExecute(() => SetFileDropList(paths, retryCount, retryInterval), 0, 0);
        }

        /// <summary>
        /// クリップボードを空にします。
        /// </summary>
        public static void Clear()
        {
            Clear(DefaultRetryCount, DefaultRetryInterval);
        }

        /// <summary>
        /// 再試行の回数と間隔を指定して、クリップボードを空にします。
        /// </summary>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        public static void Clear(int retryCount, int retryInterval)
        {
            ThrowIfInvalidRetry(retryCount, retryInterval);

            // 空にした後の確定だけに失敗した場合に、他でコピーされた内容を消さないよう、Execute ではなく標準の再試行を使う
            RunInSta(() => WriteDataObject(new DataObject(), retryCount, retryInterval));
        }

        /// <summary>
        /// クリップボードを空にし、成功したかどうかを返します。
        /// </summary>
        /// <returns>クリアできた場合は true。</returns>
        public static bool TryClear()
        {
            return TryClear(DefaultRetryCount, DefaultRetryInterval);
        }

        /// <summary>
        /// 再試行の回数と間隔を指定して、クリップボードを空にし、成功したかどうかを返します。
        /// </summary>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        /// <returns>クリアできた場合は true。</returns>
        public static bool TryClear(int retryCount, int retryInterval)
        {
            return TryExecute(() => Clear(retryCount, retryInterval), 0, 0);
        }

        /// <summary>
        /// 処理を実行し、クリップボードを使用できない場合は指定した回数まで再試行します。
        /// </summary>
        /// <param name="action">実行する処理。</param>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        protected static void Execute(Action action, int retryCount, int retryInterval)
        {
            ThrowIfNull(action, "action");
            ThrowIfInvalidRetry(retryCount, retryInterval);

            int remaining = retryCount;
            while (true)
            {
                try
                {
                    action();
                    return;
                }
                catch (ExternalException ex)
                {
                    // データを読み取れない場合はコピー元の応答待ちに時間がかかることがあり、やり直しても直らないため再試行しない
                    if (remaining == 0 || ex.ErrorCode == ClipboardBadData)
                    {
                        throw;
                    }
                }

                remaining--;
                Thread.Sleep(retryInterval);
            }
        }

        /// <summary>
        /// 処理を再試行しながら実行し、成功したかどうかを返します。
        /// </summary>
        /// <param name="action">実行する処理。</param>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        /// <returns>成功した場合は true。</returns>
        protected static bool TryExecute(Action action, int retryCount, int retryInterval)
        {
            try
            {
                Execute(action, retryCount, retryInterval);
                return true;
            }
            catch (ExternalException)
            {
                return false;
            }
        }

        /// <summary>
        /// クリップボードを読み取る処理を実行し、失敗した場合は指定した回数と間隔に相当する時間まで再試行します。
        /// </summary>
        /// <param name="action">実行する処理。</param>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        protected static void ExecuteRead(Action action, int retryCount, int retryInterval)
        {
            ThrowIfNull(action, "action");
            ThrowIfInvalidRetry(retryCount, retryInterval);

            // 標準の Clipboard.GetDataObject は内部でも約 1 秒再試行するため、回数だけでなく経過時間でも打ち切る
            long limit = (long)retryCount * retryInterval;
            int remaining = retryCount;
            Stopwatch stopwatch = Stopwatch.StartNew();
            while (true)
            {
                try
                {
                    action();
                    return;
                }
                catch (ExternalException)
                {
                    if (remaining == 0 || stopwatch.ElapsedMilliseconds + retryInterval > limit)
                    {
                        throw;
                    }
                }

                remaining--;
                Thread.Sleep(retryInterval);
            }
        }

        /// <summary>
        /// 処理を STA スレッドで実行します（現在のスレッドが STA でない場合は共有の STA スレッドを使います）。
        /// </summary>
        /// <param name="action">実行する処理。</param>
        protected static void RunInSta(Action action)
        {
            ThrowIfNull(action, "action");
            if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
            {
                action();
                return;
            }

            // 待機中にスレッドが中止されても STA スレッドが使うため、completed は破棄しない
            ExceptionDispatchInfo error = null;
            var completed = new ManualResetEventSlim(false);
            EnqueueStaAction(() =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    error = ExceptionDispatchInfo.Capture(ex);
                }
                finally
                {
                    completed.Set();
                }
            });
            WaitUninterruptibly(completed);

            if (error != null)
            {
                error.Throw();
            }
        }

        /// <summary>
        /// 共有の STA スレッドで実行する処理を登録します。
        /// </summary>
        private static void EnqueueStaAction(Action action)
        {
            lock (StaActions)
            {
                if (staThread == null)
                {
                    // 呼び出しごとに作ると、Windows フォームがスレッドごとに持つ情報を解放するときに ApplicationExit イベントが発生するため、1 つを使い続ける
                    var thread = new Thread(RunStaActions);
                    thread.Name = "ClipboardUtility";
                    thread.IsBackground = true;
                    thread.SetApartmentState(ApartmentState.STA);

                    // 最初の呼び出し元の実行コンテキスト（偽装など）を引き継がない
                    if (ExecutionContext.IsFlowSuppressed())
                    {
                        thread.Start();
                    }
                    else
                    {
                        using (ExecutionContext.SuppressFlow())
                        {
                            thread.Start();
                        }
                    }

                    staThread = thread;
                }

                StaActions.Enqueue(action);
                Monitor.Pulse(StaActions);
            }
        }

        /// <summary>
        /// 登録された処理を順に実行します。
        /// </summary>
        private static void RunStaActions()
        {
            while (true)
            {
                DequeueStaAction()();
            }
        }

        /// <summary>
        /// 登録された処理を取り出し、無い場合は登録されるまで待ちます。
        /// </summary>
        private static Action DequeueStaAction()
        {
            lock (StaActions)
            {
                while (StaActions.Count == 0)
                {
                    Monitor.Wait(StaActions);
                }

                return StaActions.Dequeue();
            }
        }

        /// <summary>
        /// 割り込まれても完了まで待ち、割り込みは待機の後に改めて通知します。
        /// </summary>
        private static void WaitUninterruptibly(ManualResetEventSlim completed)
        {
            bool interrupted = false;
            while (true)
            {
                try
                {
                    completed.Wait();
                    break;
                }
                catch (ThreadInterruptedException)
                {
                    // 途中で戻ると、呼び出し元が失敗と判断した後に処理が実行されることがある
                    interrupted = true;
                }
            }

            if (interrupted)
            {
                Thread.CurrentThread.Interrupt();
            }
        }

        /// <summary>
        /// クリップボードに指定した形式のデータがあるかどうかを返します。
        /// </summary>
        /// <param name="format">クリップボード形式の名前。</param>
        /// <returns>データがある場合は true。</returns>
        protected static bool ContainsFormat(string format)
        {
            ThrowIfNullOrEmpty(format, "format");
            bool result = false;
            RunInSta(() =>
            {
                IDataObject data = Clipboard.GetDataObject();
                result = data != null && data.GetDataPresent(format, false);
            });

            return result;
        }

        /// <summary>
        /// クリップボードから指定した形式のデータを読み取ります。
        /// </summary>
        /// <typeparam name="T">データの型。</typeparam>
        /// <param name="format">クリップボード形式の名前。</param>
        /// <returns>データ。無い場合は null。</returns>
        protected static T ReadData<T>(string format) where T : class
        {
            ThrowIfNullOrEmpty(format, "format");
            T result = null;
            RunInSta(() =>
            {
                IDataObject data = Clipboard.GetDataObject();
                if (data == null || !data.GetDataPresent(format, false))
                {
                    return;
                }

                // 標準のクラスは読み取りの失敗を null で返すため、データが無い場合と区別できるように例外にする
                result = data.GetData(format, false) as T;
                if (result == null)
                {
                    throw new ExternalException("クリップボードのデータを読み取れませんでした。", ClipboardBadData);
                }
            });

            return result;
        }

        /// <summary>
        /// クリップボードのテキストを読み取ります。
        /// </summary>
        /// <returns>テキスト。無い場合は空文字列。</returns>
        protected static string ReadText()
        {
            return ReadData<string>(DataFormats.UnicodeText) ?? string.Empty;
        }

        /// <summary>
        /// クリップボードの画像を読み取ります。
        /// </summary>
        /// <returns>画像。無い場合は null。</returns>
        protected static Image ReadImage()
        {
            return ReadData<Image>(DataFormats.Bitmap);
        }

        /// <summary>
        /// クリップボードのファイルのドロップリストを読み取ります。
        /// </summary>
        /// <returns>パスの一覧。無い場合は空の一覧。</returns>
        protected static IList<string> ReadFileDropList()
        {
            return new List<string>(ReadData<string[]>(DataFormats.FileDrop) ?? new string[0]);
        }

        /// <summary>
        /// ほかのデバイスに同期（クラウドに送信）しない指定を付けた、空のデータを作成します。
        /// </summary>
        /// <returns>空のデータ。</returns>
        protected static DataObject CreateDataObject()
        {
            // Windows の「デバイス間での同期」が有効でも送信されないようにする（値は DWORD の 0）
            var data = new DataObject();
            data.SetData(CloudUploadFormat, false, new MemoryStream(new byte[sizeof(int)]));
            return data;
        }

        /// <summary>
        /// 再試行しながらデータをクリップボードに設定します。
        /// </summary>
        /// <param name="data">設定するデータ。</param>
        /// <param name="retryCount">再試行する回数。</param>
        /// <param name="retryInterval">再試行する間隔（ミリ秒）。</param>
        protected static void WriteDataObject(IDataObject data, int retryCount, int retryInterval)
        {
            ThrowIfNull(data, "data");
            ThrowIfInvalidRetry(retryCount, retryInterval);

            // Execute で再試行すると、コピーだけに失敗した場合も設定からやり直して変更の通知を繰り返すため、標準の再試行を使う
            Clipboard.SetDataObject(data, true, retryCount, retryInterval);
        }

        /// <summary>
        /// ビットマップをクリップボードに設定し、成功した場合は破棄します。
        /// </summary>
        private static void WriteImage(Bitmap bitmap, int retryCount, int retryInterval)
        {
            DataObject data = CreateDataObject();
            data.SetImage(bitmap);
            try
            {
                WriteDataObject(data, retryCount, retryInterval);
            }
            catch (ThreadStateException)
            {
                // STA でないため登録されていない
                bitmap.Dispose();
                throw;
            }

            // その他の理由で失敗した場合は、登録だけ成功してクリップボードが参照していることがあるため、破棄しない
            bitmap.Dispose();
        }

        /// <summary>
        /// 画像を、透過部分を白で塗りつぶしたビットマップにコピーします。
        /// </summary>
        private static Bitmap CreateOpaqueCopy(Image image)
        {
            var copy = new Bitmap(image.Width, image.Height, PixelFormat.Format32bppRgb);
            try
            {
                using (Graphics graphics = Graphics.FromImage(copy))
                {
                    graphics.Clear(Color.White);
                    graphics.DrawImage(image, 0, 0, copy.Width, copy.Height);
                }

                return copy;
            }
            catch
            {
                copy.Dispose();
                throw;
            }
        }

        /// <summary>
        /// パスを検証し、絶対パスの一覧に変換します。
        /// </summary>
        private static StringCollection ToFullPaths(IEnumerable<string> paths)
        {
            ThrowIfNull(paths, "paths");

            var fullPaths = new StringCollection();
            foreach (string path in paths)
            {
                ThrowIfNullOrEmpty(path, "paths");
                fullPaths.Add(Path.GetFullPath(path));
            }

            if (fullPaths.Count == 0)
            {
                throw new ArgumentException("パスを 1 つ以上指定してください。", "paths");
            }

            return fullPaths;
        }

        /// <summary>
        /// 再試行の回数か間隔が負の値の場合に例外を投げます。
        /// </summary>
        private static void ThrowIfInvalidRetry(int retryCount, int retryInterval)
        {
            ThrowIfOutOfRange(retryCount, 0, int.MaxValue, "retryCount");
            ThrowIfOutOfRange(retryInterval, 0, int.MaxValue, "retryInterval");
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
}
