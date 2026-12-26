// バージョン: 2.1.1（変更点は doc/src/OutlookClient/index.html の「更新履歴」を参照）

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;

namespace CommonUtil
{
    /// <summary>
    /// Outlook を COM（遅延バインディング）で操作し、メールの検索・表示・一覧の取得・送信・添付ファイルの保存を行います。
    /// </summary>
    public class OutlookClient : IDisposable
    {
        /// <summary>Outlook の ProgID。</summary>
        protected const string ProgId = "Outlook.Application";

        /// <summary>検索で取得する件数の既定値。</summary>
        public const int DefaultMaxCount = 100;

        /// <summary>OlDefaultFolders.olFolderInbox（受信トレイ）。</summary>
        protected const int OlFolderInbox = 6;

        /// <summary>OlDefaultFolders.olFolderSentMail（送信済みアイテム）。</summary>
        protected const int OlFolderSentMail = 5;

        /// <summary><see cref="FormatSubjectWithTime"/> で使う受信日時の書式。</summary>
        public const string SubjectTimeFormat = "yyyy/MM/dd HH:mm:ss";

        /// <summary>OlItemType.olMailItem（メール）。</summary>
        protected const int OlMailItem = 0;

        /// <summary>OlObjectClass.olMail（メール）。</summary>
        protected const int OlMail = 43;

        /// <summary>DASL で件名を表すプロパティ名。</summary>
        protected const string SubjectProperty = "urn:schemas:httpmail:subject";

        private object application;
        private object session;
        private bool disposed;

        /// <summary>
        /// Outlook に接続します。
        /// </summary>
        public OutlookClient()
        {
            Type type = Type.GetTypeFromProgID(ProgId);
            if (type == null)
            {
                throw new InvalidOperationException("Outlook がインストールされていません。");
            }

            application = Activator.CreateInstance(type);
            try
            {
                session = Invoke(application, "GetNamespace", "MAPI");
            }
            catch
            {
                ReleaseComObject(application);
                application = null;
                throw;
            }
        }

        /// <summary>
        /// 取得済みの Outlook の COM オブジェクトを使って初期化します。
        /// </summary>
        /// <param name="application">Outlook.Application の COM オブジェクト。</param>
        /// <param name="session">MAPI の NameSpace の COM オブジェクト。</param>
        protected OutlookClient(object application, object session)
        {
            ThrowIfNull(application, "application");
            ThrowIfNull(session, "session");
            this.application = application;
            this.session = session;
        }

        /// <summary>
        /// Outlook.Application の COM オブジェクトを返します。
        /// </summary>
        protected object Application
        {
            get
            {
                ThrowIfDisposed();
                return application;
            }
        }

        /// <summary>
        /// MAPI の NameSpace の COM オブジェクトを返します。
        /// </summary>
        protected object Session
        {
            get
            {
                ThrowIfDisposed();
                return session;
            }
        }

        /// <summary>
        /// 破棄済みかどうかを返します。
        /// </summary>
        protected bool IsDisposed
        {
            get { return disposed; }
        }

        /// <summary>
        /// このコンピューターに Outlook がインストールされているかどうかを取得します。
        /// </summary>
        /// <returns>インストールされている場合は true。</returns>
        public static bool IsInstalled()
        {
            return Type.GetTypeFromProgID(ProgId) != null;
        }

        /// <summary>
        /// 既定の受信トレイから、件名に指定した文字列を含むメールを検索します（大文字と小文字は区別しません）。
        /// </summary>
        /// <param name="keyword">件名に含まれる文字列。</param>
        /// <returns>見つかったメール。</returns>
        public virtual IList<OutlookMailInfo> SearchBySubject(string keyword)
        {
            return SearchBySubject(keyword, null, false, false, DefaultMaxCount);
        }

        /// <summary>
        /// 指定したフォルダから、件名でメールを検索します（大文字と小文字は区別しません）。
        /// </summary>
        /// <param name="keyword">検索する文字列。</param>
        /// <param name="folderPath">検索するフォルダ。</param>
        /// <param name="includeSubFolders">サブフォルダも検索する場合は true。</param>
        /// <param name="exactMatch">件名が完全に一致するメールだけを返す場合は true。</param>
        /// <param name="maxCount">取得する最大件数（1 以上）。</param>
        /// <returns>見つかったメール。</returns>
        public virtual IList<OutlookMailInfo> SearchBySubject(string keyword, string folderPath, bool includeSubFolders, bool exactMatch, int maxCount)
        {
            ThrowIfNullOrEmpty(keyword, "keyword");
            ThrowIfOutOfRange(maxCount, 1, int.MaxValue, "maxCount");
            ThrowIfDisposed();

            string filter = BuildSubjectFilter(keyword, exactMatch);
            var results = new List<OutlookMailInfo>();
            object folder = GetFolder(folderPath);
            try
            {
                SearchFolder(folder, filter, keyword, exactMatch, includeSubFolders, maxCount, results);
            }
            finally
            {
                ReleaseComObject(folder);
            }

            // サブフォルダを含めた場合はフォルダごとの結果をまとめて並べ直す
            results.Sort((x, y) => y.ReceivedTime.CompareTo(x.ReceivedTime));
            if (results.Count > maxCount)
            {
                results.RemoveRange(maxCount, results.Count - maxCount);
            }

            return results;
        }

