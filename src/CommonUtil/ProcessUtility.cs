// バージョン: 1.0.0（変更点は ProcessUtility.md の「更新履歴」を参照）

using System;
using System.Diagnostics;
using System.IO;

namespace CommonUtil
{
    /// <summary>
    /// フォルダ・ファイル・URL を、エクスプローラーや既定のアプリ、VSCode で開くメソッドを提供します。
    /// </summary>
    public class ProcessUtility
    {
        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected ProcessUtility()
        {
        }

        /// <summary>
        /// フォルダ、またはファイルのあるフォルダをエクスプローラーで開きます。
        /// </summary>
        /// <param name="path">フォルダまたはファイルのパス。</param>
        public static void OpenDirByExplorer(string path)
        {
            string directory = FindDirectory(path);
            if (directory != null)
            {
                // カレント ディレクトリなどにある同名のファイルを起動しないよう、Windows フォルダのものを指定する
                string explorerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "EXPLORER.EXE");

                // コンマや空白を含むパスも 1 つの引数として渡すため、二重引用符で囲む
                StartProcess(new ProcessStartInfo(explorerPath, "\"" + directory + "\""));
            }
        }

        /// <summary>
        /// ファイルを指定したフォルダへコピーし、コピー先のファイルを既定のアプリで開きます。
        /// </summary>
        /// <param name="path">開くファイルのパス。</param>
        /// <param name="copyDirPath">コピー先のフォルダのパス。</param>
        public static void OpenFileWithCopy(string path, string copyDirPath)
        {
            string copiedPath = CopyToDirectory(path, copyDirPath);
            if (copiedPath != null)
            {
                StartProcess(new ProcessStartInfo(copiedPath));
            }
        }

        /// <summary>
        /// 絶対 URL として正しい形式の場合だけ、URL を既定のアプリで開きます。
        /// </summary>
        /// <param name="url">開く URL。</param>
        public static void OpenWebUrl(string url)
        {
            if (Uri.IsWellFormedUriString(url, UriKind.Absolute))
            {
                StartProcess(new ProcessStartInfo(url));
            }
        }

        /// <summary>
        /// ワークスペース ファイルを VSCode で開きます。
        /// </summary>
        /// <param name="workspaceFile">開くワークスペース ファイルのパス。</param>
        /// <param name="vsCodeExePath">VSCode の実行ファイルのパス。</param>
        public static void OpenInVsCode(string workspaceFile, string vsCodeExePath)
        {
            StartProcess(CreateVsCodeStartInfo(workspaceFile, vsCodeExePath));
        }

        /// <summary>
        /// パスがフォルダならそのフォルダ、ファイルならファイルのあるフォルダの絶対パスを返します。
        /// </summary>
        /// <param name="path">フォルダまたはファイルのパス。</param>
        /// <returns>フォルダの絶対パス。どちらも存在しない場合は null。</returns>
        protected static string FindDirectory(string path)
        {
            if (Directory.Exists(path))
            {
                return Path.GetFullPath(path);
            }

            // ファイル名だけの相対パスでもフォルダを求められるよう、絶対パスにしてから取り出す
            return File.Exists(path) ? Path.GetDirectoryName(Path.GetFullPath(path)) : null;
        }

        /// <summary>
        /// ファイルを指定したフォルダへ同じ名前で上書きコピーします。
        /// </summary>
        /// <param name="path">コピーするファイルのパス。</param>
        /// <param name="copyDirPath">コピー先のフォルダのパス。</param>
        /// <returns>コピー先のファイルの絶対パス。コピーするファイルが存在しない場合は null。</returns>
        protected static string CopyToDirectory(string path, string copyDirPath)
        {
            ThrowIfNullOrEmpty(copyDirPath, "copyDirPath");
            if (!File.Exists(path))
            {
                return null;
            }

            string copiedPath = Path.GetFullPath(Path.Combine(copyDirPath, Path.GetFileName(path)));
            File.Copy(path, copiedPath, true);

            // 読み取り専用・隠しファイル・システムの属性もコピーされ、次に上書きできなくなるため外す
            File.SetAttributes(copiedPath, File.GetAttributes(copiedPath) & ~(FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System));
            return copiedPath;
        }

        /// <summary>
        /// ワークスペース ファイルを VSCode で開くための起動情報を作ります。
        /// </summary>
        /// <param name="workspaceFile">開くワークスペース ファイルのパス。</param>
        /// <param name="vsCodeExePath">VSCode の実行ファイルのパス。</param>
        /// <returns>VSCode の起動情報。</returns>
        protected static ProcessStartInfo CreateVsCodeStartInfo(string workspaceFile, string vsCodeExePath)
        {
            ThrowIfNullOrEmpty(workspaceFile, "workspaceFile");
            ThrowIfNullOrEmpty(vsCodeExePath, "vsCodeExePath");

            if (workspaceFile.IndexOf('"') >= 0)
            {
                throw new ArgumentException("二重引用符を含むパスは指定できません。", "workspaceFile");
            }

            // - で始まると、ファイルではなく VSCode のオプションとして解釈される
            if (workspaceFile[0] == '-')
            {
                throw new ArgumentException("- で始まるパスは指定できません。", "workspaceFile");
            }

            // 末尾の \ が閉じの二重引用符をエスケープしないよう、末尾の \ だけ 2 重にする
            int trailingCount = workspaceFile.Length - workspaceFile.TrimEnd('\\').Length;
            string arguments = "--no-sandbox \"" + workspaceFile + new string('\\', trailingCount) + "\"";

            var startInfo = new ProcessStartInfo(vsCodeExePath, arguments);
            startInfo.UseShellExecute = false;
            return startInfo;
        }

        /// <summary>
        /// プロセスを起動し、終了を待たずに戻ります。
        /// </summary>
        /// <param name="startInfo">起動情報。</param>
        protected static void StartProcess(ProcessStartInfo startInfo)
        {
            ThrowIfNull(startInfo, "startInfo");

            // Dispose してもプロセスは終了しない（既存のプロセスで開いた場合は null が返る）
            using (Process.Start(startInfo))
            {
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
