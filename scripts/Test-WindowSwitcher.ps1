# WindowSwitcher（ウィンドウの切り替え）の一覧の表示・切り替えと、設定ファイル・終了の扱いを確認する。
# ウィンドウを表示するので、Windows のデスクトップがある環境で実行する
param(
    [string]$ExePath = (Join-Path $PSScriptRoot '..\app\WindowSwitcher\bin\Release\WindowSwitcher.exe')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -Namespace WindowSwitcherTest -Name Native -MemberDefinition @'
[DllImport("user32.dll", CharSet = CharSet.Unicode)]
public static extern IntPtr FindWindow(string className, string windowName);
[DllImport("user32.dll")]
public static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
[DllImport("user32.dll")]
[return: MarshalAs(UnmanagedType.Bool)]
public static extern bool IsWindowVisible(IntPtr window);
[DllImport("user32.dll")]
public static extern int GetWindowLong(IntPtr window, int index);
[DllImport("user32.dll")]
[return: MarshalAs(UnmanagedType.Bool)]
public static extern bool ShowWindow(IntPtr window, int command);
[DllImport("user32.dll", CharSet = CharSet.Unicode)]
[return: MarshalAs(UnmanagedType.Bool)]
public static extern bool SetWindowText(IntPtr window, string text);
[DllImport("user32.dll")]
public static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
[DllImport("user32.dll")]
public static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
'@
$ExePath = (Resolve-Path -LiteralPath $ExePath).ProviderPath
$null = [System.Reflection.Assembly]::LoadFrom((Join-Path (Split-Path -Parent $ExePath) 'CommonUtil.dll'))
$null = [System.Reflection.Assembly]::LoadFrom($ExePath)
$failed = $false

# ウィンドウはこのスレッドで表示するので、待っている間もメッセージを処理する
function Start-Pumping([int]$Milliseconds) {
    $pumpWatch = [System.Diagnostics.Stopwatch]::StartNew()
    do {
        [System.Windows.Forms.Application]::DoEvents()
        Start-Sleep -Milliseconds 10
    } while ($pumpWatch.ElapsedMilliseconds -lt $Milliseconds)
}

function Wait-Until([scriptblock]$Condition, [int]$Seconds = 15) {
    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    while ($watch.Elapsed.TotalSeconds -lt $Seconds) {
        if (& $Condition) { return $true }
        Start-Pumping 50
    }
    return $false
}

function Write-Result([string]$Name, [bool]$Passed) {
    if ($Passed) { Write-Host "OK: $Name"; return }
    Write-Host "::error::WindowSwitcher: $Name"
    $script:failed = $true
}

function Test-Equal([string]$Name, $Expected, $Actual) {
    $passed = "$Expected" -ceq "$Actual"
    if (-not $passed) { Write-Host "期待: $Expected / 実際: $Actual" }
    Write-Result $Name $passed
}

# 指定した状態になるまで待ち、ならなければ最後の状態を表示する
function Test-Wait([string]$Name, $Expected, [scriptblock]$Actual) {
    $null = Wait-Until { "$(& $Actual)" -ceq "$Expected" }
    Test-Equal $Name $Expected (& $Actual)
}

function Find-Window([string]$Title) {
    $script:found = [IntPtr]::Zero
    $null = Wait-Until { $script:found = [WindowSwitcherTest.Native]::FindWindow([NullString]::Value, $Title); $script:found -ne [IntPtr]::Zero }
    if ($script:found -eq [IntPtr]::Zero) { throw "ウィンドウ「$Title」がありません。" }
    return $script:found
}

# 直前に入力したプロセスだけがほかのウィンドウをアクティブにできるので、割り当ての無いキーを入力する
function Send-DummyKey {
    [WindowSwitcherTest.Native]::keybd_event(0xE8, 0, 0, [UIntPtr]::Zero)
    [WindowSwitcherTest.Native]::keybd_event(0xE8, 0, 2, [UIntPtr]::Zero)
}

function Set-Active([IntPtr]$Window) {
    $activated = Wait-Until {
        if ([CommonUtil.WindowHandleUtility]::GetActiveWindowHandle() -eq $Window) { return $true }
        Send-DummyKey
        $null = [CommonUtil.WindowHandleUtility]::ActivateWindow($Window)
        return $false
    }
    if (-not $activated) { throw 'ウィンドウをアクティブにできません。' }
}

function Get-Buttons {
    return @($script:form.Controls.Find('ButtonPanel', $true)[0].Controls | Where-Object { $_.Visible })
}

# 表示しているボタンのタイトル（太字のボタンには * を付ける）。順番は問わない
function Get-ButtonText {
    if (-not $script:form.Visible) { return '(非表示)' }
    return @(Get-Buttons | ForEach-Object { $_.AccessibleName + $(if ($_.Font.Bold) { '*' }) } | Sort-Object) -join '|'
}

# 一覧の左端・下端・幅が、対象のウィンドウの上端に合っているか
function Test-Position([IntPtr]$Window) {
    $rect = [CommonUtil.WindowHandleUtility]::GetWindowRect($Window)
    return $script:form.Visible -and $script:form.Left -eq $rect.Left -and $script:form.Bottom -eq $rect.Top -and $script:form.Width -eq $rect.Width
}

function Start-Target([string]$Name, [string[]]$Titles) {
    $path = Join-Path $script:root "$Name.exe"
    if (-not (Test-Path -LiteralPath $path)) { Copy-Item -LiteralPath $script:targetExe -Destination $path }
    $script:processes += Start-Process -FilePath $path -ArgumentList $Titles -PassThru
}

# 設定を書き換えたアプリを起動する
function Start-App([scriptblock]$Edit) {
    $configPath = "$script:exe.config"
    [xml]$config = Get-Content -LiteralPath $configPath -Encoding UTF8
    & $Edit $config.configuration.appSettings.SelectSingleNode('add')
    $config.Save($configPath)
    $script:app = Start-Process -FilePath $script:exe -PassThru
    $script:processes += $script:app
}

# 起動したアプリの、指定した種類・タイトルのウィンドウが表示されているか
function Test-AppWindow([string]$ClassName) {
    $class = if ($ClassName) { $ClassName } else { [NullString]::Value }
    $window = [WindowSwitcherTest.Native]::FindWindow($class, 'WindowSwitcher')
    $processId = [uint32]0
    if ($window -ne [IntPtr]::Zero) { $null = [WindowSwitcherTest.Native]::GetWindowThreadProcessId($window, [ref]$processId) }
    return $processId -eq $script:app.Id -and [WindowSwitcherTest.Native]::IsWindowVisible($window)
}

$root = Join-Path ([System.IO.Path]::GetTempPath()) ('WindowSwitcherTest_' + [Guid]::NewGuid().ToString('N'))
$root = (New-Item -ItemType Directory -Path $root).FullName
$processes = @()
$form = $null
try {
    # 設定の読み取り
    foreach ($case in @(
        @('Code', 'Code'), @('', 'Code'), @($null, 'Code'), @(' ; .exe;', 'Code'),
        @(' Code ; notepad.EXE;;a.b ', 'Code|notepad|a.b'))) {
        Test-Equal "プロセス名の設定「$($case[0])」" $case[1] ([WindowSwitcher.SwitcherSettings]::ParseProcessNames($case[0]) -join '|')
    }

    # 引数のタイトルごとにウィンドウを表示する、対象アプリの代わりのプログラム
    $targetExe = Join-Path $root 'target.exe'
    Add-Type -OutputAssembly $targetExe -OutputType WindowsApplication -ReferencedAssemblies System.Windows.Forms, System.Drawing -TypeDefinition @'
using System.Drawing;
using System.Windows.Forms;
public class TargetProgram
{
    [System.STAThread]
    public static void Main(string[] titles)
    {
        for (int i = 0; i < titles.Length; i++)
        {
            var form = new Form { Text = titles[i], StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(100 + i * 20, 200 + i * 20, 500, 200) };
            form.Show();
        }
        Application.Run();
    }
}
'@
    Start-Target 'WsTargetA' 'A1&x', 'A2'
    Start-Target 'WsTargetB' 'B1'
    Start-Target 'WsOther' 'Other'
    $a1 = Find-Window 'A1&x'
    $a2 = Find-Window 'A2'
    $b1 = Find-Window 'B1'
    $other = Find-Window 'Other'

    Set-Active $other
    $form = New-Object WindowSwitcher.FormWindowSwitcher (, [string[]]@('wstargeta', 'WsTargetB'))
    $form.Show()
    Start-Pumping 500
    Test-Equal '対象アプリがアクティブでなければ表示しない' 'False' $form.Visible

    # 表示と切り替え
    Set-Active $a1
    Test-Wait '同じアプリのウィンドウだけを表示し、アクティブなものを強調する' 'A1&x*|A2' { Get-ButtonText }
    Test-Wait '対象のウィンドウの上端と幅に合わせる' 'True' { Test-Position $a1 }
    $bmp = New-Object System.Drawing.Bitmap 560, 190; $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen(80, 80, 0, 0, $bmp.Size); $ms = New-Object System.IO.MemoryStream; $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); Write-Host ('PNG:one:' + [Convert]::ToBase64String($ms.ToArray()))
    Test-Equal '1 行の高さ' '28' $form.Height
    Test-Equal '表示してもフォーカスを奪わない' $a1 ([CommonUtil.WindowHandleUtility]::GetActiveWindowHandle())
    Test-Equal '最前面に表示する' '8' ([WindowSwitcherTest.Native]::GetWindowLong($form.Handle, -20) -band 8)
    Send-DummyKey
    (Get-Buttons | Where-Object { $_.AccessibleName -eq 'A2' }).PerformClick()
    Test-Wait 'ボタンでウィンドウを切り替える' 'A1&x|A2*' { Get-ButtonText }
    Test-Wait '切り替えたウィンドウに合わせる' 'True' { Test-Position $a2 }
    $null = [WindowSwitcherTest.Native]::ShowWindow($a1, 6)
    Start-Pumping 300
    Send-DummyKey
    (Get-Buttons | Where-Object { $_.AccessibleName -eq 'A1&x' }).PerformClick()
    Test-Wait '最小化されたウィンドウを元に戻す' 'True' { Test-Position $a1 }
    Set-Active $b1
    Test-Wait 'ほかの対象アプリのウィンドウは混ぜない' 'B1*' { Get-ButtonText }
    Set-Active $other
    Test-Wait '対象アプリ以外がアクティブになれば隠す' '(非表示)' { Get-ButtonText }

    # 画面の上端との間に収まらない場合
    Set-Active $a2
    Test-Wait '再び表示する' 'A1&x|A2*' { Get-ButtonText }
    $null = [WindowSwitcherTest.Native]::ShowWindow($a2, 3)
    Test-Wait '最大化されていれば表示しない' '(非表示)' { Get-ButtonText }
    $null = [WindowSwitcherTest.Native]::ShowWindow($a2, 9)
    Test-Wait '元の大きさに戻れば表示する' 'A1&x|A2*' { Get-ButtonText }

    # 追加・タイトルの変化・折り返し・削除
    $long = ('Long title ' * 20).Trim()
    Start-Target 'WsTargetA' 'A3-0123456789-0123456789', 'A4-0123456789-0123456789', 'A5-0123456789-0123456789', "`"$long`""
    $a3 = Find-Window 'A3-0123456789-0123456789'
    $a4 = Find-Window 'A4-0123456789-0123456789'
    $a5 = Find-Window 'A5-0123456789-0123456789'
    $a6 = Find-Window $long
    Set-Active $a2
    Test-Wait '新しいウィンドウを追加する' '6' { @(Get-Buttons).Count }
    $null = Wait-Until { $form.Height -gt 28 -and (Test-Position $a2) }
    Write-Result '収まらないボタンを折り返して上に広げる' ($form.Height -gt 28 -and (Test-Position $a2))
    $bmp = New-Object System.Drawing.Bitmap 560, 190; $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen(80, 80, 0, 0, $bmp.Size); $ms = New-Object System.IO.MemoryStream; $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); Write-Host ('PNG:wrap:' + [Convert]::ToBase64String($ms.ToArray()))
    $area = $form.Controls.Find('ButtonPanel', $true)[0].ClientRectangle
    Write-Result 'すべてのボタンが一覧の中に収まる' (@(Get-Buttons | Where-Object { -not $area.Contains($_.Bounds) }).Count -eq 0)
    $button = Get-Buttons | Where-Object { $_.AccessibleName -eq $long }
    $bitmap = New-Object System.Drawing.Bitmap $button.Width, $button.Height
    $button.DrawToBitmap($bitmap, (New-Object System.Drawing.Rectangle 0, 0, $button.Width, $button.Height))
    $colors = @(for ($x = 5; $x -lt 100; $x++) { $bitmap.GetPixel($x, [int]($button.Height / 2)).ToArgb() }) | Select-Object -Unique
    $bitmap.Dispose()
    Write-Result '1 行の幅より長いタイトルも表示する' (@($colors).Count -gt 1)
    foreach ($window in $a3, $a4, $a5, $a6, $a1) { $null = [WindowSwitcherTest.Native]::SendMessage($window, 0x10, [IntPtr]::Zero, [IntPtr]::Zero) }
    $null = [WindowSwitcherTest.Native]::SetWindowText($a2, 'A2 変更')
    Test-Wait '閉じたウィンドウを削除し、タイトルの変化を反映する' 'A2 変更*' { Get-ButtonText }
    Test-Wait '1 行の高さに戻す' '28|True' { "$($form.Height)|$(Test-Position $a2)" }

    # 終了
    $null = [WindowSwitcherTest.Native]::SendMessage($form.Handle, 0x112, [IntPtr]0xF060, [IntPtr]::Zero)
    Test-Equal '閉じる操作では隠すだけにする' 'False|False' "$($form.Visible)|$($form.IsDisposed)"
    $flags = [System.Reflection.BindingFlags]'Instance, NonPublic'
    $closing = New-Object System.Windows.Forms.FormClosingEventArgs 'WindowsShutDown', $false
    $null = [System.Windows.Forms.Form].GetMethod('OnFormClosing', $flags).Invoke($form, [object[]]@($closing.PSObject.BaseObject))
    Test-Equal 'シャットダウンは妨げない' 'False' $closing.Cancel
    $menu = $form.GetType().GetField('trayMenu', $flags).GetValue($form)
    Test-Equal 'トレイのメニュー' '終了' $menu.Items[0].Text
    $menu.Items[0].PerformClick()
    Start-Pumping 100
    Write-Result 'メニューから終了できる' $form.IsDisposed

    # 設定ファイルの読み込みは、設定を書き換えたコピーを実行して確認する
    $appDir = Join-Path $root 'app'
    Copy-Item -LiteralPath (Split-Path -Parent $ExePath) -Destination $appDir -Recurse
    $exe = Join-Path $appDir 'WindowSwitcher.exe'
    Set-Active $other
    Start-App { param($node) $node.SetAttribute('value', 'Code;WsTargetB') }
    Start-Pumping 2000
    Set-Active $b1
    Write-Result '設定したアプリのウィンドウで表示する' (Wait-Until { Test-AppWindow })
    Set-Active $a2
    Write-Result '設定していないアプリのウィンドウでは隠す' (Wait-Until { -not (Test-AppWindow) })
    $app.Kill()
    $null = $app.WaitForExit(10000)
    Start-App { param($node) $node.RemoveAttribute('key') }
    Write-Result '設定ファイルを読み込めない場合はメッセージを表示する' (Wait-Until { Test-AppWindow '#32770' })
}
finally {
    if ($form -ne $null) { $form.Dispose() }
    foreach ($process in $processes) {
        if (-not $process.HasExited) { $process.Kill(); $null = $process.WaitForExit(10000) }
    }
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
}

if ($failed) { exit 1 }
exit 0