        /// <summary>
        /// メールを送信します。
        /// </summary>
        /// <param name="to">宛先。</param>
        /// <param name="subject">件名。</param>
        /// <param name="body">本文（テキスト形式）。</param>
        public virtual void SendMail(string to, string subject, string body)
        {
            SendMail(to, null, subject, body, null);
        }

        /// <summary>
        /// CC と添付ファイルを指定してメールを送信します。
        /// </summary>
        /// <param name="to">宛先。</param>
        /// <param name="cc">CC。</param>
        /// <param name="subject">件名。</param>
        /// <param name="body">本文（テキスト形式）。</param>
        /// <param name="attachmentPaths">添付するファイルのパス。</param>
        public virtual void SendMail(string to, string cc, string subject, string body, IEnumerable<string> attachmentPaths)
        {
            object mail = CreateMail(to, cc, subject, body, attachmentPaths);
            try
            {
                Invoke(mail, "Send");
            }
            finally
            {
                ReleaseComObject(mail);
            }
        }

        /// <summary>
        /// メールを送信せずに下書きフォルダに保存します。
        /// </summary>
        /// <param name="to">宛先。</param>
        /// <param name="cc">CC。</param>
        /// <param name="subject">件名。</param>
        /// <param name="body">本文（テキスト形式）。</param>
        /// <param name="attachmentPaths">添付するファイルのパス。</param>
        /// <returns>保存した下書きの EntryID。</returns>
        public virtual string SaveDraft(string to, string cc, string subject, string body, IEnumerable<string> attachmentPaths)
        {
            object mail = CreateMail(to, cc, subject, body, attachmentPaths);
            try
            {
                Invoke(mail, "Save");
                return (string)GetProperty(mail, "EntryID");
            }
            finally
            {
                ReleaseComObject(mail);
            }
        }

        /// <summary>
        /// メールの添付ファイルをフォルダに保存します。
        /// </summary>
        /// <param name="mail"><see cref="SearchBySubject(string)"/> などで取得したメール。</param>
        /// <param name="directory">保存先のフォルダ。</param>
        /// <returns>保存したファイルのフルパス。</returns>
        public virtual IList<string> SaveAttachments(OutlookMailInfo mail, string directory)
        {
            ThrowIfNull(mail, "mail");
            ThrowIfNullOrEmpty(mail.EntryId, "mail");
            ThrowIfNullOrEmpty(directory, "directory");
            ThrowIfDisposed();

            string fullDirectory = Path.GetFullPath(directory);
            Directory.CreateDirectory(fullDirectory);

            var saved = new List<string>();
            object item = GetItem(mail);
            object attachments = null;
            try
            {
                attachments = GetProperty(item, "Attachments");
                int count = Convert.ToInt32(GetProperty(attachments, "Count"), CultureInfo.InvariantCulture);
                for (int i = 1; i <= count; i++)
                {
                    object attachment = Invoke(attachments, "Item", i);
                    try
                    {
                        string fileName = ToSafeFileName((string)GetProperty(attachment, "FileName"));
                        string path = MakeUniquePath(Path.Combine(fullDirectory, fileName));
                        Invoke(attachment, "SaveAsFile", path);
                        saved.Add(path);
                    }
                    finally
                    {
                        ReleaseComObject(attachment);
                    }
                }
            }
            finally
            {
                ReleaseComObject(attachments);
                ReleaseComObject(item);
            }

            return saved;
        }

        /// <summary>
        /// 既定の検索対象（受信トレイ、送信済みアイテム、アーカイブ）とそのサブフォルダから、件名に指定した文字列を含む最新のメールを検索します。
        /// </summary>
        /// <param name="keyword">件名に含まれる文字列。</param>
        /// <returns>受信日時が最も新しいメール。見つからない場合は null。</returns>
        public virtual OutlookMailInfo FindLatestBySubject(string keyword)
        {
            return FindLatestBySubject(keyword, null);
        }

        /// <summary>
        /// 指定したフォルダとそのサブフォルダから、件名に指定した文字列を含む最新のメールを検索します。
        /// </summary>
        /// <param name="keyword">件名に含まれる文字列。</param>
        /// <param name="folderPaths">検索するフォルダのパス（null の場合は既定の検索対象）。</param>
        /// <returns>受信日時が最も新しいメール。見つからない場合は null。</returns>
        public virtual OutlookMailInfo FindLatestBySubject(string keyword, IEnumerable<string> folderPaths)
        {
            ThrowIfNullOrEmpty(keyword, "keyword");
            var paths = new List<string>();
            if (folderPaths != null)
            {
                foreach (string path in folderPaths)
                {
                    ThrowIfNullOrEmpty(path, "folderPaths");
                    paths.Add(path);
                }
            }

            ThrowIfDisposed();

            var folders = new List<object>();
            try
            {
                if (folderPaths == null)
                {
                    folders.AddRange(GetDefaultLatestSearchFolders());
                }
                else
                {
                    foreach (string path in paths)
                    {
                        folders.Add(GetFolder(path));
                    }
                }

                string filter = BuildSubjectFilter(keyword, false);
                var results = new List<OutlookMailInfo>();
                foreach (object folder in folders)
                {
                    // フォルダごとに最新の 1 件だけを取得し、その中から最新のものを選ぶ
                    SearchFolder(folder, filter, keyword, false, true, 1, results);
                }

                return SelectLatest(results);
            }
            finally
            {
                foreach (object folder in folders)
                {
                    ReleaseComObject(folder);
                }
            }
        }

