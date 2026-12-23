// バージョン: 1.0.0（変更点は ClipboardUtility.md の「更新履歴」を参照）

using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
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
        /// ビットマップのクリップボード形式です。
        /// </summary>
        private const int CfBitmap = 2;

        /// <summary>
        /// Unicode テキストのクリップボード形式です。
        /// </summary>
        private const int CfUnicodeText = 13;

        /// <summary>
        /// ファイルのドロップリストのクリップボード形式です。
        /// </summary>
        private const int CfHDrop = 15;

        /// <summary>
        /// クリップボードを開けないことを表す HRESULT（CLIPBRD_E_CANT_OPEN）です。
        /// </summary>
        private const int ClipboardCannotOpen = unchecked((int)0x800401D0);

        /// <summary>
        /// クリップボードを空にできないことを表す HRESULT（CLIPBRD_E_CANT_EMPTY）です。
        /// </summary>
        private const int ClipboardCannotEmpty = unchecked((int)0x800401D1);

        /// <summary>
        /// クリップボードのデータが正しくないことを表す HRESULT（CLIPBRD_E_BAD_DATA）です。
        /// </summary>
        private const int ClipboardBadData = unchecked((int)0x800401D3);

        /// <summary>
        /// メッセージ専用ウィンドウの親に指定する値（HWND_MESSAGE）です。
        /// </summary>
        private static readonly IntPtr HwndMessage = new IntPtr(-3);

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
            return ContainsFormat(CfUnicodeText);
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
            Execute(() => { result = ReadText(); }, retryCount, retryInterval);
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
            bool succeeded = TryExecute(() => { result = ReadText(); }, retryCount, retryInterval);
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
            var data = new DataObject();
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
            return ContainsFormat(CfBitmap);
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
            Execute(() => { result = ReadImage(); }, retryCount, retryInterval);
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
            bool succeeded = TryExecute(() => { result = ReadImage(); }, retryCount, retryInterval);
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
            return ContainsFormat(CfHDrop);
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
            Execute(() => { result = ReadFileDropList(); }, retryCount, retryInterval);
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
            bool succeeded = TryExecute(() => { result = ReadFileDropList(); }, retryCount, retryInterval);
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
            var data = new DataObject();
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
            Execute(EmptyClipboard, retryCount, retryInterval);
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
            return TryExecute(EmptyClipboard, retryCount, retryInterval);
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
            ThrowIfOutOfRange(retryCount, 0, int.MaxValue, "retryCount");
            ThrowIfOutOfRange(retryInterval, 0, int.MaxValue, "retryInterval");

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
        /// クリップボードを開いた状態で処理を 1 回実行します。
        /// </summary>
        /// <param name="action">実行する処理。</param>
        protected static void ExecuteWithOpenClipboard(Action action)
        {
            ThrowIfNull(action, "action");

            // ウィンドウを指定せずに開くと、同じように開いた他の処理との競合を検出できないことがあるため、専用のウィンドウで開く。
            // NativeWindow を使うと、後から Application.SetCompatibleTextRenderingDefault を呼べなくなるため、API で作る
            IntPtr window = NativeMethods.CreateWindowEx(0, "Static", null, 0, 0, 0, 0, 0, HwndMessage, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            if (window == IntPtr.Zero)
            {
                throw new ExternalException("クリップボードを開くためのウィンドウを作れませんでした。", ClipboardCannotOpen);
            }

            try
            {
                if (!NativeMethods.OpenClipboard(window))
                {
                    throw new ExternalException("クリップボードを開けませんでした。他のプロセスが使用している可能性があります。", ClipboardCannotOpen);
                }

                try
                {
                    action();
                }
                finally
                {
                    NativeMethods.CloseClipboard();
                }
            }
            finally
            {
                NativeMethods.DestroyWindow(window);
            }
        }

        /// <summary>
        /// クリップボードに指定した形式のデータがあるかどうかを返します。
        /// </summary>
        /// <param name="format">クリップボード形式の番号。</param>
        /// <returns>データがある場合は true。</returns>
        protected static bool ContainsFormat(int format)
        {
            return NativeMethods.IsClipboardFormatAvailable((uint)format);
        }

        /// <summary>
        /// クリップボードのテキストを 1 回だけ読み取ります。
        /// </summary>
        /// <returns>テキスト。無い場合は空文字列。</returns>
        protected static string ReadText()
        {
            string text = string.Empty;
            ExecuteWithOpenClipboard(() =>
            {
                IntPtr handle = GetClipboardHandle(CfUnicodeText);
                if (handle != IntPtr.Zero)
                {
                    text = ReadUnicodeString(handle);
                }
            });

            return text;
        }

        /// <summary>
        /// クリップボードの画像を 1 回だけ読み取ります。
        /// </summary>
        /// <returns>画像。無い場合は null。</returns>
        protected static Image ReadImage()
        {
            Image image = null;
            ExecuteWithOpenClipboard(() =>
            {
                IntPtr handle = GetClipboardHandle(CfBitmap);
                if (handle != IntPtr.Zero)
                {
                    image = CopyFromHbitmap(handle);
                }
            });

            return image;
        }

        /// <summary>
        /// クリップボードのファイルのドロップリストを 1 回だけ読み取ります。
        /// </summary>
        /// <returns>パスの一覧。無い場合は空の一覧。</returns>
        protected static IList<string> ReadFileDropList()
        {
            var paths = new List<string>();
            ExecuteWithOpenClipboard(() =>
            {
                IntPtr handle = GetClipboardHandle(CfHDrop);
                if (handle == IntPtr.Zero)
                {
                    return;
                }

                uint count = NativeMethods.DragQueryFile(handle, uint.MaxValue, null, 0);
                for (uint i = 0; i < count; i++)
                {
                    uint length = NativeMethods.DragQueryFile(handle, i, null, 0);
                    if (length == 0)
                    {
                        throw CreateBadDataException();
                    }

                    var buffer = new StringBuilder((int)length + 1);
                    NativeMethods.DragQueryFile(handle, i, buffer, (uint)buffer.Capacity);
                    paths.Add(buffer.ToString());
                }
            });

            return paths;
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
            ThrowIfOutOfRange(retryCount, 0, int.MaxValue, "retryCount");
            ThrowIfOutOfRange(retryInterval, 0, int.MaxValue, "retryInterval");

            // Execute で再試行すると、コピーだけに失敗した場合も設定からやり直して変更の通知を繰り返すため、標準の再試行を使う
            Clipboard.SetDataObject(data, true, retryCount, retryInterval);
        }

        /// <summary>
        /// クリップボードを 1 回だけ空にします。
        /// </summary>
        protected static void EmptyClipboard()
        {
            ExecuteWithOpenClipboard(() =>
            {
                if (!NativeMethods.EmptyClipboard())
                {
                    throw new ExternalException("クリップボードを空にできませんでした。", ClipboardCannotEmpty);
                }
            });
        }

        /// <summary>
        /// 開いているクリップボードから、指定した形式のデータのハンドルを取得します。
        /// </summary>
        /// <param name="format">クリップボード形式の番号。</param>
        /// <returns>データのハンドル。データが無い場合は IntPtr.Zero。</returns>
        protected static IntPtr GetClipboardHandle(int format)
        {
            if (!ContainsFormat(format))
            {
                return IntPtr.Zero;
            }

            IntPtr handle = NativeMethods.GetClipboardData((uint)format);
            if (handle == IntPtr.Zero)
            {
                throw CreateBadDataException();
            }

            return handle;
        }

        /// <summary>
        /// グローバル メモリにある Unicode 文字列を読み取ります。
        /// </summary>
        private static string ReadUnicodeString(IntPtr handle)
        {
            IntPtr pointer = NativeMethods.GlobalLock(handle);
            if (pointer == IntPtr.Zero)
            {
                throw CreateBadDataException();
            }

            try
            {
                // 終端の null 文字が無いデータでも範囲外を読まないよう、メモリの大きさまでを調べる
                int max = (int)Math.Min(NativeMethods.GlobalSize(handle).ToUInt64() / 2, int.MaxValue / 2);
                int length = 0;
                while (length < max && Marshal.ReadInt16(pointer, length * 2) != 0)
                {
                    length++;
                }

                return Marshal.PtrToStringUni(pointer, length);
            }
            catch (OutOfMemoryException)
            {
                throw CreateBadDataException();
            }
            finally
            {
                NativeMethods.GlobalUnlock(handle);
            }
        }

        /// <summary>
        /// クリップボードのデータを読み取れないことを表す例外を作ります。
        /// </summary>
        private static ExternalException CreateBadDataException()
        {
            return new ExternalException("クリップボードのデータを読み取れませんでした。", ClipboardBadData);
        }

        /// <summary>
        /// ビットマップをクリップボードに設定し、クリップボードから参照されていなければ破棄します。
        /// </summary>
        private static void WriteImage(Bitmap bitmap, int retryCount, int retryInterval)
        {
            var data = new DataObject();
            data.SetImage(bitmap);
            try
            {
                WriteDataObject(data, retryCount, retryInterval);
            }
            finally
            {
                // 登録だけ成功した場合はクリップボードが bitmap を参照したままなので、破棄しない
                if (NativeMethods.OleIsCurrentClipboard(data) != 0)
                {
                    bitmap.Dispose();
                }
            }
        }

        /// <summary>
        /// ビットマップのハンドルから、クリップボードを閉じた後も使える画像を作ります。
        /// </summary>
        private static Image CopyFromHbitmap(IntPtr handle)
        {
            try
            {
                return Image.FromHbitmap(handle);
            }
            catch (ExternalException)
            {
                throw CreateBadDataException();
            }
            catch (ArgumentException)
            {
                // GDI+ は、扱えないビットマップやメモリ不足を ExternalException 以外の例外で知らせることがある
                throw CreateBadDataException();
            }
            catch (OutOfMemoryException)
            {
                throw CreateBadDataException();
            }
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

        /// <summary>
        /// Windows の関数の宣言です。
        /// </summary>
        private class NativeMethods
        {
            [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            public static extern IntPtr CreateWindowEx(
                int dwExStyle,
                string lpClassName,
                string lpWindowName,
                int dwStyle,
                int x,
                int y,
                int nWidth,
                int nHeight,
                IntPtr hWndParent,
                IntPtr hMenu,
                IntPtr hInstance,
                IntPtr lpParam);

            [DllImport("user32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool DestroyWindow(IntPtr hWnd);

            [DllImport("user32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool OpenClipboard(IntPtr hWndNewOwner);

            [DllImport("user32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool CloseClipboard();

            [DllImport("user32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool EmptyClipboard();

            [DllImport("user32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool IsClipboardFormatAvailable(uint format);

            [DllImport("user32.dll", SetLastError = true)]
            public static extern IntPtr GetClipboardData(uint uFormat);

            [DllImport("ole32.dll")]
            public static extern int OleIsCurrentClipboard(System.Runtime.InteropServices.ComTypes.IDataObject pDataObj);

            [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
            public static extern uint DragQueryFile(IntPtr hDrop, uint iFile, StringBuilder lpszFile, uint cch);

            [DllImport("kernel32.dll", SetLastError = true)]
            public static extern IntPtr GlobalLock(IntPtr hMem);

            [DllImport("kernel32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool GlobalUnlock(IntPtr hMem);

            [DllImport("kernel32.dll", SetLastError = true)]
            public static extern UIntPtr GlobalSize(IntPtr hMem);
        }
    }
}
