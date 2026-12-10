using System;

namespace CSharpSamples
{
    /// <summary>
    /// <see cref="OutlookClient"/> で取得したメールの情報を表します。
    /// </summary>
    public class OutlookMailInfo
    {
        /// <summary>
        /// メールの EntryID を取得または設定します。<see cref="StoreId"/> と組み合わせてメールを特定します。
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
        /// 差出人のメール アドレスを取得または設定します。Exchange のユーザーの場合は取得できれば SMTP アドレスです。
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
            return ReceivedTime.ToString("yyyy/MM/dd HH:mm", System.Globalization.CultureInfo.InvariantCulture) + " " + Subject;
        }
    }
}