        /// <summary>
        /// 既定の検索対象（受信トレイ、送信済みアイテム、アーカイブ）とそのサブフォルダから、件名に指定した文字列を含む最新のメールを検索して表示します。
        /// </summary>
        /// <param name="keyword">件名に含まれる文字列。</param>
        /// <returns>表示したメール。見つからない場合は null。</returns>
        public virtual OutlookMailInfo OpenLatestBySubject(string keyword)
        {
            return OpenLatestBySubject(keyword, null);
        }

        /// <summary>
        /// 指定したフォルダとそのサブフォルダから、件名に指定した文字列を含む最新のメールを検索して表示します。
        /// </summary>
        /// <param name="keyword">件名に含まれる文字列。</param>
        /// <param name="folderPaths">検索するフォルダのパス（null の場合は既定の検索対象）。</param>
        /// <returns>表示したメール。見つからない場合は null。</returns>
        public virtual OutlookMailInfo OpenLatestBySubject(string keyword, IEnumerable<string> folderPaths)
        {
            OutlookMailInfo latest = FindLatestBySubject(keyword, folderPaths);
            if (latest != null)
            {
                DisplayMail(latest);
            }

            return latest;
        }

        /// <summary>
        /// メールを Outlook のウィンドウで表示します。
        /// </summary>
        /// <param name="mail"><see cref="SearchBySubject(string)"/> などで取得したメール。</param>
        public virtual void DisplayMail(OutlookMailInfo mail)
        {
            ThrowIfNull(mail, "mail");
            ThrowIfNullOrEmpty(mail.EntryId, "mail");
            ThrowIfDisposed();

            object item = GetItem(mail);
            try
            {
                Invoke(item, "Display");
            }
            finally
            {
                ReleaseComObject(item);
            }
        }

        /// <summary>
        /// 既定の受信トレイ（サブフォルダは含まない）のメールの受信日時と件名の一覧を取得します。
        /// </summary>
        /// <returns>"受信日時 : 件名" の形式の文字列の一覧（受信日時の新しい順）。</returns>
        public virtual IList<string> GetInboxItemSubjects()
        {
            return GetItemSubjects(null, false);
        }

        /// <summary>
        /// 指定したフォルダのメールの受信日時と件名の一覧を取得します。
        /// </summary>
        /// <param name="folderPath">フォルダのパス（null の場合は既定の受信トレイ）。</param>
        /// <param name="includeSubFolders">サブフォルダのメールも含める場合は true。</param>
        /// <returns>"受信日時 : 件名" の形式の文字列の一覧（受信日時の新しい順）。</returns>
        public virtual IList<string> GetItemSubjects(string folderPath, bool includeSubFolders)
        {
            ThrowIfDisposed();

            var entries = new List<KeyValuePair<DateTime, string>>();
            object folder = GetFolder(folderPath);
            try
            {
                CollectSubjectsWithTime(folder, includeSubFolders, entries);
            }
            finally
            {
                ReleaseComObject(folder);
            }

            // 同じ受信日時の場合は取得した順を保つ
            var ordered = new List<KeyValuePair<int, KeyValuePair<DateTime, string>>>();
            for (int i = 0; i < entries.Count; i++)
            {
                ordered.Add(new KeyValuePair<int, KeyValuePair<DateTime, string>>(i, entries[i]));
            }

            ordered.Sort((x, y) =>
            {
                int result = y.Value.Key.CompareTo(x.Value.Key);
                return result != 0 ? result : x.Key.CompareTo(y.Key);
            });

            var subjects = new List<string>(ordered.Count);
            foreach (KeyValuePair<int, KeyValuePair<DateTime, string>> entry in ordered)
            {
                subjects.Add(FormatSubjectWithTime(entry.Value.Key, entry.Value.Value));
            }

            return subjects;
        }

        /// <summary>
        /// 既定の受信トレイがあるメールボックスのルート直下のフォルダ名の一覧を取得します。
        /// </summary>
        /// <returns>フォルダ名の一覧。</returns>
        public virtual IList<string> GetRootFolderNames()
        {
            ThrowIfDisposed();

            var names = new List<string>();
            object root = GetMailboxRoot();
            object folders = null;
            try
            {
                folders = GetProperty(root, "Folders");
                int count = Convert.ToInt32(GetProperty(folders, "Count"), CultureInfo.InvariantCulture);
                for (int i = 1; i <= count; i++)
                {
                    object folder = Invoke(folders, "Item", i);
                    try
                    {
                        names.Add((string)GetProperty(folder, "Name") ?? string.Empty);
                    }
                    finally
                    {
                        ReleaseComObject(folder);
                    }
                }
            }
            finally
            {
                ReleaseComObject(folders);
                ReleaseComObject(root);
            }

            return names;
        }

