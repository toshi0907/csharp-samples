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
function Measure-Run([string]$Label, [string]$Path, [bool]$Engine) {
    $w = [Diagnostics.Stopwatch]::StartNew()
    if ($Engine) {
        $s = New-Object PathFinder.PathSearch $Path, 'notepad.exe'
        [Bench]::CancelAfter($s, 20000); $null = $s.Run(); $n = $s.ScannedCount
    } else { $n = [Bench]::Single($Path, 20000) }
    $t = $w.Elapsed.TotalSeconds
    Write-Host ('{0} {1}: {2:N0} items {3:F2} s {4:N0}/s' -f $Label, $Path, $n, $t, ($n / $t))
}
Measure-Run 'single 1st' 'C:\Program Files (x86)' $false
Measure-Run 'engine 1st' 'C:\Program Files' $true
Measure-Run 'engine 2nd' 'C:\Program Files' $true
Measure-Run 'single 2nd' 'C:\Program Files' $false
Measure-Run 'engine 3rd' 'C:\Program Files' $true
