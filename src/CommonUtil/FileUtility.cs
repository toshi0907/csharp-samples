// バージョン: 2.2.0（変更点は doc/src/FileUtility/index.html の「更新履歴」を参照）

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CommonUtil
{
    /// <summary>
    /// ファイルを扱うメソッドを提供します。
    /// </summary>
    public class FileUtility
    {
        private const int ShiftJisCodePage = 932;

        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected FileUtility()
        {
        }

        /// <summary>
        /// ファイルのあるフォルダが無ければ作成します。
        /// </summary>
        /// <param name="filePath">ファイルのパス。</param>
        public static void EnsureDirectory(string filePath)
        {
            ThrowIfNullOrEmpty(filePath, "filePath");
            string directory = Path.GetDirectoryName(Path.GetFullPath(filePath));
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }
        }

        /// <summary>
        /// 他のプロセスが書き込み中のファイルでも読めるように、共有モードで全行を読み込みます。
        /// </summary>
        /// <param name="path">ファイルのパス。</param>
        /// <param name="encoding">文字コード。</param>
        /// <returns>ファイルの各行（改行は含まない）。</returns>
        public static string[] ReadAllLinesShared(string path, Encoding encoding)
        {
            ThrowIfNullOrEmpty(path, "path");
            ThrowIfNull(encoding, "encoding");
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream, encoding, true))
            {
                var lines = new List<string>();
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    lines.Add(line);
                }
                return lines.ToArray();
            }
        }

        /// <summary>
        /// 他のプロセスが書き込み中のファイルでも読めるように、共有モードで全文を読み込みます。
        /// </summary>
        /// <param name="path">ファイルのパス。</param>
        /// <param name="encoding">文字コード。</param>
        /// <returns>ファイルの内容。</returns>
        public static string ReadAllTextShared(string path, Encoding encoding)
        {
            ThrowIfNullOrEmpty(path, "path");
            ThrowIfNull(encoding, "encoding");
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream, encoding, true))
            {
                return reader.ReadToEnd();
            }
        }

        /// <summary>
        /// 共有モードで全文を UTF-8 として読み込み、UTF-8 として正しくない場合は Shift_JIS として読み込みます。
        /// </summary>
        /// <param name="path">ファイルのパス。</param>
        /// <returns>ファイルの内容。</returns>
        public static string ReadAllTextSharedUtf8OrShiftJis(string path)
        {
            try
            {
                return ReadAllTextShared(path, new UTF8Encoding(false, true));
            }
            catch (DecoderFallbackException)
            {
                // UTF-8 として読めないファイルは、日本語版の Excel などが保存した Shift_JIS とみなす
                return ReadAllTextShared(path, Encoding.GetEncoding(ShiftJisCodePage));
            }
        }

        /// <summary>
        /// 一時ファイルに書き込んでから置き換えることで、書き込み途中の状態が残らないようにファイルを保存します。
        /// </summary>
        /// <param name="path">保存先のパス。</param>
        /// <param name="contents">書き込む文字列。</param>
        /// <param name="encoding">文字コード。</param>
        public static void WriteAllTextAtomic(string path, string contents, Encoding encoding)
        {
            ThrowIfNullOrEmpty(path, "path");
            ThrowIfNull(contents, "contents");
            ThrowIfNull(encoding, "encoding");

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
    }
}
