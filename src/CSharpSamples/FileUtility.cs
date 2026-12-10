using System;
using System.IO;
using System.Text;

namespace CSharpSamples
{
    /// <summary>
    /// ファイルを扱うメソッドを提供します。
    /// </summary>
    public class FileUtility
    {
        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。このクラスは静的メソッドだけを持つため、インスタンスは作りません。
        /// </summary>
        protected FileUtility()
        {
        }

        /// <summary>
        /// ファイルのあるフォルダが無ければ作成します。
        /// </summary>
        /// <param name="filePath">ファイルのパス。</param>
        /// <exception cref="ArgumentNullException"><paramref name="filePath"/> が null の場合。</exception>
        public static void EnsureDirectory(string filePath)
        {
            Guard.NotNullOrEmpty(filePath, "filePath");
            string directory = Path.GetDirectoryName(Path.GetFullPath(filePath));
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }
        }

        /// <summary>
        /// 他のプロセスが書き込み中のファイルでも読めるように、共有モードで全文を読み込みます。
        /// ログファイルなどの読み込みに使います。
        /// </summary>
        /// <param name="path">ファイルのパス。</param>
        /// <param name="encoding">文字コード。BOM がある場合は BOM を優先します。</param>
        /// <returns>ファイルの内容。</returns>
        /// <exception cref="ArgumentNullException">引数が null の場合。</exception>
        public static string ReadAllTextShared(string path, Encoding encoding)
        {
            Guard.NotNullOrEmpty(path, "path");
            Guard.NotNull(encoding, "encoding");
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream, encoding, true))
            {
                return reader.ReadToEnd();
            }
        }

        /// <summary>
        /// 一時ファイルに書き込んでから置き換えることで、書き込み途中の状態が残らないようにファイルを保存します。
        /// フォルダが無ければ作成します。
        /// </summary>
        /// <param name="path">保存先のパス。</param>
        /// <param name="contents">書き込む文字列。</param>
        /// <param name="encoding">文字コード。</param>
        /// <exception cref="ArgumentNullException">引数が null の場合。</exception>
        public static void WriteAllTextAtomic(string path, string contents, Encoding encoding)
        {
            Guard.NotNullOrEmpty(path, "path");
            Guard.NotNull(contents, "contents");
            Guard.NotNull(encoding, "encoding");

            string fullPath = Path.GetFullPath(path);
            EnsureDirectory(fullPath);
            string tempPath = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(tempPath, contents, encoding);
                if (File.Exists(fullPath))
                {
                    File.Replace(tempPath, fullPath, null);
                }
                else
                {
                    File.Move(tempPath, fullPath);
                }
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
        }
    }
}