        /// <summary>
        /// COM オブジェクトを解放します。
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// COM オブジェクトを解放します。
        /// </summary>
        /// <param name="disposing"><see cref="Dispose()"/> から呼ばれた場合は true、ファイナライザーから呼ばれた場合は false。</param>
        protected virtual void Dispose(bool disposing)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            if (!disposing)
            {
                // COM オブジェクトのラッパー（RCW）はマネージド オブジェクトなので、ファイナライザーからは操作しない
                return;
            }

            ReleaseComObject(session);
            session = null;
            ReleaseComObject(application);
            application = null;
        }

        /// <summary>
        /// Outlook の Items.Restrict に渡す、件名で絞り込む DASL 形式のフィルターを作成します。
        /// </summary>
        /// <param name="keyword">検索する文字列。</param>
        /// <param name="exactMatch">完全一致の場合は true、部分一致の場合は false。</param>
        /// <returns>フィルター文字列（例: @SQL="urn:schemas:httpmail:subject" LIKE '%請求書%'）。</returns>
        public static string BuildSubjectFilter(string keyword, bool exactMatch)
        {
            ThrowIfNullOrEmpty(keyword, "keyword");
            string escaped = keyword.Replace("'", "''");
            if (exactMatch)
            {
                return "@SQL=\"" + SubjectProperty + "\" = '" + escaped + "'";
            }

            return "@SQL=\"" + SubjectProperty + "\" LIKE '%" + escaped + "%'";
        }

