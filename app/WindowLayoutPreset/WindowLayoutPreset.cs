using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using CommonUtil;

[assembly: AssemblyTitle("WindowLayoutPreset")]
[assembly: AssemblyProduct("WindowLayoutPreset")]
[assembly: ComVisible(false)]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace WindowLayoutPreset
{
    /// <summary>
    /// 保存したプリセットに従って、ウィンドウの位置と大きさを並べ替えるコンソール アプリケーションです。
    /// </summary>
    public class Program
    {
        private const int MaxRetries = 3;
        private const int RestoreWait = 100;
        private const int RetryWait = 200;
        private const int ExitWait = 3000;
        private const string UnknownProcessName = "(unknown)";

        /// <summary>
        /// アプリケーションの入口です。
        /// </summary>
        /// <param name="args">適用するプリセットの名前（省略すると一覧を表示して入力を求める）。</param>
        public static void Main(string[] args)
        {
            try
            {
                string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".windowlayoutpreset");
                Directory.CreateDirectory(directory);

                if (args.Length > 0)
                {
                    ApplyPreset(directory, args[0]);
                    return;
                }

                Console.WriteLine();
                ShowCurrentWindows();
                ShowPresetList(directory);
                Console.WriteLine();
                Console.WriteLine("適用したいプリセット名を入力:");
                string name = Console.ReadLine();
                if (!string.IsNullOrEmpty(name))
                {
                    ApplyPreset(directory, name);
                    Console.WriteLine("完了しました。Enterで終了します。");
                    Console.ReadLine();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("エラーが発生しました: " + ex.Message);
                Console.ReadLine();
            }
        }

        private static void ShowCurrentWindows()
        {
            Console.WriteLine("--- 現在のウィンドウ情報 ---");
            Console.WriteLine("プロセス名,ウィンドウ名,Size_W,Size_H,Pos_X,Pos_Y");
            foreach (WindowHandleItem window in WindowHandleUtility.GetWindows())
            {
                WindowRect rect = WindowHandleUtility.GetWindowRect(window.Handle);
                Console.WriteLine("{0},{1},{2},{3},{4},{5}", GetProcessName(window), window.Title, rect.Width, rect.Height, rect.Left, rect.Top);
            }
        }

        private static void ShowPresetList(string directory)
        {
            Console.WriteLine();
            Console.WriteLine();
            Console.WriteLine();
            Console.WriteLine("=== 保存済みのプリセット一覧 ===");
            string[] files = Directory.GetFiles(directory, "*.txt");
            if (files.Length == 0)
            {
                Console.WriteLine("(プリセットが見つかりません。パス: " + directory + ")");
            }

            foreach (string file in files)
            {
                Console.WriteLine("  - " + Path.GetFileNameWithoutExtension(file));
            }

            Console.WriteLine("================================");
        }

        private static void ApplyPreset(string directory, string name)
        {
            // 保存先のフォルダの外にあるファイルを読まないよう、区切り文字（\ と /）とドライブ・代替ストリームの指定（:）を拒否する
            if (name.IndexOfAny(new[] { '\\', '/', ':' }) >= 0)
            {
                ShowInvalidName();
                return;
            }

            string path = Path.Combine(directory, name + ".txt");
            if (!File.Exists(path))
            {
                Console.WriteLine("プロファイルが見つかりません: " + path);
                Thread.Sleep(ExitWait);
                return;
            }

            // CON などのデバイス名は、フォルダの中のファイルではなくデバイスとして扱われる
            if (!string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)), Path.GetFullPath(directory), StringComparison.OrdinalIgnoreCase))
            {
                ShowInvalidName();
                return;
            }

            string[] lines = File.ReadAllLines(path);

            // 一覧を表示した後に開閉されたウィンドウを反映するため、適用の直前に取得する
            IList<WindowHandleItem> windows = WindowHandleUtility.GetWindows();
            for (int i = 0; i < lines.Length; i++)
            {
                bool isInvalid;
                PresetEntry entry = PresetEntry.Parse(lines[i], out isInvalid);
                if (isInvalid)
                {
                    Console.WriteLine("警告: {0} 行目の数値が正しくないため、この行を無視します。", i + 1);
                }
                else if (entry != null)
                {
                    Console.WriteLine("移動処理開始: " + lines[i]);
                    ApplyEntry(entry, windows);
                }
            }

            Thread.Sleep(ExitWait);
        }

        private static void ShowInvalidName()
        {
            Console.WriteLine("プリセット名が正しくありません。フォルダやドライブは指定できません。");
            Thread.Sleep(ExitWait);
        }

        private static void ApplyEntry(PresetEntry entry, IList<WindowHandleItem> windows)
        {
            int x = entry.X;
            int y = entry.Y;
            foreach (WindowHandleItem window in windows)
            {
                if (!entry.IsMatch(GetProcessName(window), window.Title) || !MoveWindow(entry, window, x, y))
                {
                    continue;
                }

                // 同じ指定に複数のウィンドウが該当する場合は、次の位置をずらす
                if (!entry.IsGrid)
                {
                    x += 20;
                    y += 20;
                    continue;
                }

                x += entry.Width;
                if (x + entry.Width > entry.GridMaxX)
                {
                    x = entry.X;
                    y += entry.Height;
                }
            }
        }

        private static bool MoveWindow(PresetEntry entry, WindowHandleItem window, int x, int y)
        {
            for (int i = 0; ; i++)
            {
                if (WindowHandleUtility.RestoreWindow(window.Handle))
                {
                    Thread.Sleep(RestoreWait);
                }

                WindowHandleUtility.SetWindowBounds(window.Handle, x, y, entry.Width, entry.Height);
                if (IsMoved(window.Handle, x, y))
                {
                    Console.WriteLine("移動完了: [{0}] {1}", entry.ProcessName, window.Title);
                    return true;
                }

                if (i == MaxRetries)
                {
                    Console.WriteLine("移動失敗: {0} / {1}", entry.ProcessName, window.Title);
                    return false;
                }

                Console.WriteLine("リトライ中 ({0}/{1}): {2} / {3}", i + 1, MaxRetries, entry.ProcessName, window.Title);
                Thread.Sleep(RetryWait);
            }
        }

        private static bool IsMoved(IntPtr handle, int x, int y)
        {
            WindowRect rect = WindowHandleUtility.GetWindowRect(handle);

            // 閉じられたウィンドウの範囲はすべて 0 になるため、(0, 0) への移動の成功と区別する
            return WindowHandleUtility.IsHandleValid(handle)
                && Math.Abs((long)rect.Left - x) <= 1
                && Math.Abs((long)rect.Top - y) <= 1;
        }

        private static string GetProcessName(WindowHandleItem window)
        {
            return window.ProcessName.Length == 0 ? UnknownProcessName : window.ProcessName;
        }
    }

    /// <summary>
    /// プリセットの 1 行分の指定です。
    /// </summary>
    public class PresetEntry
    {
        private string titlePart;

        /// <summary>
        /// 対象のプロセス名を取得します。
        /// </summary>
        public string ProcessName { get; private set; }

        /// <summary>
        /// 幅を取得します。
        /// </summary>
        public int Width { get; private set; }

        /// <summary>
        /// 高さを取得します。
        /// </summary>
        public int Height { get; private set; }

        /// <summary>
        /// 最初のウィンドウの左端の X 座標を取得します。
        /// </summary>
        public int X { get; private set; }

        /// <summary>
        /// 最初のウィンドウの上端の Y 座標を取得します。
        /// </summary>
        public int Y { get; private set; }

        /// <summary>
        /// グリッド配置かどうかを取得します。
        /// </summary>
        public bool IsGrid { get; private set; }

        /// <summary>
        /// グリッド配置で右端が超えてはいけない X 座標を取得します。
        /// </summary>
        public int GridMaxX { get; private set; }

        /// <summary>
        /// プリセットの 1 行を読み取ります。
        /// </summary>
        /// <param name="line">プリセットの行。</param>
        /// <param name="isInvalid">数値が正しくない場合は true。</param>
        /// <returns>読み取った指定。空行・コメントなどの無視する行と、数値が正しくない行は null。</returns>
        public static PresetEntry Parse(string line, out bool isInvalid)
        {
            isInvalid = false;
            if (line.StartsWith("#", StringComparison.Ordinal))
            {
                return null;
            }

            string[] parts = line.Split(',');
            if (parts.Length < 6)
            {
                return null;
            }

            int width;
            int height;
            int x;
            int y;
            int gridMaxX = 0;
            bool isGrid = parts.Length == 8 && parts[6] == "grid";
            if (!int.TryParse(parts[2], out width)
                || !int.TryParse(parts[3], out height)
                || !int.TryParse(parts[4], out x)
                || !int.TryParse(parts[5], out y)
                || (isGrid && !int.TryParse(parts[7], out gridMaxX)))
            {
                isInvalid = true;
                return null;
            }

            var entry = new PresetEntry();
            entry.ProcessName = parts[0].Trim();
            entry.titlePart = parts[1].Trim();
            entry.Width = width;
            entry.Height = height;
            entry.X = x;
            entry.Y = y;
            entry.IsGrid = isGrid;
            entry.GridMaxX = gridMaxX;
            return entry;
        }

        /// <summary>
        /// ウィンドウがこの指定の対象かどうかを判定します。
        /// </summary>
        /// <param name="processName">ウィンドウのプロセス名。</param>
        /// <param name="title">ウィンドウのタイトル。</param>
        /// <returns>対象の場合は true。</returns>
        public bool IsMatch(string processName, string title)
        {
            return string.Equals(processName, ProcessName, StringComparison.OrdinalIgnoreCase)
                && title.IndexOf(titlePart, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
