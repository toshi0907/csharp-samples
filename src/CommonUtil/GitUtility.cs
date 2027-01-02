// バージョン: 1.0.0（変更点は doc/src/GitUtility/index.html の「更新履歴」を参照）

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace CommonUtil
{
    /// <summary>
    /// インストール済みの git.exe を実行して、リポジトリの情報・変更状態・履歴の取得と、add・commit・push などの操作を行います。
    /// </summary>
    public class GitUtility
    {
        /// <summary>
        /// <see cref="TimeoutMilliseconds"/> の既定値（ミリ秒）です。
        /// </summary>
        protected const int DefaultTimeoutMilliseconds = 300000;

        /// <summary>
        /// 強制終了した後に、プロセスの終了と出力の読み取りの完了を待つ時間の上限（ミリ秒）です。
        /// </summary>
        private const int KillWaitMilliseconds = 5000;

        private const string LocalBranchPrefix = "refs/heads/";
        private const string RemoteBranchPrefix = "refs/remotes/";
        private const string TagPrefix = "refs/tags/";

        /// <summary>
        /// ログの 1 件分の項目（コミット ID、親、作成者、作成日時、コミッター、コミット日時、件名、メッセージ全体）です。
        /// </summary>
        private const string LogFormat = "%H%x00%P%x00%an%x00%ae%x00%ad%x00%cn%x00%ce%x00%cd%x00%s%x00%B";

        private const int LogFieldCount = 10;

        /// <summary>
        /// 対象のリポジトリや動作を変えてしまうため、親プロセスから引き継がない環境変数です。
        /// </summary>
        private static readonly string[] RemovedEnvironmentVariables =
        {
            "GIT_DIR", "GIT_WORK_TREE", "GIT_INDEX_FILE", "GIT_COMMON_DIR", "GIT_OBJECT_DIRECTORY",
            "GIT_ALTERNATE_OBJECT_DIRECTORIES", "GIT_NAMESPACE", "GIT_PREFIX", "GIT_EXTERNAL_DIFF",
            "GIT_GLOB_PATHSPECS", "GIT_NOGLOB_PATHSPECS", "GIT_ICASE_PATHSPECS", "GIT_ASKPASS", "SSH_ASKPASS"
        };

        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        private readonly string repositoryPath;
        private readonly string gitPath;
        private int timeoutMilliseconds = DefaultTimeoutMilliseconds;

        /// <summary>
        /// 操作するリポジトリのフォルダを指定して、git.exe を自動で探すインスタンスを作ります。
        /// </summary>
        /// <param name="repositoryPath">リポジトリのフォルダ（サブフォルダでもよい）のパス。</param>
        public GitUtility(string repositoryPath)
            : this(repositoryPath, null)
        {
        }

        /// <summary>
        /// 操作するリポジトリのフォルダと、git.exe のパスを指定してインスタンスを作ります。
        /// </summary>
        /// <param name="repositoryPath">リポジトリのフォルダ（サブフォルダでもよい）のパス。</param>
        /// <param name="gitPath">git.exe のパス。null の場合は自動で探す。</param>
        public GitUtility(string repositoryPath, string gitPath)
        {
            ThrowIfNullOrEmpty(repositoryPath, "repositoryPath");
            this.repositoryPath = Path.GetFullPath(repositoryPath);

            if (gitPath != null)
            {
                ThrowIfNullOrEmpty(gitPath, "gitPath");

                this.gitPath = Path.GetFullPath(gitPath);

                // バッチ ファイルは cmd.exe が引数を解釈し直すため、引用符で囲んでも別のコマンドを実行されるおそれがある
                string extension = Path.GetExtension(this.gitPath);
                if (string.Equals(extension, ".cmd", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(extension, ".bat", StringComparison.OrdinalIgnoreCase))
                {
                    throw new ArgumentException("バッチ ファイルは指定できません。", "gitPath");
                }
            }
        }

        /// <summary>
        /// コンストラクターで指定したフォルダの絶対パスを取得します。
        /// </summary>
        public virtual string RepositoryPath
        {
            get { return repositoryPath; }
        }

        /// <summary>
        /// git のコマンド 1 回の終了を待つ時間の上限（ミリ秒）を取得または設定します。
        /// </summary>
        public virtual int TimeoutMilliseconds
        {
            get
            {
                return timeoutMilliseconds;
            }

            set
            {
                ThrowIfOutOfRange(value, Timeout.Infinite, int.MaxValue, "value");
                timeoutMilliseconds = value;
            }
        }

        /// <summary>
        /// インストール済みの git.exe を、PATH と既定のインストール先から探します。
        /// </summary>
        /// <returns>git.exe の絶対パス。見つからない場合は null。</returns>
        public static string FindGitPath()
        {
            var directories = new List<string>();
            foreach (string item in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(';'))
            {
                // カレント ディレクトリにある偽の git.exe を実行しないよう、絶対パスのフォルダだけを対象にする
                string directory = item.Trim().Trim('"');
                if (Regex.IsMatch(directory, @"^([A-Za-z]:[\\/]|\\\\)") && directory.IndexOfAny(Path.GetInvalidPathChars()) < 0)
                {
                    directories.Add(directory);
                }
            }

            foreach (string name in new[] { "ProgramW6432", "ProgramFiles", "ProgramFiles(x86)" })
            {
                string programFiles = Environment.GetEnvironmentVariable(name);
                if (!string.IsNullOrEmpty(programFiles))
                {
                    directories.Add(Path.Combine(programFiles, @"Git\cmd"));
                }
            }

            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (localAppData.Length > 0)
            {
                directories.Add(Path.Combine(localAppData, @"Programs\Git\cmd"));
            }

            return directories.Select(directory => Path.Combine(directory, "git.exe")).FirstOrDefault(File.Exists);
        }

        /// <summary>
        /// URL に含まれる認証情報（パスワードやトークン）を取り除きます。
        /// </summary>
        /// <param name="text">URL、または URL を含む文字列。</param>
        /// <returns>認証情報を取り除いた文字列。null の場合は null。</returns>
        public static string RemoveCredentials(string text)
        {
            if (text == null)
            {
                return null;
            }

            return Regex.Replace(
                text,
                @"(?<scheme>[A-Za-z][A-Za-z0-9+.\-]*://)(?<user>[^/?#\s@:]*)(?<rest>[^/?#\s]*)@",
                match =>
                {
                    // ssh のユーザー名（git@ など）は接続に必要で秘密ではないので残す
                    bool isSsh = match.Groups["scheme"].Value.IndexOf("ssh", StringComparison.OrdinalIgnoreCase) >= 0;
                    return match.Groups["scheme"].Value + (isSsh ? match.Groups["user"].Value + "@" : string.Empty);
                });
        }

        /// <summary>
        /// 指定したフォルダが git のリポジトリの中にあるかどうかを返します。
        /// </summary>
        /// <returns>git がリポジトリとして扱える場合は true。</returns>
        public virtual bool IsRepository()
        {
            return Directory.Exists(RepositoryPath) && TryExecute(RepositoryPath, "rev-parse", "--git-dir").ExitCode == 0;
        }

        /// <summary>
        /// リポジトリのルート、現在のブランチ、HEAD のコミット ID、リモートをまとめて取得します。
        /// </summary>
        /// <returns>リポジトリの情報。</returns>
        public virtual GitRepositoryInfo GetRepositoryInfo()
        {
            var info = new GitRepositoryInfo();
            info.RootPath = GetRootPath();
            info.BranchName = GetCurrentBranchName();
            info.HeadCommitId = GetHeadCommitId();
            info.Remotes = GetRemotes();
            return info;
        }

        /// <summary>
        /// 作業ツリーのルート フォルダのパスを取得します。
        /// </summary>
        /// <returns>ルート フォルダの絶対パス。</returns>
        public virtual string GetRootPath()
        {
            string root = ExecuteText("rev-parse", "--show-toplevel").TrimEnd('\r', '\n');
            return root.Replace('/', Path.DirectorySeparatorChar);
        }

        /// <summary>
        /// 現在のブランチ名を取得します。
        /// </summary>
        /// <returns>ブランチ名。ブランチ以外をチェックアウトしている（detached HEAD）場合は null。</returns>
        public virtual string GetCurrentBranchName()
        {
            string name = ExecuteOptional("symbolic-ref", "--quiet", "HEAD");
            return name == null ? null : RemovePrefix(name, LocalBranchPrefix);
        }

        /// <summary>
        /// HEAD のコミット ID を取得します。
        /// </summary>
        /// <returns>コミット ID。まだコミットが無い場合は null。</returns>
        public virtual string GetHeadCommitId()
        {
            return ExecuteOptional("rev-parse", "--quiet", "--verify", "HEAD^{commit}");
        }

        /// <summary>
        /// 登録されているリモートの一覧を取得します。
        /// </summary>
        /// <returns>リモートの一覧。無い場合は空の一覧。</returns>
        public virtual IList<GitRemoteInfo> GetRemotes()
        {
            var remotes = new List<GitRemoteInfo>();
            foreach (string name in GetRemoteNames())
            {
                var remote = new GitRemoteInfo();
                remote.Name = name;
                remote.FetchUrl = GetRemoteUrl("--", name);
                remote.PushUrl = GetRemoteUrl("--push", "--", name);
                remotes.Add(remote);
            }

            return remotes;
        }

        /// <summary>
        /// 変更されたファイル（管理対象外のファイルを含む）の一覧を取得します。
        /// </summary>
        /// <returns>変更されたファイルの一覧。変更が無い場合は空の一覧。</returns>
        public virtual IList<GitStatusEntry> GetStatus()
        {
            return ParseStatus(ExecuteText("status", "--porcelain", "-z", "--untracked-files=all"));
        }

        /// <summary>
        /// コミットしていない変更（管理対象外のファイルを含む）があるかどうかを返します。
        /// </summary>
        /// <returns>変更がある場合は true。</returns>
        public virtual bool HasUncommittedChanges()
        {
            return GetStatus().Count > 0;
        }

        /// <summary>
        /// コミットしていない変更の差分を取得します。
        /// </summary>
        /// <param name="target">比較する対象。</param>
        /// <returns>差分（unified 形式）の文字列。差分が無い場合は空文字列。</returns>
        public virtual string GetDiff(GitDiffTarget target)
        {
            return GetDiff(target, null, null);
        }

        /// <summary>
        /// コミットしていない変更の差分を、パスと文字コードを指定して取得します。
        /// </summary>
        /// <param name="target">比較する対象。</param>
        /// <param name="path">ルートからの相対パスまたは絶対パス。null の場合はすべてのファイル。</param>
        /// <param name="encoding">ファイルの内容の文字コード。null の場合は UTF-8。</param>
        /// <returns>差分（unified 形式）の文字列。差分が無い場合は空文字列。</returns>
        public virtual string GetDiff(GitDiffTarget target, string path, Encoding encoding)
        {
            switch (target)
            {
                case GitDiffTarget.WorkingTree:
                    return ExecuteDiff(new string[0], path, encoding);
                case GitDiffTarget.Staged:
                    return ExecuteDiff(new[] { "--cached" }, path, encoding);
                case GitDiffTarget.Head:
                    return ExecuteDiff(new[] { "HEAD" }, path, encoding);
                default:
                    throw new ArgumentOutOfRangeException("target");
            }
        }

        /// <summary>
        /// 2 つのコミットの間の差分を取得します。
        /// </summary>
        /// <param name="fromRevision">比較元のコミット ID・ブランチ名・タグ名など。</param>
        /// <param name="toRevision">比較先のコミット ID・ブランチ名・タグ名など。</param>
        /// <returns>差分（unified 形式）の文字列。差分が無い場合は空文字列。</returns>
        public virtual string GetDiffBetween(string fromRevision, string toRevision)
        {
            return GetDiffBetween(fromRevision, toRevision, null, null);
        }

        /// <summary>
        /// 2 つのコミットの間の差分を、パスと文字コードを指定して取得します。
        /// </summary>
        /// <param name="fromRevision">比較元のコミット ID・ブランチ名・タグ名など。</param>
        /// <param name="toRevision">比較先のコミット ID・ブランチ名・タグ名など。</param>
        /// <param name="path">ルートからの相対パスまたは絶対パス。null の場合はすべてのファイル。</param>
        /// <param name="encoding">ファイルの内容の文字コード。null の場合は UTF-8。</param>
        /// <returns>差分（unified 形式）の文字列。差分が無い場合は空文字列。</returns>
        public virtual string GetDiffBetween(string fromRevision, string toRevision, string path, Encoding encoding)
        {
            ThrowIfInvalidName(fromRevision, "fromRevision");
            ThrowIfInvalidName(toRevision, "toRevision");
            return ExecuteDiff(new[] { fromRevision, toRevision }, path, encoding);
        }

        /// <summary>
        /// 現在のコミットから順に、コミットの履歴を新しい順に取得します。
        /// </summary>
        /// <param name="maxCount">取得する件数の上限。</param>
        /// <returns>コミットの一覧。まだコミットが無い場合は空の一覧。</returns>
        public virtual IList<GitCommitInfo> GetLog(int maxCount)
        {
            return GetLog(maxCount, null, null);
        }

        /// <summary>
        /// 起点とパスを指定して、コミットの履歴を新しい順に取得します。
        /// </summary>
        /// <param name="maxCount">取得する件数の上限。</param>
        /// <param name="revision">起点のコミット ID・ブランチ名・タグ名や範囲（A..B）。null の場合は現在のコミット。</param>
        /// <param name="path">変更を調べるファイルやフォルダのルートからの相対パスまたは絶対パス。null の場合はすべて。</param>
        /// <returns>コミットの一覧。該当するコミットが無い場合は空の一覧。</returns>
        public virtual IList<GitCommitInfo> GetLog(int maxCount, string revision, string path)
        {
            ThrowIfOutOfRange(maxCount, 1, int.MaxValue, "maxCount");
            if (revision != null)
            {
                ThrowIfInvalidName(revision, "revision");
            }

            if (path != null)
            {
                ThrowIfNullOrEmpty(path, "path");
            }

            if (revision == null && GetHeadCommitId() == null)
            {
                return new List<GitCommitInfo>();
            }

            var arguments = new List<string>
            {
                "log", "-z", "--no-color", "--encoding=UTF-8", "--date=raw", "--format=" + LogFormat,
                "--max-count=" + maxCount.ToString(CultureInfo.InvariantCulture), revision ?? "HEAD", "--"
            };
            return ParseLog(ExecuteTextWithPath(arguments, path, null));
        }

        /// <summary>
        /// ローカル ブランチとリモート追跡ブランチの一覧を取得します。
        /// </summary>
        /// <returns>ブランチの一覧。</returns>
        public virtual IList<GitBranchInfo> GetBranches()
        {
            string output = ExecuteText(
                "for-each-ref",
                "--format=%(refname)%00%(objectname)%00%(upstream)%00%(HEAD)%00%(symref)",
                LocalBranchPrefix,
                RemoteBranchPrefix);

            var branches = new List<GitBranchInfo>();
            foreach (string[] fields in SplitLines(output, 5))
            {
                bool isRemote = fields[0].StartsWith(RemoteBranchPrefix, StringComparison.Ordinal);

                // origin/HEAD は、ほかのブランチを指す別名なので除く
                if (isRemote && fields[4].Length > 0)
                {
                    continue;
                }

                var branch = new GitBranchInfo();
                branch.Name = RemovePrefix(fields[0], isRemote ? RemoteBranchPrefix : LocalBranchPrefix);
                branch.CommitId = fields[1];
                branch.UpstreamName = fields[2].Length == 0
                    ? null
                    : RemovePrefix(RemovePrefix(fields[2], RemoteBranchPrefix), LocalBranchPrefix);
                branch.IsCurrent = fields[3] == "*";
                branch.IsRemote = isRemote;
                branches.Add(branch);
            }

            return branches;
        }

        /// <summary>
        /// タグの一覧を取得します。
        /// </summary>
        /// <returns>タグの一覧。</returns>
        public virtual IList<GitTagInfo> GetTags()
        {
            string output = ExecuteText(
                "for-each-ref",
                "--format=%(refname)%00%(objecttype)%00%(objectname)%00%(*objectname)",
                TagPrefix);

            var tags = new List<GitTagInfo>();
            foreach (string[] fields in SplitLines(output, 4))
            {
                var tag = new GitTagInfo();
                tag.Name = RemovePrefix(fields[0], TagPrefix);
                tag.IsAnnotated = fields[1] == "tag";
                tag.CommitId = tag.IsAnnotated ? fields[3] : fields[2];
                tags.Add(tag);
            }

            return tags;
        }

        /// <summary>
        /// 指定したファイルやフォルダの変更をステージします（git add）。
        /// </summary>
        /// <param name="paths">ルートからの相対パスまたは絶対パス。</param>
        public virtual void Add(params string[] paths)
        {
            ThrowIfNull(paths, "paths");
            if (paths.Length == 0 || paths.Any(string.IsNullOrEmpty))
            {
                throw new ArgumentException("空でないパスを 1 つ以上指定してください。", "paths");
            }

            var arguments = new List<string> { "add", "--" };
            arguments.AddRange(paths);
            Execute(GetRootPath(), arguments.ToArray());
        }

        /// <summary>
        /// 削除と管理対象外のファイルも含めて、リポジトリ全体の変更をステージします（git add --all）。
        /// </summary>
        public virtual void AddAll()
        {
            Execute(GetRootPath(), "add", "--all");
        }

        /// <summary>
        /// ステージされている変更をコミットします。
        /// </summary>
        /// <param name="message">コミット メッセージ。</param>
        /// <returns>作成したコミットの ID。</returns>
        public virtual string Commit(string message)
        {
            ThrowIfNullOrEmpty(message, "message");

            // # で始まる行もメッセージとして残す
            Execute(RepositoryPath, "commit", "--quiet", "--cleanup=whitespace", "--message=" + message);
            return GetHeadCommitId();
        }

        /// <summary>
        /// ブランチやコミットをチェックアウトします。
        /// </summary>
        /// <param name="revision">ブランチ名・タグ名・コミット ID など。</param>
        public virtual void Checkout(string revision)
        {
            ThrowIfInvalidName(revision, "revision");

            // 末尾の -- が無いと、同じ名前のファイルの変更を破棄する指定として解釈されることがある
            Execute(RepositoryPath, "checkout", "--quiet", "--no-overwrite-ignore", revision, "--");
        }

        /// <summary>
        /// 現在のコミットからブランチを作成してチェックアウトします。
        /// </summary>
        /// <param name="branchName">作成するブランチ名。</param>
        public virtual void CheckoutNewBranch(string branchName)
        {
            ThrowIfInvalidBranchName(branchName, "branchName");
            Execute(RepositoryPath, "checkout", "--quiet", "-b", branchName);
        }

        /// <summary>
        /// 既定のリモートから取得します（git fetch）。リモートと通信します。
        /// </summary>
        public virtual void Fetch()
        {
            ExecuteNetwork("fetch");
        }

        /// <summary>
        /// 指定したリモートから取得します（git fetch）。リモートと通信します。
        /// </summary>
        /// <param name="remoteName">登録されているリモート名。</param>
        public virtual void Fetch(string remoteName)
        {
            ThrowIfUnknownRemote(remoteName);
            ExecuteNetwork("fetch", "--", remoteName);
        }

        /// <summary>
        /// 上流ブランチから取得し、早送り（fast-forward）できる場合だけ現在のブランチに取り込みます。リモートと通信します。
        /// </summary>
        public virtual void Pull()
        {
            ExecuteNetwork("pull", "--no-rebase", "--ff-only");
        }

        /// <summary>
        /// 現在のブランチを、上流に設定されている同じ名前のブランチへプッシュします。リモートと通信します。
        /// </summary>
        public virtual void Push()
        {
            string branchName = GetCurrentBranchName();
            if (branchName == null)
            {
                throw new InvalidOperationException("ブランチをチェックアウトしていないため、プッシュできません。");
            }

            string remoteName = ExecuteOptional("config", "--get", "branch." + branchName + ".remote");
            string upstream = ExecuteOptional("config", "--get", "branch." + branchName + ".merge");

            // main を上流にした作業ブランチから main へ直接プッシュしてしまうような、意図しない更新を防ぐ
            if (remoteName == null || remoteName == "." || upstream != LocalBranchPrefix + branchName)
            {
                throw new InvalidOperationException("同じ名前の上流ブランチが設定されていません。リモート名とブランチ名を指定してプッシュしてください。");
            }

            Push(remoteName, branchName, false);
        }

        /// <summary>
        /// ローカル ブランチを、指定したリモートの同じ名前のブランチへプッシュします。リモートと通信します。
        /// </summary>
        /// <param name="remoteName">登録されているリモート名。</param>
        /// <param name="branchName">プッシュするローカル ブランチ名。</param>
        /// <param name="setUpstream">プッシュ先を上流ブランチに設定する場合は true。</param>
        public virtual void Push(string remoteName, string branchName, bool setUpstream)
        {
            ThrowIfInvalidBranchName(branchName, "branchName");
            ThrowIfUnknownRemote(remoteName);

            // 設定（push.default など）に左右されず、このブランチだけをプッシュするため、送り先まで明示する
            string reference = LocalBranchPrefix + branchName;
            var arguments = new List<string> { "push" };
            if (setUpstream)
            {
                arguments.Add("--set-upstream");
            }

            arguments.AddRange(new[] { "--", remoteName, reference + ":" + reference });
            ExecuteNetwork(arguments.ToArray());
        }

        /// <summary>
        /// git を実行し、失敗した場合は例外を投げます。
        /// </summary>
        /// <param name="workingDirectory">作業フォルダのパス。</param>
        /// <param name="arguments">git のサブコマンドと引数。</param>
        /// <returns>実行した結果。</returns>
        protected virtual GitCommandResult Execute(string workingDirectory, params string[] arguments)
        {
            GitCommandResult result = TryExecute(workingDirectory, arguments);
            ThrowIfFailed(result, arguments[0]);
            return result;
        }

        /// <summary>
        /// git を実行し、終了コードが 0 以外でも例外を投げずに結果を返します。
        /// </summary>
        /// <param name="workingDirectory">作業フォルダのパス。</param>
        /// <param name="arguments">git のサブコマンドと引数。</param>
        /// <returns>実行した結果。</returns>
        protected virtual GitCommandResult TryExecute(string workingDirectory, params string[] arguments)
        {
            return RunGit(CreateStartInfo(workingDirectory, arguments), arguments[0]);
        }

        /// <summary>
        /// リモートと通信する git のコマンドを、認証の入力を待たない設定で実行し、失敗した場合は例外を投げます。
        /// </summary>
        /// <param name="arguments">git のサブコマンドと引数。</param>
        /// <returns>実行した結果。</returns>
        protected virtual GitCommandResult ExecuteNetwork(params string[] arguments)
        {
            ProcessStartInfo startInfo = CreateStartInfo(RepositoryPath, arguments);

            // 利用者が ssh のコマンドを指定している場合は、鍵などの指定を変えないようそのまま使う
            if (!startInfo.EnvironmentVariables.ContainsKey("GIT_SSH_COMMAND")
                && !startInfo.EnvironmentVariables.ContainsKey("GIT_SSH")
                && ExecuteOptional("config", "--get", "core.sshCommand") == null)
            {
                startInfo.EnvironmentVariables["GIT_SSH_COMMAND"] = "ssh -oBatchMode=yes";
            }

            GitCommandResult result = RunGit(startInfo, arguments[0]);
            ThrowIfFailed(result, arguments[0]);
            return result;
        }

        /// <summary>
        /// git を実行するための起動情報を作ります。
        /// </summary>
        /// <param name="workingDirectory">作業フォルダのパス。</param>
        /// <param name="arguments">git のサブコマンドと引数。</param>
        /// <returns>git の起動情報。</returns>
        protected virtual ProcessStartInfo CreateStartInfo(string workingDirectory, params string[] arguments)
        {
            ThrowIfNullOrEmpty(workingDirectory, "workingDirectory");
            ThrowIfNull(arguments, "arguments");
            if (arguments.Length == 0)
            {
                throw new ArgumentException("引数を 1 つ以上指定してください。", "arguments");
            }

            string fileName = gitPath ?? FindGitPath();
            if (fileName == null || !File.Exists(fileName))
            {
                throw new FileNotFoundException("git.exe が見つかりません。Git for Windows をインストールするか、git.exe のパスを指定してください。");
            }

            if (!Directory.Exists(workingDirectory))
            {
                throw new DirectoryNotFoundException("リポジトリのフォルダが見つかりません。");
            }

            // 利用者の設定で、出力の形式が変わる・外部のコマンドや入力画面が起動する・処理が残り続けることを防ぐ
            var allArguments = new List<string>
            {
                "--no-pager", "--literal-pathspecs",
                "-c", "core.quotePath=false",
                "-c", "core.fsmonitor=false",
                "-c", "core.askPass=",
                "-c", "credential.interactive=false",
                "-c", "i18n.commitEncoding=UTF-8",
                "-c", "log.showSignature=false",
                "-c", "diff.relative=false",
                "-c", "gc.auto=0",
                "-c", "maintenance.auto=false"
            };
            allArguments.AddRange(arguments);

            var startInfo = new ProcessStartInfo(fileName, JoinArguments(allArguments));
            startInfo.WorkingDirectory = workingDirectory;
            startInfo.CreateNoWindow = true;
            startInfo.UseShellExecute = false;
            startInfo.RedirectStandardInput = true;
            startInfo.RedirectStandardOutput = true;
            startInfo.RedirectStandardError = true;

            foreach (string name in RemovedEnvironmentVariables)
            {
                startInfo.EnvironmentVariables.Remove(name);
            }

            startInfo.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
            startInfo.EnvironmentVariables["GCM_INTERACTIVE"] = "never";

            // 状態の取得だけのときに、同時に実行されているほかの git の操作をロックで妨げない
            startInfo.EnvironmentVariables["GIT_OPTIONAL_LOCKS"] = "0";
            return startInfo;
        }

        /// <summary>
        /// 引数を、空白や引用符を含む場合も 1 つずつ正しく渡るように引用符で囲んで連結します。
        /// </summary>
        /// <param name="arguments">連結する引数。</param>
        /// <returns>コマンド ライン引数の文字列。</returns>
        protected static string JoinArguments(IEnumerable<string> arguments)
        {
            ThrowIfNull(arguments, "arguments");

            var builder = new StringBuilder();
            foreach (string argument in arguments)
            {
                // NUL があると、そこから後ろの引数（-- など）が無視される
                if (argument == null || argument.IndexOf('\0') >= 0)
                {
                    throw new ArgumentException("null や NUL 文字を含む引数は指定できません。", "arguments");
                }

                if (builder.Length > 0)
                {
                    builder.Append(' ');
                }

                builder.Append('"');
                int backslashCount = 0;
                foreach (char c in argument)
                {
                    if (c == '"')
                    {
                        // 引用符の直前の \ は 2 重にし、引用符自体も \ でエスケープする
                        builder.Append('\\', backslashCount + 1);
                    }

                    backslashCount = c == '\\' ? backslashCount + 1 : 0;
                    builder.Append(c);
                }

                // 末尾の \ が閉じの引用符をエスケープしないようにする
                builder.Append('\\', backslashCount).Append('"');
            }

            return builder.ToString();
        }

        /// <summary>
        /// git status --porcelain -z の出力を解析します。
        /// </summary>
        /// <param name="output">git の出力。</param>
        /// <returns>変更されたファイルの一覧。</returns>
        protected static IList<GitStatusEntry> ParseStatus(string output)
        {
            ThrowIfNull(output, "output");

            var entries = new List<GitStatusEntry>();
            string[] items = output.Split('\0');
            for (int i = 0; i < items.Length; i++)
            {
                string item = items[i];
                if (item.Length < 4)
                {
                    continue;
                }

                var entry = new GitStatusEntry();
                entry.IndexStatus = ParseChangeKind(item[0]);
                entry.WorkTreeStatus = ParseChangeKind(item[1]);
                entry.IsConflicted = IsConflict(item.Substring(0, 2));
                entry.Path = item.Substring(3);

                // 名前の変更とコピーの場合は、次の項目に元のパスが入る
                if ("RC".IndexOf(item[0]) >= 0 || "RC".IndexOf(item[1]) >= 0)
                {
                    i++;
                    entry.OriginalPath = i < items.Length ? items[i] : null;
                }

                entries.Add(entry);
            }

            return entries;
        }

        /// <summary>
        /// 差分を取得します。
        /// </summary>
        private string ExecuteDiff(IEnumerable<string> targets, string path, Encoding encoding)
        {
            if (path != null)
            {
                ThrowIfNullOrEmpty(path, "path");
            }

            // 設定された外部のコマンドを実行せず、設定に左右されない形式で出力する
            var arguments = new List<string>
            {
                "diff", "--no-ext-diff", "--no-textconv", "--no-color", "--src-prefix=a/", "--dst-prefix=b/"
            };
            arguments.AddRange(targets);
            arguments.Add("--");
            return ExecuteTextWithPath(arguments, path, encoding);
        }

        /// <summary>
        /// git を実行し、標準出力を文字列で返します。
        /// </summary>
        private string ExecuteText(params string[] arguments)
        {
            return Utf8.GetString(Execute(RepositoryPath, arguments).StandardOutput);
        }

        /// <summary>
        /// -- で終わる引数に、ルートを基準にしたパスを付けて実行し、標準出力を文字列で返します。
        /// </summary>
        private string ExecuteTextWithPath(List<string> arguments, string path, Encoding encoding)
        {
            string workingDirectory = RepositoryPath;
            if (path != null)
            {
                arguments.Add(path);
                workingDirectory = GetRootPath();
            }

            return (encoding ?? Utf8).GetString(Execute(workingDirectory, arguments.ToArray()).StandardOutput);
        }

        /// <summary>
        /// 値が無いときに終了コード 1 を返すコマンドを実行し、末尾の改行を除いた出力（値が無い場合は null）を返します。
        /// </summary>
        private string ExecuteOptional(params string[] arguments)
        {
            GitCommandResult result = TryExecute(RepositoryPath, arguments);
            if (result.ExitCode == 1)
            {
                return null;
            }

            ThrowIfFailed(result, arguments[0]);
            return Utf8.GetString(result.StandardOutput).TrimEnd('\r', '\n');
        }

        /// <summary>
        /// 登録されているリモート名の一覧を返します。
        /// </summary>
        private string[] GetRemoteNames()
        {
            return ExecuteText("remote").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        }

        /// <summary>
        /// 認証情報を除いたリモートの URL を返します（URL が設定されていない場合は null）。
        /// </summary>
        private string GetRemoteUrl(params string[] arguments)
        {
            GitCommandResult result = TryExecute(RepositoryPath, new[] { "remote", "get-url" }.Concat(arguments).ToArray());
            return result.ExitCode == 0
                ? RemoveCredentials(Utf8.GetString(result.StandardOutput).TrimEnd('\r', '\n'))
                : null;
        }

        /// <summary>
        /// 登録されていないリモート名の場合に例外を投げます。
        /// </summary>
        private void ThrowIfUnknownRemote(string remoteName)
        {
            ThrowIfInvalidName(remoteName, "remoteName");

            // git は URL やパスも受け付けるため、登録していない相手と通信しないように確認する
            if (!GetRemoteNames().Contains(remoteName))
            {
                throw new ArgumentException("登録されていないリモートです。", "remoteName");
            }
        }

        /// <summary>
        /// 起動情報で git を実行し、終了まで待って結果を返します（タイムアウトした場合は例外）。
        /// </summary>
        private GitCommandResult RunGit(ProcessStartInfo startInfo, string commandName)
        {
            // ジョブに入れておくと、git が起動した子孫のプロセス（ssh など）もまとめて終了できる
            using (SafeFileHandle job = NativeMethods.CreateJobObject(IntPtr.Zero, null))
            using (var process = new Process())
            {
                int timeout = TimeoutMilliseconds;
                process.StartInfo = startInfo;
                var stopwatch = Stopwatch.StartNew();
                process.Start();
                bool assigned = NativeMethods.AssignProcessToJobObject(job, process.Handle);

                // 片方の出力が一杯になって止まらないよう、標準出力と標準エラーを別々のスレッドで同時に読む
                var output = new OutputReader(process.StandardOutput.BaseStream);
                var error = new OutputReader(process.StandardError.BaseStream);

                // 入力を待つコマンドが止まったままにならないよう、すぐに入力の終わりを知らせる
                process.StandardInput.Close();

                if (!WaitForCompletion(process, output, error, stopwatch, timeout))
                {
                    KillProcessTree(process, job, assigned);
                    WaitForCompletion(process, output, error, Stopwatch.StartNew(), KillWaitMilliseconds);
                    throw new GitException(commandName, null, RemoveCredentials(Utf8.GetString(error.GetBytes())));
                }

                var result = new GitCommandResult();
                result.ExitCode = process.ExitCode;
                result.StandardOutput = output.GetBytes();
                result.StandardError = RemoveCredentials(Utf8.GetString(error.GetBytes()));
                return result;
            }
        }

        /// <summary>
        /// プロセスが終了し、出力をすべて読み終わるまで待ちます。
        /// </summary>
        private static bool WaitForCompletion(Process process, OutputReader output, OutputReader error, Stopwatch stopwatch, int timeoutMilliseconds)
        {
            return process.WaitForExit(GetRemaining(stopwatch, timeoutMilliseconds))
                && output.Wait(GetRemaining(stopwatch, timeoutMilliseconds))
                && error.Wait(GetRemaining(stopwatch, timeoutMilliseconds));
        }

        /// <summary>
        /// タイムアウトまでの残り時間（ミリ秒）を返します。
        /// </summary>
        private static int GetRemaining(Stopwatch stopwatch, int timeoutMilliseconds)
        {
            return timeoutMilliseconds == Timeout.Infinite
                ? Timeout.Infinite
                : (int)Math.Max(0, timeoutMilliseconds - stopwatch.ElapsedMilliseconds);
        }

        /// <summary>
        /// プロセスと、その子孫のプロセスを強制終了します。
        /// </summary>
        private static void KillProcessTree(Process process, SafeFileHandle job, bool assigned)
        {
            if (assigned)
            {
                NativeMethods.TerminateJobObject(job, 1);
                return;
            }

            // ジョブの入れ子ができない環境（Windows 7 など）では、taskkill で親子関係をたどって終了する
            try
            {
                var startInfo = new ProcessStartInfo(
                    Path.Combine(Environment.SystemDirectory, "taskkill.exe"),
                    "/T /F /PID " + process.Id.ToString(CultureInfo.InvariantCulture));
                startInfo.UseShellExecute = false;
                startInfo.CreateNoWindow = true;
                using (Process killer = Process.Start(startInfo))
                {
                    killer.WaitForExit(KillWaitMilliseconds);
                }

                process.Kill();
            }
            catch (InvalidOperationException)
            {
                // 既に終了している
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // 終了できない場合も、タイムアウトの例外は投げる
            }
        }

        /// <summary>
        /// git log の出力を解析します。
        /// </summary>
        private static IList<GitCommitInfo> ParseLog(string output)
        {
            var commits = new List<GitCommitInfo>();
            string[] fields = output.Split('\0');
            for (int i = 0; i + LogFieldCount <= fields.Length; i += LogFieldCount)
            {
                var commit = new GitCommitInfo();
                commit.CommitId = fields[i];
                commit.ParentIds = fields[i + 1].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                commit.AuthorName = fields[i + 2];
                commit.AuthorEmail = fields[i + 3];
                commit.AuthorDate = ParseRawDate(fields[i + 4]);
                commit.CommitterName = fields[i + 5];
                commit.CommitterEmail = fields[i + 6];
                commit.CommitDate = ParseRawDate(fields[i + 7]);
                commit.Subject = fields[i + 8];
                commit.Message = fields[i + 9].TrimEnd('\r', '\n');
                commits.Add(commit);
            }

            return commits;
        }

        /// <summary>
        /// 「Unix 時間 時差」（1700000000 +0900）の形式の日時を解析します。
        /// </summary>
        private static DateTimeOffset ParseRawDate(string value)
        {
            string[] parts = value.Split(' ');
            long seconds;
            long.TryParse(parts[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out seconds);
            var epoch = new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero);

            // 壊れたコミットの日時で一覧全体が取得できなくならないよう、表せない値は範囲内に収める
            seconds = Math.Max(-62000000000L, Math.Min(seconds, 253000000000L));
            DateTimeOffset date = epoch.AddSeconds(seconds);

            int zone;
            if (parts.Length < 2 || !int.TryParse(parts[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out zone))
            {
                return date;
            }

            var offset = new TimeSpan(zone / 100, zone % 100, 0);
            return offset.Duration() <= TimeSpan.FromHours(14) ? date.ToOffset(offset) : date;
        }

        /// <summary>
        /// 出力を行ごとに、NUL 区切りの項目に分けます。
        /// </summary>
        private static IEnumerable<string[]> SplitLines(string output, int fieldCount)
        {
            return output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Split('\0'))
                .Where(fields => fields.Length == fieldCount);
        }

        /// <summary>
        /// 先頭の文字列を取り除きます（一致しない場合はそのまま返します）。
        /// </summary>
        private static string RemovePrefix(string value, string prefix)
        {
            return value.StartsWith(prefix, StringComparison.Ordinal) ? value.Substring(prefix.Length) : value;
        }

        /// <summary>
        /// git status の記号を変更の種類に変換します。
        /// </summary>
        private static GitChangeKind ParseChangeKind(char code)
        {
            switch (code)
            {
                case ' ':
                    return GitChangeKind.None;
                case 'M':
                    return GitChangeKind.Modified;
                case 'T':
                    return GitChangeKind.TypeChanged;
                case 'A':
                    return GitChangeKind.Added;
                case 'D':
                    return GitChangeKind.Deleted;
                case 'R':
                    return GitChangeKind.Renamed;
                case 'C':
                    return GitChangeKind.Copied;
                case 'U':
                    return GitChangeKind.Unmerged;
                case '?':
                    return GitChangeKind.Untracked;
                default:
                    return GitChangeKind.Unknown;
            }
        }

        /// <summary>
        /// git status の 2 文字の記号が、マージの競合を表すかどうかを返します。
        /// </summary>
        private static bool IsConflict(string code)
        {
            return code.IndexOf('U') >= 0 || code == "AA" || code == "DD";
        }

        /// <summary>
        /// 失敗した結果の場合に <see cref="GitException"/> を投げます。
        /// </summary>
        private static void ThrowIfFailed(GitCommandResult result, string commandName)
        {
            if (result.ExitCode != 0)
            {
                throw new GitException(commandName, result.ExitCode, result.StandardError);
            }
        }

        /// <summary>
        /// 名前が空の場合や、git のオプションとして解釈される場合に例外を投げます。
        /// </summary>
        private static void ThrowIfInvalidName(string value, string paramName)
        {
            ThrowIfNullOrEmpty(value, paramName);
            if (value[0] == '-' || value.Any(char.IsControl))
            {
                throw new ArgumentException("- で始まる名前や、制御文字を含む名前は指定できません。", paramName);
            }
        }

        /// <summary>
        /// ブランチ名として使えない場合に例外を投げます。
        /// </summary>
        private static void ThrowIfInvalidBranchName(string value, string paramName)
        {
            ThrowIfInvalidName(value, paramName);

            // : や * を許すと、プッシュ先の指定が変わり、別のブランチやすべてのブランチを更新してしまう
            if (value.IndexOfAny(new[] { ' ', ':', '*', '?', '[', '\\', '^', '~' }) >= 0)
            {
                throw new ArgumentException("ブランチ名に使えない文字が含まれています。", paramName);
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

        /// <summary>
        /// 整数が範囲外の場合に <see cref="ArgumentOutOfRangeException"/> を投げます。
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
        /// 出力を専用のスレッドで最後まで読み取ります。
        /// </summary>
        private class OutputReader
        {
            private readonly Stream stream;
            private readonly MemoryStream bytes = new MemoryStream();
            private readonly Thread thread;
            private ExceptionDispatchInfo error;

            public OutputReader(Stream stream)
            {
                this.stream = stream;
                thread = new Thread(Read);
                thread.IsBackground = true;
                thread.Start();
            }

            public bool Wait(int timeoutMilliseconds)
            {
                return thread.Join(timeoutMilliseconds);
            }

            public byte[] GetBytes()
            {
                // 強制終了できないプロセスが出力を開いたままの場合は、まだ読み取り中のことがある
                lock (bytes)
                {
                    if (error != null)
                    {
                        error.Throw();
                    }

                    return bytes.ToArray();
                }
            }

            private void Read()
            {
                try
                {
                    using (stream)
                    {
                        var buffer = new byte[4096];
                        int count;
                        while ((count = stream.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            lock (bytes)
                            {
                                bytes.Write(buffer, 0, count);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    // このスレッドで例外を投げるとアプリが終了するため、呼び出し元のスレッドで投げ直す
                    lock (bytes)
                    {
                        error = ExceptionDispatchInfo.Capture(ex);
                    }
                }
            }
        }

        /// <summary>
        /// Win32 API の宣言です。
        /// </summary>
        private class NativeMethods
        {
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            public static extern SafeFileHandle CreateJobObject(IntPtr lpJobAttributes, string lpName);

            [DllImport("kernel32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool AssignProcessToJobObject(SafeFileHandle hJob, IntPtr hProcess);

            [DllImport("kernel32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool TerminateJobObject(SafeFileHandle hJob, int uExitCode);
        }
    }

    /// <summary>
    /// <see cref="GitUtility"/> で差分を取得するときに比較する対象を表します。
    /// </summary>
    public enum GitDiffTarget
    {
        /// <summary>まだステージしていない変更（ステージと作業ツリーの差分）。</summary>
        WorkingTree,

        /// <summary>ステージした変更（HEAD とステージの差分）。</summary>
        Staged,

        /// <summary>コミットしていないすべての変更（HEAD と作業ツリーの差分）。</summary>
        Head
    }

    /// <summary>
    /// ファイルの変更の種類を表します。
    /// </summary>
    public enum GitChangeKind
    {
        /// <summary>変更なし。</summary>
        None,

        /// <summary>内容の変更。</summary>
        Modified,

        /// <summary>ファイルの種類の変更（通常のファイルとシンボリック リンクなど）。</summary>
        TypeChanged,

        /// <summary>追加。</summary>
        Added,

        /// <summary>削除。</summary>
        Deleted,

        /// <summary>名前の変更。</summary>
        Renamed,

        /// <summary>コピー。</summary>
        Copied,

        /// <summary>マージの競合が未解決。</summary>
        Unmerged,

        /// <summary>管理対象外のファイル。</summary>
        Untracked,

        /// <summary>上記以外。</summary>
        Unknown
    }

    /// <summary>
    /// リポジトリの情報を表します。
    /// </summary>
    public class GitRepositoryInfo
    {
        /// <summary>
        /// 作業ツリーのルート フォルダの絶対パスを取得または設定します。
        /// </summary>
        public virtual string RootPath { get; set; }

        /// <summary>
        /// 現在のブランチ名（detached HEAD の場合は null）を取得または設定します。
        /// </summary>
        public virtual string BranchName { get; set; }

        /// <summary>
        /// HEAD のコミット ID（まだコミットが無い場合は null）を取得または設定します。
        /// </summary>
        public virtual string HeadCommitId { get; set; }

        /// <summary>
        /// リモートの一覧を取得または設定します。
        /// </summary>
        public virtual IList<GitRemoteInfo> Remotes { get; set; }
    }

    /// <summary>
    /// リモートの情報を表します。
    /// </summary>
    public class GitRemoteInfo
    {
        /// <summary>
        /// リモート名を取得または設定します。
        /// </summary>
        public virtual string Name { get; set; }

        /// <summary>
        /// 取得に使う URL（認証情報を除いたもの）を取得または設定します。
        /// </summary>
        public virtual string FetchUrl { get; set; }

        /// <summary>
        /// プッシュに使う URL（認証情報を除いたもの）を取得または設定します。
        /// </summary>
        public virtual string PushUrl { get; set; }
    }

    /// <summary>
    /// 変更されたファイルの状態を表します。
    /// </summary>
    public class GitStatusEntry
    {
        /// <summary>
        /// ルートからの相対パス（/ 区切り）を取得または設定します。
        /// </summary>
        public virtual string Path { get; set; }

        /// <summary>
        /// 名前の変更・コピーの元のパス（それ以外は null）を取得または設定します。
        /// </summary>
        public virtual string OriginalPath { get; set; }

        /// <summary>
        /// ステージした変更の種類を取得または設定します。
        /// </summary>
        public virtual GitChangeKind IndexStatus { get; set; }

        /// <summary>
        /// まだステージしていない変更の種類を取得または設定します。
        /// </summary>
        public virtual GitChangeKind WorkTreeStatus { get; set; }

        /// <summary>
        /// マージの競合が未解決かどうかを取得または設定します。
        /// </summary>
        public virtual bool IsConflicted { get; set; }
    }

    /// <summary>
    /// コミットの情報を表します。
    /// </summary>
    public class GitCommitInfo
    {
        /// <summary>
        /// コミット ID を取得または設定します。
        /// </summary>
        public virtual string CommitId { get; set; }

        /// <summary>
        /// 親のコミット ID の一覧を取得または設定します。
        /// </summary>
        public virtual IList<string> ParentIds { get; set; }

        /// <summary>
        /// 作成者の名前を取得または設定します。
        /// </summary>
        public virtual string AuthorName { get; set; }

        /// <summary>
        /// 作成者のメール アドレスを取得または設定します。
        /// </summary>
        public virtual string AuthorEmail { get; set; }

        /// <summary>
        /// 作成日時を取得または設定します。
        /// </summary>
        public virtual DateTimeOffset AuthorDate { get; set; }

        /// <summary>
        /// コミッターの名前を取得または設定します。
        /// </summary>
        public virtual string CommitterName { get; set; }

        /// <summary>
        /// コミッターのメール アドレスを取得または設定します。
        /// </summary>
        public virtual string CommitterEmail { get; set; }

        /// <summary>
        /// コミット日時を取得または設定します。
        /// </summary>
        public virtual DateTimeOffset CommitDate { get; set; }

        /// <summary>
        /// メッセージの件名を取得または設定します。
        /// </summary>
        public virtual string Subject { get; set; }

        /// <summary>
        /// 件名を含むメッセージ全体（末尾の改行は除く）を取得または設定します。
        /// </summary>
        public virtual string Message { get; set; }
    }

    /// <summary>
    /// ブランチの情報を表します。
    /// </summary>
    public class GitBranchInfo
    {
        /// <summary>
        /// ブランチ名（リモート追跡ブランチは origin/main の形）を取得または設定します。
        /// </summary>
        public virtual string Name { get; set; }

        /// <summary>
        /// ブランチの先頭のコミット ID を取得または設定します。
        /// </summary>
        public virtual string CommitId { get; set; }

        /// <summary>
        /// 上流ブランチの名前（設定されていない場合は null）を取得または設定します。
        /// </summary>
        public virtual string UpstreamName { get; set; }

        /// <summary>
        /// 現在のブランチかどうかを取得または設定します。
        /// </summary>
        public virtual bool IsCurrent { get; set; }

        /// <summary>
        /// リモート追跡ブランチかどうかを取得または設定します。
        /// </summary>
        public virtual bool IsRemote { get; set; }
    }

    /// <summary>
    /// タグの情報を表します。
    /// </summary>
    public class GitTagInfo
    {
        /// <summary>
        /// タグ名を取得または設定します。
        /// </summary>
        public virtual string Name { get; set; }

        /// <summary>
        /// タグが指すコミットの ID を取得または設定します。
        /// </summary>
        public virtual string CommitId { get; set; }

        /// <summary>
        /// 注釈付きのタグかどうかを取得または設定します。
        /// </summary>
        public virtual bool IsAnnotated { get; set; }
    }

    /// <summary>
    /// 派生クラスから git を実行した結果を表します。
    /// </summary>
    public class GitCommandResult
    {
        /// <summary>
        /// 終了コードを取得または設定します。
        /// </summary>
        public virtual int ExitCode { get; set; }

        /// <summary>
        /// 標準出力の内容を取得または設定します。
        /// </summary>
        public virtual byte[] StandardOutput { get; set; }

        /// <summary>
        /// 標準エラーの文字列（URL の認証情報を除いたもの）を取得または設定します。
        /// </summary>
        public virtual string StandardError { get; set; }
    }

    /// <summary>
    /// git のコマンドが失敗したか、タイムアウトしたことを表す例外です。
    /// </summary>
    public class GitException : Exception
    {
        private readonly string commandName;
        private readonly int? exitCode;
        private readonly string standardError;

        /// <summary>
        /// 失敗したコマンドの情報を指定して、例外を作ります。
        /// </summary>
        /// <param name="commandName">git のサブコマンド名。</param>
        /// <param name="exitCode">終了コード。タイムアウトした場合は null。</param>
        /// <param name="standardError">標準エラーの文字列。</param>
        public GitException(string commandName, int? exitCode, string standardError)
            : base(CreateMessage(commandName, exitCode))
        {
            this.commandName = commandName;
            this.exitCode = exitCode;
            this.standardError = standardError;
        }

        /// <summary>
        /// 失敗した git のサブコマンド名を取得します。
        /// </summary>
        public virtual string CommandName
        {
            get { return commandName; }
        }

        /// <summary>
        /// 終了コード（タイムアウトした場合は null）を取得します。
        /// </summary>
        public virtual int? ExitCode
        {
            get { return exitCode; }
        }

        /// <summary>
        /// タイムアウトして強制終了したかどうかを取得します。
        /// </summary>
        public virtual bool TimedOut
        {
            get { return !ExitCode.HasValue; }
        }

        /// <summary>
        /// git の標準エラーの文字列（URL の認証情報を除いたもの）を取得します。
        /// </summary>
        public virtual string StandardError
        {
            get { return standardError; }
        }

        /// <summary>
        /// ファイル名や URL を含まない例外メッセージを作ります。
        /// </summary>
        private static string CreateMessage(string commandName, int? exitCode)
        {
            return exitCode.HasValue
                ? string.Format("git {0} に失敗しました（終了コード {1}）。詳細は StandardError を確認してください。", commandName, exitCode)
                : string.Format("git {0} がタイムアウトしました。", commandName);
        }
    }
}
