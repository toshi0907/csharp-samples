# 一時的な計測用（計測後に削除する）
$ErrorActionPreference = 'Stop'
$null = [System.Reflection.Assembly]::LoadFrom((Resolve-Path (Join-Path $PSScriptRoot '..\app\PathFinder\bin\Release\PathFinder.exe')).ProviderPath)
Add-Type -TypeDefinition @"
using System; using System.IO; using System.Collections.Generic; using System.Diagnostics; using System.Threading.Tasks;
public class Bench {
  public static void CancelAfter(object search, int ms) { Task.Delay(ms).ContinueWith(t => search.GetType().GetMethod("Cancel").Invoke(search, null)); }
  public static long Single(string root, int ms) {
    var w = Stopwatch.StartNew(); long n = 0; var s = new Stack<string>(); s.Push(root);
    while (s.Count > 0 && w.ElapsedMilliseconds < ms) {
      try { foreach (var i in new DirectoryInfo(s.Pop()).EnumerateFileSystemInfos()) { n++;
        if ((i.Attributes & FileAttributes.Directory) != 0 && (i.Attributes & FileAttributes.ReparsePoint) == 0) s.Push(i.FullName); } }
      catch (Exception) { }
    } return n; } }
"@
Write-Host "CPU: $([Environment]::ProcessorCount)"

function Measure-Run([string]$Label, [string]$Path, [int]$Threads) {
    $w = [Diagnostics.Stopwatch]::StartNew()
    if ($Threads) {
        $s = New-Object PathFinder.PathSearch $Path, 'notepad.exe'
        $s.ThreadCount = $Threads
        [Bench]::CancelAfter($s, 15000); $null = $s.Run(); $n = $s.ScannedCount
    } else { $n = [Bench]::Single($Path, 15000) }
    $t = $w.Elapsed.TotalSeconds
    Write-Host ('{0} threads={1} {2}: {3:N0} items {4:F2} s {5:N0}/s' -f $Label, $Threads, $Path, $n, $t, ($n / $t))
}
# 構成の似たフォルダ（Python の各バージョン）を 1 つずつ割り当てる。threads=0 は .NET の列挙を 1 スレッドで行う
$dirs = @(Get-ChildItem 'C:\hostedtoolcache\windows\Python', 'C:\hostedtoolcache\windows\go' -Directory | ForEach-Object { $_.FullName })
$modes = 0, 8, 32, 16
for ($i = 0; $i -lt $dirs.Count; $i++) { Measure-Run 'cold' $dirs[$i] $modes[$i % 4] }
foreach ($round in 1..3) { foreach ($m in 0, 1, 4, 8, 16, 32) { Measure-Run "warm$round" $dirs[0] $m } }
