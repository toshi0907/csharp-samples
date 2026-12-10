using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;

namespace CSharpSamples
{
    /// <summary>
    /// Outlook を COM（遅延バインディング）で操作し、メールの検索・送信・添付ファイルの保存を行います。
    /// </summary>
    /// <remarks>
    /// Outlook がインストールされ、プロファイルが設定されている必要があります。Office の相互運用アセンブリ（PIA）は
    /// 参照しないので、Outlook のバージョンに依存しません。<see cref="Dispose"/> は COM オブジェクトを解放するだけで、
    /// 利用者が使っている可能性があるため Outlook 自体は終了しません。
    /// ウイルス対策ソフトの状態によっては、差出人のアドレスや本文の取得、メールの送信時に Outlook のセキュリティ警告が表示されます。
    /// </remarks>
    /// <example>
    /// <code>
    /// using (var outlook = new OutlookClient())
    /// {
    ///     foreach (OutlookMailInfo mail in outlook.SearchBySubject("請求書"))
    ///     {
    ///         Console.WriteLine(mail);
    ///     }
    /// }
    /// </code>
    /// </example>
    public sealed class OutlookClient : IDisposable
    {
        private const string ProgId = "Outlook.Application";

        /// <summary>検索で取得する件数の既定値。</summary>
        public const int DefaultMaxCount = 100;

        // OlDefaultFolders.olFolderInbox
        private const int OlFolderInbox = 6;

        // OlItemType.olMailItem
        private const int OlMailItem = 0;

        // OlObjectClass.olMail
        private const int OlMail = 43;

        private const string SubjectProperty = "urn:schemas:httpmail:subject";

        private object application;
        private object session;
        private bool disposed;

        /// <summary>
        /// Outlook に接続します。Outlook が起動していなければ起動します。
        /// </summary>
        /// <exception cref="InvalidOperationException">Outlook がインストールされていない場合。</exception>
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
        /// このコンピューターに Outlook がインストールされているかどうかを取得します。
        /// </summary>
        /// <returns>インストールされている場合は true。</returns>
        public static bool IsInstalled()
        {
            return Type.GetTypeFromProgID(ProgId) != null;
        }

        /// <summary>
        /// 既定の受信トレイから、件名に指定した文字列を含むメールを検索します（大文字と小文字は区別しません）。
        /// 受信日時の新しい順に最大 <see cref="DefaultMaxCount"/> 件を返します。
        /// </summary>
        /// <param name="keyword">件名に含まれる文字列。</param>
        /// <returns>見つかったメール。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="keyword"/> が null の場合。</exception>
        /// <exception cref="ArgumentException"><paramref name="keyword"/> が空文字列の場合。</exception>
        public IList<OutlookMailInfo> SearchBySubject(string keyword)
        {
            return SearchBySubject(keyword, null, false, false, DefaultMaxCount);
        }