        /// <summary>
        /// 件名が検索条件に一致するかどうかを判定します（大文字と小文字は区別しません）。
        /// </summary>
        /// <param name="subject">件名。</param>
        /// <param name="keyword">検索する文字列。</param>
        /// <param name="exactMatch">完全一致の場合は true、部分一致の場合は false。</param>
        /// <returns>一致する場合は true。</returns>
        public static bool SubjectMatches(string subject, string keyword, bool exactMatch)
        {
            ThrowIfNullOrEmpty(keyword, "keyword");
            string target = subject ?? string.Empty;
            if (exactMatch)
            {
                return string.Equals(target, keyword, StringComparison.OrdinalIgnoreCase);
            }

            return target.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// 受信日時と件名を "受信日時 : 件名" の形式の文字列にします。
        /// </summary>
        /// <param name="receivedTime">受信日時。</param>
        /// <param name="subject">件名。</param>
        /// <returns>"yyyy/MM/dd HH:mm:ss : 件名" の形式の文字列。</returns>
        public static string FormatSubjectWithTime(DateTime receivedTime, string subject)
        {
            return receivedTime.ToString(SubjectTimeFormat, CultureInfo.InvariantCulture) + " : " + (subject ?? string.Empty);
        }

        /// <summary>
        /// Outlook のフォルダ パスをフォルダ名の配列に分割します。
        /// </summary>
        /// <param name="folderPath">フォルダのパス。</param>
        /// <returns>フォルダ名の配列。</returns>
        public static string[] SplitFolderPath(string folderPath)
        {
            ThrowIfNull(folderPath, "folderPath");
            return folderPath.Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
        }

        /// <summary>
        /// フォルダ（とサブフォルダ）からメールを検索し、<paramref name="results"/> に追加します。
        /// </summary>
        /// <param name="folder">Folder の COM オブジェクト。</param>
        /// <param name="filter"><see cref="BuildSubjectFilter"/> で作成したフィルター。</param>
        /// <param name="keyword">検索する文字列。</param>
        /// <param name="exactMatch">完全一致の場合は true、部分一致の場合は false。</param>
        /// <param name="includeSubFolders">サブフォルダも検索する場合は true。</param>
        /// <param name="maxCount">フォルダごとに取得する最大件数。</param>
        /// <param name="results">見つかったメールを追加するリスト。</param>
        protected virtual void SearchFolder(
            object folder, string filter, string keyword, bool exactMatch, bool includeSubFolders, int maxCount, List<OutlookMailInfo> results)
        {
            // 予定表や連絡先など、メール以外を入れるフォルダは検索しない（サブフォルダは検索する）
            if (Convert.ToInt32(GetProperty(folder, "DefaultItemType"), CultureInfo.InvariantCulture) == OlMailItem)
            {
                SearchItems(folder, filter, keyword, exactMatch, maxCount, results);
            }

            if (!includeSubFolders)
            {
                return;
            }

            object subFolders = GetProperty(folder, "Folders");
            try
            {
                int count = Convert.ToInt32(GetProperty(subFolders, "Count"), CultureInfo.InvariantCulture);
                for (int i = 1; i <= count; i++)
                {
                    object subFolder = Invoke(subFolders, "Item", i);
                    try
                    {
                        SearchFolder(subFolder, filter, keyword, exactMatch, true, maxCount, results);
                    }
                    finally
                    {
                        ReleaseComObject(subFolder);
                    }
                }
            }
            finally
            {
                ReleaseComObject(subFolders);
            }
        }

        /// <summary>
        /// 1 つのフォルダ（サブフォルダは含まない）からメールを検索し、受信日時の新しい順に <paramref name="results"/> に追加します。
        /// </summary>
        /// <param name="folder">Folder の COM オブジェクト。</param>
        /// <param name="filter"><see cref="BuildSubjectFilter"/> で作成したフィルター。</param>
        /// <param name="keyword">検索する文字列。</param>
        /// <param name="exactMatch">完全一致の場合は true、部分一致の場合は false。</param>
        /// <param name="maxCount">取得する最大件数。</param>
        /// <param name="results">見つかったメールを追加するリスト。</param>
        protected virtual void SearchItems(
            object folder, string filter, string keyword, bool exactMatch, int maxCount, List<OutlookMailInfo> results)
        {
            string folderPath = (string)GetProperty(folder, "FolderPath");
            string storeId = (string)GetProperty(folder, "StoreID");
            object items = null;
            object found = null;
            try
            {
                items = GetProperty(folder, "Items");
                found = Invoke(items, "Restrict", filter);

                // Sort(Property, Descending)
                Invoke(found, "Sort", "[ReceivedTime]", true);
                int count = Convert.ToInt32(GetProperty(found, "Count"), CultureInfo.InvariantCulture);
                int added = 0;
                for (int i = 1; i <= count && added < maxCount; i++)
                {
                    object item = Invoke(found, "Item", i);
                    try
                    {
                        // 会議出席依頼や配信不能レポートなど、メール以外のアイテムは除く
                        if (Convert.ToInt32(GetProperty(item, "Class"), CultureInfo.InvariantCulture) != OlMail)
                        {
                            continue;
                        }

                        string subject = (string)GetProperty(item, "Subject");
                        if (!SubjectMatches(subject, keyword, exactMatch))
                        {
                            continue;
                        }

                        results.Add(ToMailInfo(item, subject, folderPath, storeId));
                        added++;
                    }
                    finally
                    {
                        ReleaseComObject(item);
                    }
                }
            }
            finally
            {
                ReleaseComObject(found);
                ReleaseComObject(items);
            }
        }

        /// <summary>
        /// フォルダ（とサブフォルダ）のメールの受信日時と件名を <paramref name="results"/> に追加します。
        /// </summary>
        /// <param name="folder">Folder の COM オブジェクト。</param>
        /// <param name="includeSubFolders">サブフォルダも対象にする場合は true。</param>
        /// <param name="results">受信日時と件名を追加するリスト。</param>
        protected virtual void CollectSubjectsWithTime(object folder, bool includeSubFolders, List<KeyValuePair<DateTime, string>> results)
        {
            // 予定表や連絡先など、メール以外を入れるフォルダは対象にしない（サブフォルダは対象にする）
            if (Convert.ToInt32(GetProperty(folder, "DefaultItemType"), CultureInfo.InvariantCulture) == OlMailItem)
            {
                object items = GetProperty(folder, "Items");
                try
                {
                    int count = Convert.ToInt32(GetProperty(items, "Count"), CultureInfo.InvariantCulture);
                    for (int i = 1; i <= count; i++)
                    {
                        object item = Invoke(items, "Item", i);
                        try
                        {
                            // 会議出席依頼や配信不能レポートなど、メール以外のアイテムは除く
                            if (Convert.ToInt32(GetProperty(item, "Class"), CultureInfo.InvariantCulture) != OlMail)
                            {
                                continue;
                            }

                            results.Add(new KeyValuePair<DateTime, string>(
                                (DateTime)GetProperty(item, "ReceivedTime"),
                                (string)GetProperty(item, "Subject") ?? string.Empty));
                        }
                        finally
                        {
                            ReleaseComObject(item);
                        }
                    }
                }
                finally
                {
                    ReleaseComObject(items);
                }
            }

            if (!includeSubFolders)
            {
                return;
            }

            object subFolders = GetProperty(folder, "Folders");
            try
            {
                int count = Convert.ToInt32(GetProperty(subFolders, "Count"), CultureInfo.InvariantCulture);
                for (int i = 1; i <= count; i++)
                {
                    object subFolder = Invoke(subFolders, "Item", i);
                    try
                    {
                        CollectSubjectsWithTime(subFolder, true, results);
                    }
                    finally
                    {
                        ReleaseComObject(subFolder);
                    }
                }
            }
            finally
            {
                ReleaseComObject(subFolders);
            }
        }

        /// <summary>
        /// <see cref="FindLatestBySubject(string)"/> で既定の検索対象にするフォルダ（受信トレイ、送信済みアイテム、アーカイブ）を取得します。
        /// </summary>
        /// <returns>Folder の COM オブジェクトの一覧。</returns>
        protected virtual IList<object> GetDefaultLatestSearchFolders()
        {
            var folders = new List<object>();
            try
            {
                folders.Add(Invoke(session, "GetDefaultFolder", OlFolderInbox));
                folders.Add(Invoke(session, "GetDefaultFolder", OlFolderSentMail));
                object archive = FindArchiveFolder();
                if (archive != null)
                {
                    folders.Add(archive);
                }
            }
            catch
            {
                foreach (object folder in folders)
                {
                    ReleaseComObject(folder);
                }

                throw;
            }

            return folders;
        }

        /// <summary>
        /// メールボックスのルート直下にあるアーカイブ フォルダ（名前が「アーカイブ」または「Archive」）を探します。
        /// </summary>
        /// <returns>Folder の COM オブジェクト。見つからない場合は null。</returns>
        protected virtual object FindArchiveFolder()
        {
            object root = GetMailboxRoot();
            object folders = null;
            try
            {
                folders = GetProperty(root, "Folders");
                int count = Convert.ToInt32(GetProperty(folders, "Count"), CultureInfo.InvariantCulture);
                for (int i = 1; i <= count; i++)
                {
                    object folder = Invoke(folders, "Item", i);
                    bool found = false;
                    try
                    {
                        string name = (string)GetProperty(folder, "Name");
                        found = string.Equals(name, "アーカイブ", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(name, "Archive", StringComparison.OrdinalIgnoreCase);
                    }
                    finally
                    {
                        if (!found)
                        {
                            ReleaseComObject(folder);
                        }
                    }

                    if (found)
                    {
                        return folder;
                    }
                }
            }
            finally
            {
                ReleaseComObject(folders);
                ReleaseComObject(root);
            }

            return null;
        }

        /// <summary>
        /// 既定の受信トレイがあるメールボックスのルート フォルダを取得します。
        /// </summary>
        /// <returns>Folder の COM オブジェクト。</returns>
        protected virtual object GetMailboxRoot()
        {
            object inbox = Invoke(session, "GetDefaultFolder", OlFolderInbox);
            try
            {
                return GetProperty(inbox, "Parent");
            }
            finally
            {
                ReleaseComObject(inbox);
            }
        }

        /// <summary>
        /// メールの中から受信日時が最も新しいものを選びます（同じ受信日時の場合は先にあるもの）。
        /// </summary>
        /// <param name="mails">メールの一覧。</param>
        /// <returns>受信日時が最も新しいメール。空の場合は null。</returns>
        protected static OutlookMailInfo SelectLatest(IEnumerable<OutlookMailInfo> mails)
        {
            ThrowIfNull(mails, "mails");
            OutlookMailInfo latest = null;
            foreach (OutlookMailInfo mail in mails)
            {
                if (mail != null && (latest == null || mail.ReceivedTime > latest.ReceivedTime))
                {
                    latest = mail;
                }
            }

            return latest;
        }

        /// <summary>
        /// <see cref="ToMailInfo"/> で値を設定する、空のメールの情報を作成します。
        /// </summary>
        /// <returns>空のメールの情報。</returns>
        protected virtual OutlookMailInfo CreateMailInfo()
        {
            return new OutlookMailInfo();
        }

        /// <summary>
        /// MailItem の COM オブジェクトからメールの情報を作成します。
        /// </summary>
        /// <param name="item">MailItem の COM オブジェクト。</param>
        /// <param name="subject">件名（取得済みの値）。</param>
        /// <param name="folderPath">メールのあるフォルダのパス。</param>
        /// <param name="storeId">メールのあるストアの StoreID。</param>
        /// <returns>メールの情報。</returns>
        protected virtual OutlookMailInfo ToMailInfo(object item, string subject, string folderPath, string storeId)
        {
            OutlookMailInfo info = CreateMailInfo();
            info.EntryId = (string)GetProperty(item, "EntryID");
            info.StoreId = storeId;
            info.FolderPath = folderPath;
            info.Subject = subject ?? string.Empty;
            info.SenderName = (string)GetProperty(item, "SenderName") ?? string.Empty;
            info.SenderEmailAddress = GetSenderEmailAddress(item);
            info.To = (string)GetProperty(item, "To") ?? string.Empty;
            info.Cc = (string)GetProperty(item, "CC") ?? string.Empty;
            info.ReceivedTime = (DateTime)GetProperty(item, "ReceivedTime");
            info.Body = (string)GetProperty(item, "Body") ?? string.Empty;

            object attachments = GetProperty(item, "Attachments");
            try
            {
                info.AttachmentCount = Convert.ToInt32(GetProperty(attachments, "Count"), CultureInfo.InvariantCulture);
            }
            finally
            {
                ReleaseComObject(attachments);
            }

            return info;
        }

        /// <summary>
        /// 差出人のメール アドレスを取得します。
        /// </summary>
        /// <param name="item">MailItem の COM オブジェクト。</param>
        /// <returns>差出人のメール アドレス。</returns>
        protected virtual string GetSenderEmailAddress(object item)
        {
            string address = (string)GetProperty(item, "SenderEmailAddress") ?? string.Empty;
            if (!string.Equals((string)GetProperty(item, "SenderEmailType"), "EX", StringComparison.OrdinalIgnoreCase))
            {
                return address;
            }

            // Exchange のユーザーは X.500 形式のアドレスになるので、取得できれば SMTP アドレスにする
            object sender = null;
            object exchangeUser = null;
            try
            {
                sender = GetProperty(item, "Sender");
                if (sender != null)
                {
                    exchangeUser = Invoke(sender, "GetExchangeUser");
                    if (exchangeUser != null)
                    {
                        string smtp = (string)GetProperty(exchangeUser, "PrimarySmtpAddress");
                        if (!string.IsNullOrEmpty(smtp))
                        {
                            return smtp;
                        }
                    }
                }
            }
            catch (COMException)
            {
                // オフラインなどで取得できない場合は元のアドレスを使う
            }
            finally
            {
                ReleaseComObject(exchangeUser);
                ReleaseComObject(sender);
            }

            return address;
        }

        /// <summary>
        /// 宛先、件名、本文、添付ファイルを設定した MailItem を作成します。
        /// </summary>
        /// <param name="to">宛先。</param>
        /// <param name="cc">CC。</param>
        /// <param name="subject">件名。</param>
        /// <param name="body">本文（テキスト形式）。</param>
        /// <param name="attachmentPaths">添付するファイルのパス。</param>
        /// <returns>MailItem の COM オブジェクト。</returns>
        protected virtual object CreateMail(string to, string cc, string subject, string body, IEnumerable<string> attachmentPaths)
        {
            ThrowIfNullOrEmpty(to, "to");
            ThrowIfNull(subject, "subject");
            ThrowIfNull(body, "body");
            ThrowIfDisposed();

            var paths = new List<string>();
            if (attachmentPaths != null)
            {
                foreach (string path in attachmentPaths)
                {
                    ThrowIfNullOrEmpty(path, "attachmentPaths");
                    string fullPath = Path.GetFullPath(path);
                    if (!File.Exists(fullPath))
                    {
                        throw new FileNotFoundException("添付するファイルが見つかりません。", fullPath);
                    }

                    paths.Add(fullPath);
                }
            }

            object mail = Invoke(application, "CreateItem", OlMailItem);
            try
            {
                SetProperty(mail, "To", to);
                if (!string.IsNullOrEmpty(cc))
                {
                    SetProperty(mail, "CC", cc);
                }

                SetProperty(mail, "Subject", subject);
                SetProperty(mail, "Body", body);

                if (paths.Count > 0)
                {
                    object attachments = GetProperty(mail, "Attachments");
                    try
                    {
                        foreach (string path in paths)
                        {
                            object attachment = Invoke(attachments, "Add", path);
                            ReleaseComObject(attachment);
                        }
                    }
                    finally
                    {
                        ReleaseComObject(attachments);
                    }
                }

                return mail;
            }
            catch
            {
                ReleaseComObject(mail);
                throw;
            }
        }

        /// <summary>
        /// フォルダのパスから Folder の COM オブジェクトを取得します。
        /// </summary>
        /// <param name="folderPath">フォルダのパス。</param>
        /// <returns>Folder の COM オブジェクト。</returns>
        protected virtual object GetFolder(string folderPath)
        {
            if (folderPath == null)
            {
                return Invoke(session, "GetDefaultFolder", OlFolderInbox);
            }

            string[] names = SplitFolderPath(folderPath);
            if (names.Length == 0)
            {
                throw new ArgumentException("フォルダのパスが正しくありません: " + folderPath, "folderPath");
            }

            object current;
            int start;
            if (folderPath.StartsWith("\\\\", StringComparison.Ordinal))
            {
                // 先頭はストア（メールボックスや PST ファイル）のルート フォルダ
                current = FindChildFolder(session, names[0], folderPath);
                start = 1;
            }
            else
            {
                current = Invoke(session, "GetDefaultFolder", OlFolderInbox);
                start = 0;
            }

            for (int i = start; i < names.Length; i++)
            {
                object next;
                try
                {
                    next = FindChildFolder(current, names[i], folderPath);
                }
                finally
                {
                    ReleaseComObject(current);
                }

                current = next;
            }

            return current;
        }

        /// <summary>
        /// 子フォルダを名前で探します（大文字と小文字は区別しません）。
        /// </summary>
        /// <param name="parent">親の Folder または NameSpace の COM オブジェクト。</param>
        /// <param name="name">探すフォルダの名前。</param>
        /// <param name="folderPath">例外のメッセージに使うフォルダのパス。</param>
        /// <returns>Folder の COM オブジェクト。</returns>
        protected virtual object FindChildFolder(object parent, string name, string folderPath)
        {
            object folders = GetProperty(parent, "Folders");
            try
            {
                int count = Convert.ToInt32(GetProperty(folders, "Count"), CultureInfo.InvariantCulture);
                for (int i = 1; i <= count; i++)
                {
                    object folder = Invoke(folders, "Item", i);
                    if (string.Equals((string)GetProperty(folder, "Name"), name, StringComparison.OrdinalIgnoreCase))
                    {
                        return folder;
                    }

                    ReleaseComObject(folder);
                }
            }
            finally
            {
                ReleaseComObject(folders);
            }

            throw new ArgumentException("フォルダが見つかりません: " + folderPath, "folderPath");
        }

        /// <summary>
        /// メールの情報（EntryID と StoreID）から MailItem の COM オブジェクトを取得します。
        /// </summary>
        /// <param name="mail">メールの情報。</param>
        /// <returns>MailItem の COM オブジェクト。</returns>
        protected virtual object GetItem(OutlookMailInfo mail)
        {
            if (string.IsNullOrEmpty(mail.StoreId))
            {
                return Invoke(session, "GetItemFromID", mail.EntryId);
            }

            return Invoke(session, "GetItemFromID", mail.EntryId, mail.StoreId);
        }

        /// <summary>
        /// ファイル名に使えない文字を "_" に置き換えます。
        /// </summary>
        /// <param name="fileName">ファイル名。</param>
        /// <returns>ファイル名として使える文字列。</returns>
        protected virtual string ToSafeFileName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
            {
                return "attachment";
            }

            var builder = new StringBuilder(fileName.Length);
            char[] invalid = Path.GetInvalidFileNameChars();
            foreach (char c in fileName)
            {
                builder.Append(Array.IndexOf(invalid, c) >= 0 ? '_' : c);
            }

            return builder.ToString();
        }

        /// <summary>
        /// 同じ名前のファイルがある場合に、"名前 (2).拡張子" のように番号を付けて重複しないパスを返します。
        /// </summary>
        /// <param name="path">保存先のパス。</param>
        /// <returns>既存のファイルと重複しないパス。</returns>
        protected virtual string MakeUniquePath(string path)
        {
            if (!File.Exists(path))
            {
                return path;
            }

            string directory = Path.GetDirectoryName(path);
            string name = Path.GetFileNameWithoutExtension(path);
            string extension = Path.GetExtension(path);
            for (int i = 2; ; i++)
            {
                string candidate = Path.Combine(directory, string.Format(CultureInfo.InvariantCulture, "{0} ({1}){2}", name, i, extension));
                if (!File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        /// <summary>
        /// COM オブジェクトのプロパティを取得します。
        /// </summary>
        /// <param name="target">COM オブジェクト。</param>
        /// <param name="name">プロパティ名。</param>
        /// <param name="args">インデックス付きプロパティの引数。</param>
        /// <returns>プロパティの値。</returns>
        protected static object GetProperty(object target, string name, params object[] args)
        {
            return InvokeMember(target, name, BindingFlags.GetProperty, args);
        }

        /// <summary>
        /// COM オブジェクトのプロパティを設定します。
        /// </summary>
        /// <param name="target">COM オブジェクト。</param>
        /// <param name="name">プロパティ名。</param>
        /// <param name="value">設定する値。</param>
        protected static void SetProperty(object target, string name, object value)
        {
            InvokeMember(target, name, BindingFlags.SetProperty, new[] { value });
        }

        /// <summary>
        /// COM オブジェクトのメソッドを呼び出します。
        /// </summary>
        /// <param name="target">COM オブジェクト。</param>
        /// <param name="name">メソッド名。</param>
        /// <param name="args">メソッドの引数。</param>
        /// <returns>メソッドの戻り値。</returns>
        protected static object Invoke(object target, string name, params object[] args)
        {
            return InvokeMember(target, name, BindingFlags.InvokeMethod, args);
        }

        private static object InvokeMember(object target, string name, BindingFlags flags, object[] args)
        {
            try
            {
                return target.GetType().InvokeMember(name, flags, null, target, args, CultureInfo.InvariantCulture);
            }
            catch (TargetInvocationException ex)
            {
                // COM 側で発生した例外（COMException など）をそのまま投げ直す
                ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                throw;
            }
        }

        /// <summary>
        /// COM オブジェクトを解放します。
        /// </summary>
        /// <param name="comObject">解放するオブジェクト。</param>
        protected static void ReleaseComObject(object comObject)
        {
            if (comObject != null && Marshal.IsComObject(comObject))
            {
                Marshal.ReleaseComObject(comObject);
            }
        }

        /// <summary>
        /// 破棄済みの場合に例外を投げます。
        /// </summary>
        protected void ThrowIfDisposed()
        {
            if (disposed)
            {
                throw new ObjectDisposedException(GetType().FullName);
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
        /// 値が範囲（両端を含む）の外の場合に <see cref="ArgumentOutOfRangeException"/> を投げます。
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
    /// <see cref="OutlookClient"/> で取得したメールの情報を表します。
    /// </summary>
    public class OutlookMailInfo
    {
        /// <summary>
        /// メールの EntryID を取得または設定します。
        /// </summary>
        public virtual string EntryId { get; set; }

        /// <summary>
        /// メールのあるストア（メールボックスや PST ファイル）の StoreID を取得または設定します。
        /// </summary>
        public virtual string StoreId { get; set; }

        /// <summary>
        /// メールのあるフォルダのパス（例: \\user@example.com\受信トレイ）を取得または設定します。
        /// </summary>
        public virtual string FolderPath { get; set; }

        /// <summary>
        /// 件名を取得または設定します。
        /// </summary>
        public virtual string Subject { get; set; }

        /// <summary>
        /// 差出人の表示名を取得または設定します。
        /// </summary>
        public virtual string SenderName { get; set; }

        /// <summary>
        /// 差出人のメール アドレスを取得または設定します。
        /// </summary>
        public virtual string SenderEmailAddress { get; set; }

        /// <summary>
        /// 宛先（To）の表示名を ";" 区切りで取得または設定します。
        /// </summary>
        public virtual string To { get; set; }

        /// <summary>
        /// CC の表示名を ";" 区切りで取得または設定します。
        /// </summary>
        public virtual string Cc { get; set; }

        /// <summary>
        /// 受信日時を取得または設定します。
        /// </summary>
        public virtual DateTime ReceivedTime { get; set; }

        /// <summary>
        /// 本文（テキスト形式）を取得または設定します。
        /// </summary>
        public virtual string Body { get; set; }

        /// <summary>
        /// 添付ファイルの数を取得または設定します。
        /// </summary>
        public virtual int AttachmentCount { get; set; }

        /// <summary>
        /// 件名と受信日時を表す文字列を返します。
        /// </summary>
        /// <returns>"yyyy/MM/dd HH:mm 件名" の形式の文字列。</returns>
        public override string ToString()
        {
            return ReceivedTime.ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture) + " " + Subject;
        }
    }
}
