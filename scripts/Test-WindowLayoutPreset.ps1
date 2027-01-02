# WindowLayoutPreset（プリセットに従ったウィンドウの移動）の配置、プリセット名と書式の誤りの扱い、対話での操作を確認する。
# ウィンドウを表示するので、Windows のデスクトップがある環境で実行する。
# プリセットは実際の保存先（%USERPROFILE%\.windowlayoutpreset）に重複しない名前で作り、最後に削除する
param(
    [string]$ExePath = (Join-Path $PSScriptRoot '..\app\WindowLayoutPreset\bin\Release\WindowLayoutPreset.exe')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -Namespace WindowLayoutPresetTest -Name Native -MemberDefinition @'
[DllImport("user32.dll")]
[return: MarshalAs(UnmanagedType.Bool)]
public static extern bool ShowWindow(IntPtr window, int command);
[DllImport("user32.dll")]
public static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
'@
# 起動したアプリの日本語の出力が文字化けしないよう、コンソールの文字コードを UTF-8 にする
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$ExePath = (Resolve-Path -LiteralPath $ExePath).ProviderPath
$null = [System.Reflection.Assembly]::LoadFrom((Join-Path (Split-Path -Parent $ExePath) 'CommonUtil.dll'))
$failed = $false

function Write-Result([string]$Name, [bool]$Passed) {
    if ($Passed) { Write-Host "OK: $Name"; return }
    Write-Host "::error::WindowLayoutPreset: $Name"
    $script:failed = $true
}

function Test-Equal([string]$Name, $Expected, $Actual) {
    $passed = "$Expected" -ceq "$Actual"
    if (-not $passed) { Write-Host "期待: $Expected / 実際: $Actual" }
    Write-Result $Name $passed
}

# 引数のタイトルごとにウィンドウを表示するプログラムを起動し、ウィンドウがすべて表示されるまで待つ
function Start-Target([string]$Name, [string[]]$Titles) {
    $path = Join-Path $script:root "$Name.exe"
    if (-not (Test-Path -LiteralPath $path)) { Copy-Item -LiteralPath $script:targetExe -Destination $path }
    $script:processes += Start-Process -FilePath $path -ArgumentList $Titles -PassThru
    foreach ($title in $Titles) { $null = Find-Window $title }
}

function Find-Window([string]$Title) {
    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    while ($watch.Elapsed.TotalSeconds -lt 15) {
        $item = [CommonUtil.WindowHandleUtility]::GetWindows() | Where-Object { $_.Title -ceq $Title } | Select-Object -First 1
        if ($item) { return $item.Handle }
        Start-Sleep -Milliseconds 50
    }
    throw "ウィンドウ「$Title」がありません。"
}

# ウィンドウの位置と大きさ（X,Y,幅,高さ）
function Get-Bounds([string]$Title) {
    $rect = [CommonUtil.WindowHandleUtility]::GetWindowRect((Find-Window $Title))
    return "$($rect.Left),$($rect.Top),$($rect.Width),$($rect.Height)"
}

# 並べる順番はウィンドウの重なりの順番によるので、位置は並べ替えて比べる
function Get-AllBounds([string[]]$Titles) {
    return @($Titles | ForEach-Object { Get-Bounds $_ } | Sort-Object) -join ' '
}

function Set-Preset([string]$Name, [string[]]$Lines) {
    $path = Join-Path $script:presetDir "$Name.txt"
    $script:presetPaths += $path
    [System.IO.File]::WriteAllLines($path, $Lines)
}

function Start-App([string]$Arguments) {
    $info = New-Object System.Diagnostics.ProcessStartInfo $ExePath, $Arguments
    $info.UseShellExecute = $false
    $info.RedirectStandardInput = $true
    $info.RedirectStandardOutput = $true
    $info.StandardOutputEncoding = [System.Text.Encoding]::UTF8
    $process = [System.Diagnostics.Process]::Start($info)
    $script:processes += $process
    return $process
}

# アプリの終了を待ち、残りの出力を返す
function Wait-App($Process) {
    $Process.StandardInput.Close()
    $text = $Process.StandardOutput.ReadToEnd()
    if (-not $Process.WaitForExit(10000)) { throw 'アプリが終了しません。' }
    return $text
}

function Invoke-App([string]$Arguments) {
    return Wait-App (Start-App $Arguments)
}

# 引数なしで起動し、入力を求められるまでの出力を返す
function Read-Prompt($Process) {
    $lines = @()
    while (($line = $Process.StandardOutput.ReadLine()) -ne $null) {
        $lines += $line
        if ($line -ceq '適用したいプリセット名を入力:') { return $lines }
    }
    throw 'プリセット名の入力を求められません。'
}

$id = [Guid]::NewGuid().ToString('N')
$root = (New-Item -ItemType Directory -Path (Join-Path ([System.IO.Path]::GetTempPath()) "WindowLayoutPresetTest_$id")).FullName
$presetDir = Join-Path ([Environment]::GetFolderPath('UserProfile')) '.windowlayoutpreset'
$presetDirExists = Test-Path -LiteralPath $presetDir
$presetPaths = @()
$processes = @()
try {
    # タイトルが Fixed で始まるウィンドウは、位置の変更を受け付けない
    $targetExe = Join-Path $root 'target.exe'
    Add-Type -OutputAssembly $targetExe -OutputType WindowsApplication -ReferencedAssemblies System.Windows.Forms, System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
public class TargetForm : Form
{
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x46 && Visible && Text.StartsWith("Fixed"))
        {
            int offset = IntPtr.Size * 2 + 16;
            Marshal.WriteInt32(m.LParam, offset, Marshal.ReadInt32(m.LParam, offset) | 2);
        }
        base.WndProc(ref m);
    }
}
public class TargetProgram
{
    [STAThread]
    public static void Main(string[] titles)
    {
        for (int i = 0; i < titles.Length; i++)
        {
            new TargetForm { Text = titles[i], StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(300 + i * 30, 300 + i * 30, 250, 200) }.Show();
        }
        Application.Run();
    }
}
'@

    # 保存先のフォルダが無ければ作成し、プリセットが無ければパスを表示する
    $output = Invoke-App "missing_$id"
    Test-Equal '保存先のフォルダを作成する' 'True' (Test-Path -LiteralPath $presetDir)
    Test-Equal 'プリセットが無い場合' "プロファイルが見つかりません: $presetDir\missing_$id.txt" $output.Trim()

    Start-Target 'WlpTargetA' 'Doc-A1', 'Doc-A2', 'Doc-A3', 'Other-A'
    Start-Target 'WlpTargetB' 'Doc-B', 'Fixed-B'

    # 通常の配置（大文字・小文字の違い、空白、無視する行、不正な行を含む）
    $null = [WindowLayoutPresetTest.Native]::ShowWindow((Find-Window 'Doc-A1'), 6)
    $null = [WindowLayoutPresetTest.Native]::ShowWindow((Find-Window 'Doc-A2'), 3)
    Set-Preset "normal_$id" '# WlpTargetA,,1,1,1,1', '', 'WlpTargetA,Doc,1,1', 'WlpTargetA,Doc,abc,200,0,0', 'WlpTargetA,Doc,260,210,0,0,grid,x',
        ' wlptargeta , doc ,260, 210,10,20'
    $output = Invoke-App "normal_$id"
    Test-Equal '複数のウィンドウを 20 ずつずらす（最小化・最大化も元に戻す）' '10,20,260,210 30,40,260,210 50,60,260,210' (Get-AllBounds 'Doc-A1', 'Doc-A2', 'Doc-A3')
    Test-Equal 'タイトルが一致しないウィンドウは移動しない' '390,390,250,200' (Get-Bounds 'Other-A')
    Test-Equal 'プロセス名が一致しないウィンドウは移動しない' '300,300,250,200' (Get-Bounds 'Doc-B')
    Test-Equal '数値が正しくない行だけを警告する' '警告: 4 行目の数値が正しくないため、この行を無視します。|警告: 5 行目の数値が正しくないため、この行を無視します。|移動処理開始:  wlptargeta , doc ,260, 210,10,20' `
        (@($output -split "`r`n" | Where-Object { $_ -match '^(警告|移動処理開始)' }) -join '|')
    foreach ($title in 'Doc-A1', 'Doc-A2', 'Doc-A3') { Write-Result "移動完了の表示（$title）" ($output.Contains("移動完了: [wlptargeta] $title`r`n")) }

    # グリッド配置（タイトルの指定が空なら、プロセスのすべてのウィンドウ）
    Set-Preset "grid_$id" 'WlpTargetA,,200,150,5,10,grid,405'
    $null = Invoke-App "grid_$id"
    Test-Equal 'グリッドに並べて折り返す' '205,10,200,150 205,160,200,150 5,10,200,150 5,160,200,150' (Get-AllBounds 'Doc-A1', 'Doc-A2', 'Doc-A3', 'Other-A')

    # 移動できないウィンドウ
    Set-Preset "fixed_$id" 'WlpTargetB,Fixed,250,200,0,0', 'WlpTargetB,Doc,250,200,15,25'
    $output = Invoke-App "fixed_$id"
    $retry = 1..3 | ForEach-Object { "リトライ中 ($_/3): WlpTargetB / Fixed-B" }
    Test-Equal '3 回まで再試行し、失敗しても次の行を続ける' (@('移動処理開始: WlpTargetB,Fixed,250,200,0,0') + $retry + '移動失敗: WlpTargetB / Fixed-B', '移動処理開始: WlpTargetB,Doc,250,200,15,25', '移動完了: [WlpTargetB] Doc-B' -join '|') `
        ($output.Trim() -replace "`r`n", '|')
    Test-Equal '次の行のウィンドウを移動する' '15,25,250,200' (Get-Bounds 'Doc-B')

    # 保存先のフォルダの外にあるプリセット
    $outside = Join-Path $root 'outside.txt'
    [System.IO.File]::WriteAllLines($outside, [string[]]@('WlpTargetB,Doc,250,200,100,100'))
    $relative = $root.Substring([System.IO.Path]::GetPathRoot($root).Length) + '\outside'
    $up = '..\' * $presetDir.Split('\').Count
    $message = 'プリセット名が正しくありません。フォルダやドライブは指定できません。'
    foreach ($name in "$root\outside", ($up + $relative), ($up + $relative).Replace('\', '/'), "normal_${id}:x", 'C:outside') {
        Test-Equal "プリセット名「$($name.Replace($root, '...'))」を拒否する" $message (Invoke-App "`"$name`"").Trim()
    }

    # 対話での操作。入力を待っている間に開いたウィンドウも移動し、閉じたウィンドウは無視する
    $app = Start-App ''
    $lines = Read-Prompt $app
    Write-Result 'ウィンドウの一覧を表示する' ($lines -ccontains 'WlpTargetB,Doc-B,250,200,15,25')
    Write-Result 'プリセットの一覧を表示する' ($lines -ccontains "  - grid_$id")
    Start-Target 'WlpTargetB' 'Doc-New'
    $null = [WindowLayoutPresetTest.Native]::SendMessage((Find-Window 'Doc-B'), 0x10, [IntPtr]::Zero, [IntPtr]::Zero)
    Set-Preset "new_$id" 'WlpTargetB,Doc,240,180,40,50'
    $app.StandardInput.WriteLine("new_$id")
    $output = Wait-App $app
    Test-Equal '一覧の表示後に開いたウィンドウを移動する' '40,50,240,180' (Get-Bounds 'Doc-New')
    Test-Equal '一覧の表示後に閉じたウィンドウは無視する' "移動処理開始: WlpTargetB,Doc,240,180,40,50|移動完了: [WlpTargetB] Doc-New|完了しました。Enterで終了します。" ($output.Trim() -replace "`r`n", '|')

    $app = Start-App ''
    $null = Read-Prompt $app
    $app.StandardInput.WriteLine("$root\outside")
    Test-Equal '入力したプリセット名も拒否する' "$message|完了しました。Enterで終了します。" ((Wait-App $app).Trim() -replace "`r`n", '|')

    $app = Start-App ''
    $null = Read-Prompt $app
    $app.StandardInput.WriteLine('')
    Test-Equal '空の入力では何もせずに終了する' '' (Wait-App $app)
}
finally {
    foreach ($process in $processes) {
        if (-not $process.HasExited) { $process.Kill(); $null = $process.WaitForExit(10000) }
    }
    foreach ($path in $presetPaths) { Remove-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue }
    # 元から無かった場合だけ、空になった保存先のフォルダを削除する
    if (-not $presetDirExists -and (Test-Path -LiteralPath $presetDir) -and @(Get-ChildItem -LiteralPath $presetDir -Force).Count -eq 0) {
        Remove-Item -LiteralPath $presetDir -Force
    }
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
}

if ($failed) { exit 1 }
exit 0