        /// <summary>
        /// 指定したフォルダから、件名でメールを検索します（大文字と小文字は区別しません）。
        /// 受信日時の新しい順に返します。
        /// </summary>
        /// <param name="keyword">検索する文字列。</param>
        /// <param name="folderPath">
        /// 検索するフォルダ。null の場合は既定の受信トレイ。"\\" で始まる場合は完全なパス（例: \\user@example.com\受信トレイ\案件）、
        /// それ以外は既定の受信トレイからの相対パス（例: 案件\2024）として扱います。
        /// </param>
        /// <param name="includeSubFolders">サブフォルダも検索する場合は true。</param>
        /// <param name="exactMatch">件名が完全に一致するメールだけを返す場合は true。false の場合は部分一致です。</param>
        /// <param name="maxCount">取得する最大件数（1 以上）。</param>
        /// <returns>見つかったメール。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="keyword"/> が null の場合。</exception>
        /// <exception cref="ArgumentException"><paramref name="keyword"/> が空文字列の場合、またはフォルダが見つからない場合。</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxCount"/> が 1 未満の場合。</exception>
        public IList<OutlookMailInfo> SearchBySubject(string keyword, string folderPath, bool includeSubFolders, bool exactMatch, int maxCount)
        {
            Guard.NotNullOrEmpty(keyword, "keyword");
            Guard.InRange(maxCount, 1, int.MaxValue, "maxCount");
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
        /// <param name="to">宛先。複数の場合は ";" で区切ります。</param>
        /// <param name="subject">件名。</param>
        /// <param name="body">本文（テキスト形式）。</param>
        /// <exception cref="ArgumentNullException">引数が null の場合。</exception>
        /// <exception cref="ArgumentException"><paramref name="to"/> が空文字列の場合。</exception>
        public void SendMail(string to, string subject, string body)
        {
            SendMail(to, null, subject, body, null);
        }

        /// <summary>
        /// CC と添付ファイルを指定してメールを送信します。
        /// </summary>
        /// <param name="to">宛先。複数の場合は ";" で区切ります。</param>
        /// <param name="cc">CC。不要な場合は null または空文字列。</param>
        /// <param name="subject">件名。</param>
        /// <param name="body">本文（テキスト形式）。</param>
        /// <param name="attachmentPaths">添付するファイルのパス。不要な場合は null。</param>
        /// <exception cref="ArgumentNullException"><paramref name="to"/>、<paramref name="subject"/>、<paramref name="body"/> が null の場合。</exception>
        /// <exception cref="ArgumentException"><paramref name="to"/> が空文字列の場合。</exception>
        /// <exception cref="FileNotFoundException">添付するファイルが無い場合。</exception>
        public void SendMail(string to, string cc, string subject, string body, IEnumerable<string> attachmentPaths)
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
        /// <param name="to">宛先。複数の場合は ";" で区切ります。</param>
        /// <param name="cc">CC。不要な場合は null または空文字列。</param>
        /// <param name="subject">件名。</param>
        /// <param name="body">本文（テキスト形式）。</param>
        /// <param name="attachmentPaths">添付するファイルのパス。不要な場合は null。</param>
        /// <returns>保存した下書きの EntryID。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="to"/>、<paramref name="subject"/>、<paramref name="body"/> が null の場合。</exception>
        /// <exception cref="ArgumentException"><paramref name="to"/> が空文字列の場合。</exception>
        /// <exception cref="FileNotFoundException">添付するファイルが無い場合。</exception>
        public string SaveDraft(string to, string cc, string subject, string body, IEnumerable<string> attachmentPaths)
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
        /// メールの添付ファイルをフォルダに保存します。フォルダが無ければ作成します。
        /// 同じ名前のファイルがある場合は "名前 (2).拡張子" のように番号を付けて保存します。
        /// </summary>
        /// <param name="mail"><see cref="SearchBySubject(string)"/> などで取得したメール。</param>
        /// <param name="directory">保存先のフォルダ。</param>
        /// <returns>保存したファイルのフルパス。</returns>
        /// <exception cref="ArgumentNullException">引数が null の場合。</exception>
        public IList<string> SaveAttachments(OutlookMailInfo mail, string directory)
        {
            Guard.NotNull(mail, "mail");
            Guard.NotNullOrEmpty(mail.EntryId, "mail");
            Guard.NotNullOrEmpty(directory, "directory");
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
        /// COM オブジェクトを解放します。Outlook 自体は終了しません。
        /// </summary>
        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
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
        /// <remarks>
        /// DASL では "%" をエスケープできないため、<paramref name="keyword"/> に "%" が含まれると余分なメールも一致します。
        /// 結果は <see cref="SubjectMatches"/> で確認し直してください（<see cref="SearchBySubject(string)"/> は確認し直しています）。
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="keyword"/> が null の場合。</exception>
        /// <exception cref="ArgumentException"><paramref name="keyword"/> が空文字列の場合。</exception>
        public static string BuildSubjectFilter(string keyword, bool exactMatch)
        {
            Guard.NotNullOrEmpty(keyword, "keyword");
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
        /// <param name="subject">件名。null は空文字列として扱います。</param>
        /// <param name="keyword">検索する文字列。</param>
        /// <param name="exactMatch">完全一致の場合は true、部分一致の場合は false。</param>
        /// <returns>一致する場合は true。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="keyword"/> が null の場合。</exception>
        /// <exception cref="ArgumentException"><paramref name="keyword"/> が空文字列の場合。</exception>
        public static bool SubjectMatches(string subject, string keyword, bool exactMatch)
        {
            Guard.NotNullOrEmpty(keyword, "keyword");
            string target = subject ?? string.Empty;
            if (exactMatch)
            {
                return string.Equals(target, keyword, StringComparison.OrdinalIgnoreCase);
            }

            return target.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Outlook のフォルダ パスをフォルダ名の配列に分割します。
        /// 例: "\\user@example.com\受信トレイ\案件" → { "user@example.com", "受信トレイ", "案件" }。
        /// </summary>
        /// <param name="folderPath">フォルダのパス。</param>
        /// <returns>フォルダ名の配列。空の要素は含みません。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="folderPath"/> が null の場合。</exception>
        public static string[] SplitFolderPath(string folderPath)
        {
            Guard.NotNull(folderPath, "folderPath");
            return folderPath.Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
        }

        private static void SearchFolder(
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

        private static void SearchItems(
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

        private static OutlookMailInfo ToMailInfo(object item, string subject, string folderPath, string storeId)
        {
            var info = new OutlookMailInfo();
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

        private static string GetSenderEmailAddress(object item)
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

        private object CreateMail(string to, string cc, string subject, string body, IEnumerable<string> attachmentPaths)
        {
            Guard.NotNullOrEmpty(to, "to");
            Guard.NotNull(subject, "subject");
            Guard.NotNull(body, "body");
            ThrowIfDisposed();

            var paths = new List<string>();
            if (attachmentPaths != null)
            {
                foreach (string path in attachmentPaths)
                {
                    Guard.NotNullOrEmpty(path, "attachmentPaths");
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

        private object GetFolder(string folderPath)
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

        private static object FindChildFolder(object parent, string name, string folderPath)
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

        private object GetItem(OutlookMailInfo mail)
        {
            if (string.IsNullOrEmpty(mail.StoreId))
            {
                return Invoke(session, "GetItemFromID", mail.EntryId);
            }

            return Invoke(session, "GetItemFromID", mail.EntryId, mail.StoreId);
        }

        private static string ToSafeFileName(string fileName)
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

        private static string MakeUniquePath(string path)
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

        private static object GetProperty(object target, string name, params object[] args)
        {
            return InvokeMember(target, name, BindingFlags.GetProperty, args);
        }

        private static void SetProperty(object target, string name, object value)
        {
            InvokeMember(target, name, BindingFlags.SetProperty, new[] { value });
        }

        private static object Invoke(object target, string name, params object[] args)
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

        private static void ReleaseComObject(object comObject)
        {
            if (comObject != null && Marshal.IsComObject(comObject))
            {
                Marshal.ReleaseComObject(comObject);
            }
        }

        private void ThrowIfDisposed()
        {
            if (disposed)
            {
                throw new ObjectDisposedException(GetType().FullName);
            }
        }
    }
}
