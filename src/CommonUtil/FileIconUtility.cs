// バージョン: 1.0.0（変更点は doc/src/FileIconUtility/index.html の「更新履歴」を参照）

using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;

namespace CommonUtil
{
    /// <summary>
    /// ファイルやフォルダに関連付けられた Windows のアイコンを取得するメソッドを提供します。
    /// </summary>
    public class FileIconUtility
    {
        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected FileIconUtility()
        {
        }

        /// <summary>
        /// ファイルまたはフォルダのアイコンを取得します（存在しない場合は、拡張子に関連付けられたアイコン）。
        /// </summary>
        /// <param name="path">ファイルまたはフォルダのパス。</param>
        /// <param name="size">アイコンの大きさ。</param>
        /// <returns>アイコン（呼び出し側で破棄する）。取得できない場合は null。</returns>
        public static Icon GetIcon(string path, FileIconSize size)
        {
            ThrowIfNullOrEmpty(path, "path");

            Icon icon = null;
            if (File.Exists(path) || Directory.Exists(path))
            {
                // API は / 区切りや相対パスを正しく扱えないので、絶対パスにする
                icon = LoadIcon(Path.GetFullPath(path), size, false);
            }

            return icon ?? LoadIcon(path, size, true);
        }

        /// <summary>
        /// 拡張子に関連付けられたアイコンを、ファイルを使わずに取得します。
        /// </summary>
        /// <param name="extension">拡張子（先頭の . は省略できる）。</param>
        /// <param name="size">アイコンの大きさ。</param>
        /// <returns>アイコン（呼び出し側で破棄する）。取得できない場合は null。</returns>
        public static Icon GetIconByExtension(string extension, FileIconSize size)
        {
            ThrowIfNullOrEmpty(extension, "extension");
            return LoadIcon("file" + (extension[0] == '.' ? string.Empty : ".") + extension, size, true);
        }

        /// <summary>
        /// Windows のシェルからアイコンを取得します。
        /// </summary>
        /// <param name="path">ファイルまたはフォルダのパス。</param>
        /// <param name="size">アイコンの大きさ。</param>
        /// <param name="byNameOnly">ファイルを調べずに、名前（拡張子）だけで取得する場合は true。</param>
        /// <returns>アイコン。取得できない場合は null。</returns>
        protected static Icon LoadIcon(string path, FileIconSize size, bool byNameOnly)
        {
            ThrowIfNullOrEmpty(path, "path");

            uint flags = NativeMethods.SHGFI_ICON | (size == FileIconSize.Small ? NativeMethods.SHGFI_SMALLICON : NativeMethods.SHGFI_LARGEICON);
            if (byNameOnly)
            {
                flags |= NativeMethods.SHGFI_USEFILEATTRIBUTES;
            }

            var info = new NativeMethods.SHFILEINFO();
            IntPtr result = NativeMethods.SHGetFileInfo(path, NativeMethods.FILE_ATTRIBUTE_NORMAL, ref info, (uint)Marshal.SizeOf(typeof(NativeMethods.SHFILEINFO)), flags);
            if (result == IntPtr.Zero || info.hIcon == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                // FromHandle のアイコンはハンドルを解放しないので、複製してから元のハンドルを解放する
                using (Icon icon = Icon.FromHandle(info.hIcon))
                {
                    return (Icon)icon.Clone();
                }
            }
            finally
            {
                NativeMethods.DestroyIcon(info.hIcon);
            }
        }

        private static void ThrowIfNull(object value, string paramName)
        {
            if (value == null)
            {
                throw new ArgumentNullException(paramName);
            }
        }

        private static void ThrowIfNullOrEmpty(string value, string paramName)
        {
            ThrowIfNull(value, paramName);
            if (value.Length == 0)
            {
                throw new ArgumentException("空文字列は指定できません。", paramName);
            }
        }

        /// <summary>
        /// Win32 API の宣言です。
        /// </summary>
        private class NativeMethods
        {
            public const uint FILE_ATTRIBUTE_NORMAL = 0x00000080;
            public const uint SHGFI_LARGEICON = 0x00000000;
            public const uint SHGFI_SMALLICON = 0x00000001;
            public const uint SHGFI_USEFILEATTRIBUTES = 0x00000010;
            public const uint SHGFI_ICON = 0x00000100;

            [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHGetFileInfoW")]
            public static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

            [DllImport("user32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool DestroyIcon(IntPtr hIcon);

#pragma warning disable 0649

            /// <summary>
            /// Win32 の SHFILEINFOW 構造体です。
            /// </summary>
            [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
            public struct SHFILEINFO
            {
                public IntPtr hIcon;
                public int iIcon;
                public uint dwAttributes;

                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
                public string szDisplayName;

                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
                public string szTypeName;
            }

#pragma warning restore 0649
        }
    }

    /// <summary>
    /// 取得するアイコンの大きさを表します。
    /// </summary>
    public enum FileIconSize
    {
        /// <summary>
        /// 小さいアイコン（標準は 16 × 16）です。
        /// </summary>
        Small = 0,

        /// <summary>
        /// 大きいアイコン（標準は 32 × 32）です。
        /// </summary>
        Large = 1
    }
}
