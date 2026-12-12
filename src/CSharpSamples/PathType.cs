namespace CSharpSamples
{
    /// <summary>
    /// <see cref="PathTypeUtility.GetPathType(string)"/> で判定した文字列の種類を表します。
    /// </summary>
    public enum PathType
    {
        /// <summary>
        /// URL・ファイル・フォルダのどれにも当たらないことを表します（存在しないパスや空文字列など）。
        /// </summary>
        None = 0,

        /// <summary>
        /// URL（http、https、ftp）であることを表します。
        /// </summary>
        Url = 1,

        /// <summary>
        /// 存在するファイルであることを表します。
        /// </summary>
        File = 2,

        /// <summary>
        /// 存在するフォルダであることを表します。
        /// </summary>
        Directory = 3,
    }
}
