using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace CommonUtil.Tests
{
    /// <summary>
    /// 一時フォルダに作ったダミーのリポジトリと、ローカルの bare リポジトリをリモートにして確認する（ネットワークと利用者の git の設定は使わない）。
    /// </summary>
    public class GitUtilityTests
    {
        private string workDirectory;
        private string repositoryPath;
        private TestGit git;

        [SetUp]
        public void SetUp()
        {
            workDirectory = Path.Combine(Path.GetTempPath(), "CommonUtil.Tests." + Guid.NewGuid().ToString("N"));
            repositoryPath = Path.Combine(workDirectory, "作業 repo");
            Directory.CreateDirectory(repositoryPath);
            File.WriteAllText(
                Path.Combine(workDirectory, "gitconfig"),
                "[user]\n\tname = テスト 太郎\n\temail = taro@example.invalid\n[safe]\n\tdirectory = *\n[core]\n\tautocrlf = false\n");
            git = CreateRepository(repositoryPath);
        }

        [TearDown]
        public void TearDown()
        {
            // .git の中のファイルは読み取り専用なので、属性を外してから削除する
            foreach (string file in Directory.GetFiles(workDirectory, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(workDirectory, true);
        }

        [Test]
        public void Classes_AreInheritable()
        {
            foreach (Type type in new[]
            {
                typeof(GitUtility), typeof(GitRepositoryInfo), typeof(GitRemoteInfo), typeof(GitStatusEntry), typeof(GitCommitInfo),
                typeof(GitBranchInfo), typeof(GitTagInfo), typeof(GitCommandResult), typeof(GitException)
            })
            {
                Assert.IsInheritable(type);
            }
        }

        [Test]
        public void Constructor_InvalidArguments_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new GitUtility(null));
            Assert.Throws<ArgumentException>(() => new GitUtility(string.Empty));
            Assert.Throws<ArgumentException>(() => new GitUtility(repositoryPath, string.Empty));
            Assert.Throws<ArgumentException>(() => new GitUtility(repositoryPath, @"C:\Tools\git.cmd"));
            Assert.Throws<ArgumentException>(() => new GitUtility(repositoryPath, @"C:\Tools\git.BAT"));
        }

        [Test]
        public void TimeoutMilliseconds_ChecksRange()
        {
            Assert.AreEqual(300000, git.TimeoutMilliseconds);
            git.TimeoutMilliseconds = -1;
            Assert.AreEqual(-1, git.TimeoutMilliseconds);
            Assert.Throws<ArgumentOutOfRangeException>(() => git.TimeoutMilliseconds = -2);
        }

        [Test]
        public void FindGitPath_IgnoresRelativePathEntries()
        {
            string found = GitUtility.FindGitPath();
            Assert.IsTrue(File.Exists(found));

            File.WriteAllText(Path.Combine(workDirectory, "git.exe"), string.Empty);
            string originalPath = Environment.GetEnvironmentVariable("PATH");
            string originalDirectory = Directory.GetCurrentDirectory();
            Directory.SetCurrentDirectory(workDirectory);
            try
            {
                Environment.SetEnvironmentVariable("PATH", ".;;\"" + Path.GetDirectoryName(found) + "\"");
                Assert.AreEqual(found, GitUtility.FindGitPath());
                Environment.SetEnvironmentVariable("PATH", workDirectory);
                Assert.AreEqual(Path.Combine(workDirectory, "git.exe"), GitUtility.FindGitPath());
            }
            finally
            {
                Environment.SetEnvironmentVariable("PATH", originalPath);
                Directory.SetCurrentDirectory(originalDirectory);
            }
        }

        [Test]
        public void GitNotFound_Throws()
        {
            var target = new GitUtility(repositoryPath, Path.Combine(workDirectory, "missing.exe"));
            Assert.Throws<FileNotFoundException>(() => target.GetStatus());
        }

        [Test]
        public void RepositoryNotFound_Throws()
        {
            string missing = Path.Combine(workDirectory, "missing");
            Assert.IsFalse(CreateGit(missing).IsRepository());
            Assert.Throws<DirectoryNotFoundException>(() => CreateGit(missing).GetStatus());
        }

        [Test]
        public void IsRepository_ReturnsWhetherInsideRepository()
        {
            string sub = Path.Combine(repositoryPath, "sub");
            string outside = Path.Combine(workDirectory, "outside");
            Directory.CreateDirectory(sub);
            Directory.CreateDirectory(outside);
            Assert.IsTrue(git.IsRepository());
            Assert.IsTrue(CreateGit(sub).IsRepository());
            Assert.IsFalse(CreateGit(outside).IsRepository());

            GitException ex = Assert.Throws<GitException>(() => CreateGit(outside).GetRepositoryInfo());
            Assert.AreEqual("rev-parse", ex.CommandName);
            Assert.AreEqual(128, ex.ExitCode);
            Assert.IsFalse(ex.TimedOut);
            Assert.IsTrue(ex.StandardError.Length > 0);
        }

        [Test]
        public void EmptyRepository_ReturnsNullAndEmpty()
        {
            GitRepositoryInfo info = git.GetRepositoryInfo();
            Assert.AreEqual("main", info.BranchName);
            Assert.AreEqual(null, info.HeadCommitId);
            Assert.IsEmpty(info.Remotes);
            Assert.IsEmpty(git.GetLog(10));
            Assert.IsEmpty(git.GetBranches());
            Assert.IsEmpty(git.GetTags());
            Assert.IsEmpty(git.GetStatus());
            Assert.IsFalse(git.HasUncommittedChanges());
        }

        [Test]
        public void GetRepositoryInfo_FromSubfolder_ReturnsRootBranchAndHead()
        {
            string id = CommitFile("sub/a.txt", "a\n", "追加");
            GitRepositoryInfo info = CreateGit(Path.Combine(repositoryPath, "sub")).GetRepositoryInfo();

            // 一時フォルダのパスは短い名前（8.3 形式）のことがあるので、末尾と中身で確認する
            Assert.AreEqual("作業 repo", Path.GetFileName(info.RootPath));
            Assert.IsTrue(File.Exists(Path.Combine(info.RootPath, "sub", "a.txt")));
            Assert.IsTrue(Path.IsPathRooted(info.RootPath));
            Assert.AreEqual("main", info.BranchName);
            Assert.AreEqual(id, info.HeadCommitId);
            Assert.AreEqual(40, id.Length);
        }

        [Test]
        public void GetCurrentBranchName_DetachedHead_ReturnsNull()
        {
            string id = CommitFile("a.txt", "a\n", "1");
            git.Checkout(id);
            Assert.AreEqual(null, git.GetCurrentBranchName());
            Assert.Throws<InvalidOperationException>(() => git.Push());
        }

        [Test]
        public void GetRemotes_RemovesCredentials()
        {
            git.Run("remote", "add", "origin", "https://user:dummy-secret@example.invalid/a.git");
            git.Run("remote", "set-url", "--push", "origin", "https://dummy-token@example.invalid/b.git");
            IList<GitRemoteInfo> remotes = git.GetRemotes();
            Assert.AreEqual(1, remotes.Count);
            Assert.AreEqual("origin", remotes[0].Name);
            Assert.AreEqual("https://example.invalid/a.git", remotes[0].FetchUrl);
            Assert.AreEqual("https://example.invalid/b.git", remotes[0].PushUrl);
        }

        [TestCase(null, null)]
        [TestCase("", "")]
        [TestCase("https://example.invalid/a.git", "https://example.invalid/a.git")]
        [TestCase("https://example.invalid/a@b.git", "https://example.invalid/a@b.git")]
        [TestCase("fatal: 'https://u:p@s@example.invalid/a' and http://t@example.invalid", "fatal: 'https://example.invalid/a' and http://example.invalid")]
        [TestCase("ssh://git:p@example.invalid/a.git", "ssh://git@example.invalid/a.git")]
        [TestCase("git@example.invalid:a.git", "git@example.invalid:a.git")]
        public void RemoveCredentials_RemovesUserInfo(string text, string expected)
        {
            Assert.AreEqual(expected, GitUtility.RemoveCredentials(text));
        }

        [Test]
        public void GetStatus_ReturnsKindsAndJapanesePaths()
        {
            Write("変更.txt", "a\n");
            Write("削除.txt", "b\n");
            Write("元 の名前.txt", "1\n2\n3\n4\n5\n");
            git.AddAll();
            git.Commit("1");

            Write("変更.txt", "aa\n");
            File.Delete(FullPath("削除.txt"));
            File.Move(FullPath("元 の名前.txt"), FullPath("新しい名前.txt"));
            git.Add("元 の名前.txt", "新しい名前.txt", "削除.txt");
            Write("フォルダ/新規.txt", "c\n");

            Dictionary<string, GitStatusEntry> entries = git.GetStatus().ToDictionary(entry => entry.Path);
            Assert.AreEqual(4, entries.Count);
            AssertStatus(entries["変更.txt"], GitChangeKind.None, GitChangeKind.Modified, null);
            AssertStatus(entries["削除.txt"], GitChangeKind.Deleted, GitChangeKind.None, null);
            AssertStatus(entries["新しい名前.txt"], GitChangeKind.Renamed, GitChangeKind.None, "元 の名前.txt");
            AssertStatus(entries["フォルダ/新規.txt"], GitChangeKind.Untracked, GitChangeKind.Untracked, null);
            Assert.IsTrue(git.HasUncommittedChanges());
        }

        [Test]
        public void GetStatus_Conflict_IsConflicted()
        {
            CommitFile("a.txt", "base\n", "1");
            git.CheckoutNewBranch("other");
            CommitFile("a.txt", "other\n", "2");
            git.Checkout("main");
            CommitFile("a.txt", "main\n", "3");
            Assert.AreEqual(1, git.TryRun("merge", "other").ExitCode);

            GitStatusEntry entry = git.GetStatus().Single();
            AssertStatus(entry, GitChangeKind.Unmerged, GitChangeKind.Unmerged, null, true);
        }

        [Test]
        public void ParseStatus_ParsesCodes()
        {
            IList<GitStatusEntry> entries = TestGit.CallParseStatus("AA a\0DD b\0T  c\0 C new\0old\0X  d\0");
            Assert.SequenceEqual(new[] { "a", "b", "c", "new", "d" }, entries.Select(entry => entry.Path));
            AssertStatus(entries[0], GitChangeKind.Added, GitChangeKind.Added, null, true);
            AssertStatus(entries[1], GitChangeKind.Deleted, GitChangeKind.Deleted, null, true);
            AssertStatus(entries[2], GitChangeKind.TypeChanged, GitChangeKind.None, null);
            AssertStatus(entries[3], GitChangeKind.None, GitChangeKind.Copied, "old");
            AssertStatus(entries[4], GitChangeKind.Unknown, GitChangeKind.None, null);
        }

        [Test]
        public void GetDiff_ReturnsDiffOfTarget()
        {
            CommitFile("日本語.txt", "いち\n", "1");
            CommitFile("b.txt", "b\n", "2");
            Assert.AreEqual(string.Empty, git.GetDiff(GitDiffTarget.Head));

            Write("日本語.txt", "に\n");
            git.Add("日本語.txt");
            Write("b.txt", "bb\n");

            string staged = git.GetDiff(GitDiffTarget.Staged);
            Assert.IsTrue(staged.Contains("+++ b/日本語.txt"));
            Assert.IsTrue(staged.Contains("-いち\n+に\n"));
            Assert.IsFalse(staged.Contains("b.txt"));

            string workingTree = git.GetDiff(GitDiffTarget.WorkingTree);
            Assert.IsTrue(workingTree.Contains("+bb\n"));
            Assert.IsFalse(workingTree.Contains("日本語"));

            string all = git.GetDiff(GitDiffTarget.Head);
            Assert.IsTrue(all.Contains("+bb\n") && all.Contains("+に\n"));
            Assert.IsFalse(git.GetDiff(GitDiffTarget.Head, "b.txt", null).Contains("日本語"));
            Assert.Throws<ArgumentOutOfRangeException>(() => git.GetDiff((GitDiffTarget)99));
            Assert.Throws<ArgumentException>(() => git.GetDiff(GitDiffTarget.Head, string.Empty, null));
        }

        [Test]
        public void GetDiff_Encoding_DecodesContent()
        {
            CommitFile("a.txt", "a\n", "1");
            Encoding shiftJis = Encoding.GetEncoding(932);
            File.WriteAllBytes(FullPath("a.txt"), shiftJis.GetBytes("表示\n"));
            Assert.IsTrue(git.GetDiff(GitDiffTarget.WorkingTree, null, shiftJis).Contains("+表示\n"));
        }

        [Test]
        public void GetDiff_PathIsLiteralAndRelativeToRoot()
        {
            CommitFile("sub/[a].txt", "1\n", "1");
            CommitFile("sub/a.txt", "1\n", "2");
            Write("sub/[a].txt", "2\n");
            Write("sub/a.txt", "2\n");
            string diff = CreateGit(FullPath("sub")).GetDiff(GitDiffTarget.Head, "sub/[a].txt", null);
            Assert.IsTrue(diff.Contains("b/sub/[a].txt"));
            Assert.IsFalse(diff.Contains("b/sub/a.txt"));
        }

        [Test]
        public void GetDiffBetween_ReturnsDiffOfCommits()
        {
            string from = CommitFile("a.txt", "1\n", "1");
            string to = CommitFile("a.txt", "2\n", "2");
            Assert.IsTrue(git.GetDiffBetween(from, to).Contains("-1\n+2\n"));
            Assert.AreEqual(string.Empty, git.GetDiffBetween(from, to, "other.txt", null));
        }

        [Test]
        public void GetLog_ReturnsCommitsInNewOrder()
        {
            string first = CommitFile("a.txt", "1\n", "最初のコミット");
            string message = "件名 \"引用\" \\\n\n# 見出しも残る\n本文 100%";
            string second = CommitFile("b.txt", "1\n", message);

            IList<GitCommitInfo> log = git.GetLog(10);
            Assert.SequenceEqual(new[] { second, first }, log.Select(commit => commit.CommitId));
            Assert.AreEqual("件名 \"引用\" \\", log[0].Subject);
            Assert.AreEqual(message, log[0].Message);
            Assert.SequenceEqual(new[] { first }, log[0].ParentIds);
            Assert.IsEmpty(log[1].ParentIds);
            Assert.AreEqual("テスト 太郎", log[0].AuthorName);
            Assert.AreEqual("taro@example.invalid", log[0].AuthorEmail);
            Assert.AreEqual("テスト 太郎", log[0].CommitterName);
            Assert.AreEqual("taro@example.invalid", log[0].CommitterEmail);
            Assert.IsTrue((DateTimeOffset.Now - log[0].CommitDate).Duration() < TimeSpan.FromMinutes(10));

            Assert.AreEqual(1, git.GetLog(1).Count);
            Assert.AreEqual(first, git.GetLog(10, first, null).Single().CommitId);
            Assert.AreEqual(second, git.GetLog(10, first + ".." + second, null).Single().CommitId);
            Assert.AreEqual(first, git.GetLog(10, null, "a.txt").Single().CommitId);
            Assert.Throws<ArgumentOutOfRangeException>(() => git.GetLog(0));
        }

        [Test]
        public void GetLog_KeepsTimeZone()
        {
            Write("a.txt", "a\n");
            git.AddAll();
            git.Run("commit", "--quiet", "--message=1", "--date=1700000000 -0330");
            DateTimeOffset date = git.GetLog(1)[0].AuthorDate;
            Assert.AreEqual(new DateTimeOffset(2023, 11, 14, 18, 43, 20, new TimeSpan(-3, -30, 0)), date);
            Assert.AreEqual(new TimeSpan(-3, -30, 0), date.Offset);
        }

        [Test]
        public void GetBranchesAndTags_ReturnsList()
        {
            string id = CommitFile("a.txt", "1\n", "1");
            AddRemote();
            git.Push("origin", "main", true);
            git.Run("remote", "set-head", "origin", "main");
            git.CheckoutNewBranch("機能/追加");
            git.Run("tag", "v1");
            git.Run("tag", "--annotate", "--message=注釈", "v2");

            IList<GitBranchInfo> branches = git.GetBranches();
            Assert.SequenceEqual(new[] { "main", "機能/追加", "origin/main" }, branches.Select(branch => branch.Name));
            Assert.SequenceEqual(new[] { false, true, false }, branches.Select(branch => branch.IsCurrent));
            Assert.SequenceEqual(new[] { false, false, true }, branches.Select(branch => branch.IsRemote));
            Assert.SequenceEqual(new[] { "origin/main", null, null }, branches.Select(branch => branch.UpstreamName));
            Assert.IsTrue(branches.All(branch => branch.CommitId == id));

            IList<GitTagInfo> tags = git.GetTags();
            Assert.SequenceEqual(new[] { "v1", "v2" }, tags.Select(tag => tag.Name));
            Assert.SequenceEqual(new[] { false, true }, tags.Select(tag => tag.IsAnnotated));
            Assert.IsTrue(tags.All(tag => tag.CommitId == id));
        }

        [Test]
        public void Add_PathLikeOption_IsNotInterpretedAsOption()
        {
            Write("--all", "a\n");
            Write("b.txt", "b\n");
            git.Add("--all");
            Dictionary<string, GitStatusEntry> entries = git.GetStatus().ToDictionary(entry => entry.Path);
            Assert.AreEqual(GitChangeKind.Added, entries["--all"].IndexStatus);
            Assert.AreEqual(GitChangeKind.Untracked, entries["b.txt"].IndexStatus);
        }

        [Test]
        public void Add_InvalidPaths_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => git.Add(null));
            Assert.Throws<ArgumentException>(() => git.Add());
            Assert.Throws<ArgumentException>(() => git.Add("a.txt", string.Empty));
            Assert.Throws<ArgumentException>(() => git.Add("a\0b"));
            Assert.Throws<GitException>(() => git.Add("missing.txt"));
        }

        [Test]
        public void Commit_NothingStaged_Throws()
        {
            CommitFile("a.txt", "a\n", "1");
            GitException ex = Assert.Throws<GitException>(() => git.Commit("秘密のメッセージ"));
            Assert.AreEqual("commit", ex.CommandName);
            Assert.AreEqual(1, ex.ExitCode);
            Assert.IsFalse(ex.ToString().Contains("秘密"));
            Assert.Throws<ArgumentException>(() => git.Commit(string.Empty));
        }

        [Test]
        public void Checkout_SwitchesBranch()
        {
            CommitFile("a.txt", "main\n", "1");
            git.CheckoutNewBranch("other");
            Assert.AreEqual("other", git.GetCurrentBranchName());
            CommitFile("a.txt", "other\n", "2");
            git.Checkout("main");
            Assert.AreEqual("main", git.GetCurrentBranchName());
            Assert.AreEqual("main\n", File.ReadAllText(FullPath("a.txt")));
        }

        [Test]
        public void Checkout_DoesNotDiscardChanges()
        {
            CommitFile("a.txt", "1\n", "1");
            git.CheckoutNewBranch("other");
            CommitFile("a.txt", "2\n", "2");
            git.Checkout("main");
            Write("a.txt", "編集中\n");

            // ブランチの切り替えで上書きされる場合と、ファイル名を渡した場合のどちらも、変更は残る
            Assert.Throws<GitException>(() => git.Checkout("other"));
            Assert.Throws<GitException>(() => git.Checkout("a.txt"));
            Assert.AreEqual("編集中\n", File.ReadAllText(FullPath("a.txt")));
        }

        [Test]
        public void Checkout_DoesNotOverwriteIgnoredFile()
        {
            CommitFile(".gitignore", "*.local\n", "1");
            git.CheckoutNewBranch("other");
            Write("a.local", "管理対象\n");
            git.Run("add", "--force", "a.local");
            git.Commit("2");
            git.Checkout("main");
            Write("a.local", "利用者のファイル\n");
            Assert.Throws<GitException>(() => git.Checkout("other"));
            Assert.AreEqual("利用者のファイル\n", File.ReadAllText(FullPath("a.local")));
        }

        [TestCase("--force")]
        [TestCase("-")]
        [TestCase("a\0b")]
        [TestCase("a\nb")]
        [TestCase("")]
        public void InvalidNames_Throw(string name)
        {
            CommitFile("a.txt", "1\n", "1");
            AddRemote();
            Assert.Throws<ArgumentException>(() => git.Checkout(name));
            Assert.Throws<ArgumentException>(() => git.CheckoutNewBranch(name));
            Assert.Throws<ArgumentException>(() => git.Fetch(name));
            Assert.Throws<ArgumentException>(() => git.Push(name, "main", false));
            Assert.Throws<ArgumentException>(() => git.Push("origin", name, false));
            Assert.Throws<ArgumentException>(() => git.GetLog(1, name, null));
            Assert.Throws<ArgumentException>(() => git.GetDiffBetween(name, "HEAD"));
            Assert.Throws<ArgumentException>(() => git.GetDiffBetween("HEAD", name));
        }

        [TestCase("*")]
        [TestCase("main:other")]
        [TestCase("a b")]
        public void Push_InvalidBranchName_Throws(string name)
        {
            AddRemote();
            Assert.Throws<ArgumentException>(() => git.Push("origin", name, false));
            Assert.Throws<ArgumentException>(() => git.CheckoutNewBranch(name));
        }

        [Test]
        public void FetchAndPush_UnknownRemote_Throws()
        {
            string bare = AddRemote();
            CommitFile("a.txt", "1\n", "1");
            Assert.Throws<ArgumentException>(() => git.Fetch("other"));
            Assert.Throws<ArgumentException>(() => git.Fetch(bare));
            Assert.Throws<ArgumentException>(() => git.Push(bare, "main", false));
            Assert.Throws<ArgumentNullException>(() => git.Fetch(null));
        }

        [Test]
        public void PushFetchPull_ExchangesCommitsWithRemote()
        {
            string bare = AddRemote();
            string first = CommitFile("a.txt", "1\n", "1");
            Assert.Throws<InvalidOperationException>(() => git.Push());
            git.Push("origin", "main", true);

            string otherPath = Path.Combine(workDirectory, "other");
            git.Run("clone", "--quiet", "--branch", "main", bare, otherPath);
            TestGit other = CreateGit(otherPath);
            Assert.AreEqual(first, other.GetHeadCommitId());

            string second = CommitFile("a.txt", "2\n", "2");
            git.Push();
            other.Fetch();
            Assert.AreEqual(first, other.GetHeadCommitId());
            Assert.AreEqual(second, other.GetBranches().Single(branch => branch.Name == "origin/main").CommitId);
            other.Fetch("origin");
            other.Pull();
            Assert.AreEqual(second, other.GetHeadCommitId());
            Assert.AreEqual("2\n", File.ReadAllText(Path.Combine(otherPath, "a.txt")));
        }

        [Test]
        public void PushAndPull_Diverged_FailWithoutChanges()
        {
            string bare = AddRemote();
            CommitFile("a.txt", "1\n", "1");
            git.Push("origin", "main", true);
            string otherPath = Path.Combine(workDirectory, "other");
            git.Run("clone", "--quiet", "--branch", "main", bare, otherPath);
            TestGit other = CreateGit(otherPath);

            string mine = CommitFile("a.txt", "2\n", "2");
            git.Push();
            File.WriteAllText(Path.Combine(otherPath, "b.txt"), "b\n");
            other.AddAll();
            string theirs = other.Commit("3");

            // 利用者の設定で強制プッシュやリベースが指定されていても、履歴を書き換えない
            other.Run("config", "remote.origin.push", "+refs/heads/*:refs/heads/*");
            other.Run("config", "pull.rebase", "true");
            Assert.Throws<GitException>(() => other.Push());
            Assert.Throws<GitException>(() => other.Pull());
            Assert.AreEqual(theirs, other.GetHeadCommitId());
            Assert.IsFalse(other.HasUncommittedChanges());

            other.Run("config", "remote.origin.mirror", "true");
            Assert.Throws<GitException>(() => other.Push());
            Assert.AreEqual(mine, CreateGit(bare).GetHeadCommitId());
        }

        [Test]
        public void Push_UpstreamHasDifferentName_Throws()
        {
            AddRemote();
            CommitFile("a.txt", "1\n", "1");
            git.Push("origin", "main", true);
            git.Run("checkout", "--quiet", "-b", "work", "--track", "origin/main");
            Assert.Throws<InvalidOperationException>(() => git.Push());
        }

        [Test]
        public void Network_DoesNotPromptAndKeepsSshSetting()
        {
            AddRemote();
            git.Fetch();
            Assert.AreEqual("0", git.LastStartInfo.EnvironmentVariables["GIT_TERMINAL_PROMPT"]);
            Assert.AreEqual("never", git.LastStartInfo.EnvironmentVariables["GCM_INTERACTIVE"]);
            Assert.IsFalse(git.LastStartInfo.EnvironmentVariables.ContainsKey("GIT_ASKPASS"));

            git.SshCommand = null;
            git.Run("config", "core.sshCommand", "dummy-ssh");
            Assert.AreEqual(null, git.RunNetworkAndGetSshCommand());
            git.Run("config", "--unset", "core.sshCommand");
            Assert.AreEqual("ssh -oBatchMode=yes", git.RunNetworkAndGetSshCommand());
            git.SshCommand = "dummy-ssh";
            Assert.AreEqual("dummy-ssh", git.RunNetworkAndGetSshCommand());
        }

        [Test]
        public void EnvironmentVariables_DoNotChangeRepository()
        {
            string original = Environment.GetEnvironmentVariable("GIT_DIR");
            Environment.SetEnvironmentVariable("GIT_DIR", Path.Combine(workDirectory, "missing.git"));
            try
            {
                Assert.IsTrue(git.IsRepository());
                Assert.AreEqual("main", git.GetCurrentBranchName());
            }
            finally
            {
                Environment.SetEnvironmentVariable("GIT_DIR", original);
            }
        }

        [Test]
        public void LargeOutput_IsReadToEnd()
        {
            CommitFile("a.txt", "a\n", "1");
            string content = string.Concat(Enumerable.Repeat("0123456789あいうえお\n", 20000));
            Write("a.txt", content);
            string diff = git.GetDiff(GitDiffTarget.Head);
            Assert.AreEqual(20000, diff.Split('\n').Count(line => line == "+0123456789あいうえお"));
        }

        [Test]
        public void Timeout_KillsProcessTreeAndThrows()
        {
            // git が起動したシェルとその子プロセスも終了しないと、出力が閉じられず、ファイルも後から作られる
            git.Run("config", "alias.wait", "!sleep 5; echo done > finished.txt");
            git.TimeoutMilliseconds = 1500;
            var stopwatch = Stopwatch.StartNew();
            GitException ex = Assert.Throws<GitException>(() => git.Run("wait"));
            Assert.IsTrue(stopwatch.ElapsedMilliseconds < 4500, "すぐに戻りません: " + stopwatch.ElapsedMilliseconds);
            Assert.IsTrue(ex.TimedOut);
            Assert.AreEqual(null, ex.ExitCode);
            System.Threading.Thread.Sleep(5000);
            Assert.IsFalse(File.Exists(FullPath("finished.txt")));
        }

        [Test]
        public void JoinArguments_QuotesEachArgument()
        {
            Assert.AreEqual("\"a b\" \"\" \"c\\\"d\" \"e\\\\\\\"f\" \"g\\h\\\\\"", TestGit.CallJoinArguments("a b", string.Empty, "c\"d", "e\\\"f", "g\\h\\"));
            Assert.Throws<ArgumentException>(() => TestGit.CallJoinArguments("a\0b"));
        }

        private static void AssertStatus(GitStatusEntry entry, GitChangeKind index, GitChangeKind workTree, string originalPath, bool isConflicted = false)
        {
            Assert.AreEqual(index, entry.IndexStatus);
            Assert.AreEqual(workTree, entry.WorkTreeStatus);
            Assert.AreEqual(originalPath, entry.OriginalPath);
            Assert.AreEqual(isConflicted, entry.IsConflicted);
        }

        private TestGit CreateGit(string path)
        {
            return new TestGit(path, Path.Combine(workDirectory, "gitconfig"));
        }

        private TestGit CreateRepository(string path)
        {
            TestGit created = CreateGit(path);
            created.Run("init", "--quiet");
            created.Run("symbolic-ref", "HEAD", "refs/heads/main");
            return created;
        }

        /// <summary>
        /// bare リポジトリを作って origin に登録し、そのパスを返す。
        /// </summary>
        private string AddRemote()
        {
            string bare = Path.Combine(workDirectory, "remote.git");
            git.Run("init", "--quiet", "--bare", bare);
            CreateGit(bare).Run("symbolic-ref", "HEAD", "refs/heads/main");
            git.Run("remote", "add", "origin", bare);
            return bare;
        }

        private string CommitFile(string path, string content, string message)
        {
            Write(path, content);
            git.Add(path);
            return git.Commit(message);
        }

        private void Write(string path, string content)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FullPath(path)));
            File.WriteAllText(FullPath(path), content);
        }

        private string FullPath(string path)
        {
            return Path.Combine(repositoryPath, path.Replace('/', Path.DirectorySeparatorChar));
        }

        /// <summary>
        /// 利用者とシステムの git の設定を読まないようにし、protected のメンバーを呼べるようにした派生クラス。
        /// </summary>
        private class TestGit : GitUtility
        {
            private readonly string configPath;

            public TestGit(string repositoryPath, string configPath)
                : base(repositoryPath)
            {
                this.configPath = configPath;
            }

            public ProcessStartInfo LastStartInfo { get; private set; }

            public string SshCommand { get; set; }

            public static IList<GitStatusEntry> CallParseStatus(string output)
            {
                return ParseStatus(output);
            }

            public static string CallJoinArguments(params string[] arguments)
            {
                return JoinArguments(arguments);
            }

            public GitCommandResult Run(params string[] arguments)
            {
                return Execute(RepositoryPath, arguments);
            }

            public GitCommandResult TryRun(params string[] arguments)
            {
                return TryExecute(RepositoryPath, arguments);
            }

            /// <summary>
            /// 通信するコマンドとして別名を実行し、git に渡った GIT_SSH_COMMAND（無い場合は null）を返す。
            /// </summary>
            public string RunNetworkAndGetSshCommand()
            {
                Run("config", "alias.show-ssh", "!printenv GIT_SSH_COMMAND || true");
                string output = Encoding.UTF8.GetString(ExecuteNetwork("show-ssh").StandardOutput).Trim();
                return output.Length == 0 ? null : output;
            }

            protected override ProcessStartInfo CreateStartInfo(string workingDirectory, params string[] arguments)
            {
                ProcessStartInfo startInfo = base.CreateStartInfo(workingDirectory, arguments);
                startInfo.EnvironmentVariables["GIT_CONFIG_NOSYSTEM"] = "1";
                startInfo.EnvironmentVariables["GIT_CONFIG_GLOBAL"] = configPath;
                startInfo.EnvironmentVariables.Remove("GIT_SSH");
                startInfo.EnvironmentVariables.Remove("GIT_SSH_COMMAND");
                if (SshCommand != null)
                {
                    startInfo.EnvironmentVariables["GIT_SSH_COMMAND"] = SshCommand;
                }

                LastStartInfo = startInfo;
                return startInfo;
            }
        }
    }
}
