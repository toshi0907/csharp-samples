# ProjectLauncher（プロジェクトごとのファイルを開くランチャー）の判定処理と、画面の表示・ボタンの動作を確認する。
# マウスと既定のアプリを使うので、Windows のデスクトップがある環境で実行する
param(
    [string]$ExePath = (Join-Path $PSScriptRoot '..\app\ProjectLauncher\bin\Release\ProjectLauncher.exe')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type -Namespace ProjectLauncherTest -Name Native -MemberDefinition @'
[DllImport("user32.dll")]
public static extern bool SetProcessDPIAware();
[DllImport("user32.dll")]
public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")]
public static extern void mouse_event(uint flags, uint x, uint y, uint data, UIntPtr extraInfo);
[DllImport("user32.dll", CharSet = CharSet.Unicode)]
public static extern IntPtr FindWindow(string className, string windowName);
[DllImport("user32.dll")]
public static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
[DllImport("user32.dll")]
public static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
[DllImport("user32.dll", CharSet = CharSet.Unicode)]
public static extern uint GetDlgItemText(IntPtr dialog, int id, System.Text.StringBuilder text, int maxCount);
'@
$null = [ProjectLauncherTest.Native]::SetProcessDPIAware()
$ExePath = (Resolve-Path -LiteralPath $ExePath).ProviderPath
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
        Start-Pumping 100
    }
    return $false
}

function Write-Result([string]$Name, [bool]$Passed) {
    if ($Passed) { Write-Host "OK: $Name"; return }
    Write-Host "::error::ProjectLauncher: $Name"
    $script:failed = $true
}

function Test-Equal([string]$Name, $Expected, $Actual) {
    $passed = "$Expected" -ceq "$Actual"
    if (-not $passed) { Write-Host "期待: $Expected / 実際: $Actual" }
    Write-Result $Name $passed
}

function New-Shortcut([string]$Path, [string]$Target) {
    # WScript.Shell は日本語のパスに保存できないことがあるので、作成してから移動する
    $temp = Join-Path $script:root 'new.lnk'
    $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($temp)
    $shortcut.TargetPath = $Target
    $shortcut.Save()
    Move-Item -LiteralPath $temp -Destination $Path
}

function New-File([string]$Path, [string]$Value = 'test') {
    [System.IO.File]::WriteAllText($Path, $Value)
    return $Path
}

# ボタンを描画し、枠を除いた範囲で条件に合う点を返す
function Get-DrawnPoints($Button, [scriptblock]$Condition) {
    $bitmap = New-Object System.Drawing.Bitmap $Button.Width, $Button.Height
    try {
        $Button.DrawToBitmap($bitmap, (New-Object System.Drawing.Rectangle 0, 0, $Button.Width, $Button.Height))
        foreach ($x in 1..([Math]::Min(60, $Button.Width) - 2)) {
            foreach ($y in 1..($Button.Height - 2)) {
                $color = $bitmap.GetPixel($x, $y)
                if (& $Condition $color $x $y) { New-Object System.Drawing.Point $x, $y }
            }
        }
    }
    finally { $bitmap.Dispose() }
}

# アイコンを同じ大きさの単色の画像に替えて描画し、表示された点の数を返す
function Get-DrawnIconArea($Button) {
    $image = New-Object System.Drawing.Bitmap $Button.Image.Width, $Button.Image.Height
    $graphics = [System.Drawing.Graphics]::FromImage($image)
    $graphics.Clear([System.Drawing.Color]::Magenta)
    $graphics.Dispose()
    $Button.Image = $image
    $magenta = [System.Drawing.Color]::Magenta.ToArgb()
    return @(Get-DrawnPoints $Button { param($color) $color.ToArgb() -eq $magenta }).Count
}

# アイコンを透明にし、同じ文字にして描画したときの、文字の左端の位置を返す
function Get-DrawnTextLeft($Button) {
    if ($Button.Image -ne $null) { $Button.Image = New-Object System.Drawing.Bitmap $Button.Image.Width, $Button.Image.Height }
    $Button.Text = 'H'
    $Button.BackColor = [System.Drawing.Color]::White
    $Button.ForeColor = [System.Drawing.Color]::Black
    # フォーカスの枠を含めないように、端の点は除く
    $points = @(Get-DrawnPoints $Button { param($color, $x, $y) $x -ge 5 -and $y -ge 5 -and $y -lt 17 -and $color.GetBrightness() -lt 0.5 })
    if ($points.Count -eq 0) { throw 'ボタンの文字が描画されていません。' }
    return ($points | Measure-Object -Property X -Minimum).Minimum
}

# 表示内容を「文字列|背景色|アイコンの有無|開けるか」の形で確認する
function Test-Item([string]$Path, [string]$Expected) {
    $item = New-Object ProjectLauncher.LauncherItem $Path
    $color = if ($item.BackColor.IsEmpty) { '-' } else { $item.BackColor.Name }
    Test-Equal "種類の判定: $(Split-Path -Leaf $Path)" $Expected "$($item.Text)|$color|$($item.IconPath -ne $null)|$($item.Exists)"
}

function Test-Separator([string]$Path, [string]$Expected) {
    $item = New-Object ProjectLauncher.LauncherItem $Path
    Test-Equal "見出し: $(Split-Path -Leaf $Path)" "True|$Expected" "$($item.IsSeparator)|$($item.Text)"
}

function Get-Control([string]$Name) {
    return $script:form.Controls.Find($Name, $true)[0]
}

function Get-BodyControls {
    return @((Get-Control 'Body').Controls | Sort-Object Top)
}

function Get-BodyText {
    return @(Get-BodyControls | ForEach-Object { $_.Text.Trim() }) -join '|'
}

# コントロールの中の位置を、マウスで 1 回クリックする
function Invoke-Click([System.Windows.Forms.Control]$Control, [int]$X = 20, [int]$Y = 10) {
    $point = $Control.PointToScreen((New-Object System.Drawing.Point $X, $Y))
    $null = [ProjectLauncherTest.Native]::SetCursorPos($point.X, $point.Y)
    Start-Pumping 200
    [ProjectLauncherTest.Native]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
    [ProjectLauncherTest.Native]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
    Start-Pumping 300
}

function Find-BodyControl([string]$Text) {
    foreach ($control in Get-BodyControls) { if ($control.Text.Trim() -ceq $Text) { return $control } }
    throw "「$Text」が表示されていません。"
}

function Test-InScreen([string]$Name) {
    $area = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
    if (-not $area.Contains($script:form.Bounds)) { Write-Host "作業領域: $area / ウィンドウ: $($script:form.Bounds)" }
    Write-Result $Name ($area.Contains($script:form.Bounds))
}

# 設定を書き換えたアプリを起動する
function Start-App([string]$BaseDirectory) {
    [xml]$config = Get-Content -LiteralPath "$script:exe.config" -Encoding UTF8
    foreach ($add in $config.configuration.appSettings.SelectNodes('add')) {
        if ($add.key -eq 'BaseDirectory') { $add.value = $BaseDirectory }
    }
    $config.Save("$script:exe.config")
    $script:process = Start-Process -FilePath $script:exe -PassThru
}

function Stop-App {
    if ($script:process -ne $null -and -not $script:process.HasExited) { $script:process.Kill(); $null = $script:process.WaitForExit(10000) }
    $script:process = $null
}

# アプリのメッセージを確認して閉じる。メッセージにテスト用のフォルダのパスが含まれないことも確認する
function Test-Message([string]$Name, [string]$Expected) {
    $script:message = $null
    $null = Wait-Until {
        $dialog = [ProjectLauncherTest.Native]::FindWindow('#32770', 'ProjectLauncher')
        $processId = [uint32]0
        if ($dialog -ne [IntPtr]::Zero) { $null = [ProjectLauncherTest.Native]::GetWindowThreadProcessId($dialog, [ref]$processId) }
        if ($processId -ne $script:process.Id) { return $false }
        $text = New-Object System.Text.StringBuilder 1024
        $null = [ProjectLauncherTest.Native]::GetDlgItemText($dialog, 0xFFFF, $text, $text.Capacity)
        $script:message = $text.ToString()
        $null = [ProjectLauncherTest.Native]::PostMessage($dialog, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) # WM_CLOSE
        return $true
    }
    # メッセージが閉じるまでは、メイン ウィンドウを操作できない
    $null = Wait-Until { [ProjectLauncherTest.Native]::FindWindow('#32770', 'ProjectLauncher') -eq [IntPtr]::Zero }
    Write-Host "メッセージ: $script:message"
    Write-Result $Name ($script:message -like $Expected -and -not $script:message.Contains((Split-Path -Leaf $script:root)))
}

# 起動したアプリのボタンを押す。メッセージが表示されても止まらないように、メッセージを送るだけにする
function Invoke-AppButton([string]$Name) {
    $script:button = $null
    $null = Wait-Until {
        $script:process.Refresh()
        if ($script:process.MainWindowHandle -eq [IntPtr]::Zero) { return $false }
        $window = [System.Windows.Automation.AutomationElement]::FromHandle($script:process.MainWindowHandle)
        $condition = New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::NameProperty), $Name
        $script:button = $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
        return $script:button -ne $null
    }
    if ($script:button -eq $null) { return }
    $null = [ProjectLauncherTest.Native]::PostMessage([IntPtr]$script:button.Current.NativeWindowHandle, 0x00F5, [IntPtr]::Zero, [IntPtr]::Zero) # BM_CLICK
}

$root = Join-Path ([System.IO.Path]::GetTempPath()) ('ProjectLauncherTest_' + [Guid]::NewGuid().ToString('N'))
$root = (New-Item -ItemType Directory -Path $root).FullName
$process = $null
$form = $null
try {
    # 親フォルダの名前に★があっても、ファイル名だけで見出しかどうかを判定することも確認する
    $base = Join-Path $root 'base'
    $kinds = (New-Item -ItemType Directory -Path (Join-Path $base '★kinds')).FullName
    $run = (New-Item -ItemType Directory -Path (Join-Path $base 'run')).FullName
    $many = (New-Item -ItemType Directory -Path (Join-Path $base 'many')).FullName
    $targets = (New-Item -ItemType Directory -Path (Join-Path $root 'targets')).FullName
    foreach ($i in 1..100) { $null = New-File (Join-Path $many "item$i.txt") }
    $env:PROJECTLAUNCHER_TEST_ROOT = $root
    $null = New-File (Join-Path $run 'item.bat') "@echo off`r`n>`"%PROJECTLAUNCHER_TEST_ROOT%\item.txt`" echo opened`r`n"

    foreach ($name in 'a.xls', 'b.XLSM', 'c.xlsx') { Test-Item (New-File (Join-Path $kinds $name)) "$([System.IO.Path]::GetFileNameWithoutExtension($name))|LightGreen|True|True" }
    foreach ($name in 'd.exe', 'e.Bat') { Test-Item (New-File (Join-Path $kinds $name)) "$([System.IO.Path]::GetFileNameWithoutExtension($name))|LightPink|True|True" }
    foreach ($name in 'f.oft', 'g.MSG') { Test-Item (New-File (Join-Path $kinds $name)) "$([System.IO.Path]::GetFileNameWithoutExtension($name))|LightBlue|True|True" }
    Test-Item (New-File (Join-Path $kinds 'h&h.txt')) 'h&h.txt|-|False|True'
    New-Shortcut (Join-Path $kinds 'i - ショートカット.lnk') $targets
    Test-Item (Join-Path $kinds 'i - ショートカット.lnk') 'i|PapayaWhip|True|True'
    New-Shortcut (Join-Path $kinds 'j.lnk') (New-File (Join-Path $targets 'book.XLSX'))
    Test-Item (Join-Path $kinds 'j.lnk') 'j|LightGreen|True|True'
    New-Shortcut (Join-Path $kinds 'k.lnk') (Join-Path $targets 'missing.xlsx')
    Test-Item (Join-Path $kinds 'k.lnk') 'k|LightGreen|True|False'
    New-Shortcut (Join-Path $kinds 'l.lnk') (Join-Path $targets 'missing.pdf')
    Test-Item (Join-Path $kinds 'l.lnk') 'l.pdf|-|False|False'
    Test-Item (New-File (Join-Path $kinds 'm.url') "[InternetShortcut]`r`nURL=HTTPS://example.com/`r`n") 'm|LightCyan|True|True'
    # ローカルの HTML ファイルも WEB ページと同じ表示にする（ファイルの一覧の確認に影響しないよう、別のフォルダに置く）
    foreach ($name in 'page1.html', 'page2.HTM') {
        $page = New-File (Join-Path $targets $name)
        Test-Item $page "$([System.IO.Path]::GetFileNameWithoutExtension($name))|LightCyan|True|True"
        Test-Equal "アイコンの取得元: $name" 'web.url' (New-Object ProjectLauncher.LauncherItem $page).IconPath
    }
    New-Shortcut (Join-Path $targets 'page3.lnk') (Join-Path $targets 'page1.html')
    Test-Item (Join-Path $targets 'page3.lnk') 'page3|LightCyan|True|True'
    New-Shortcut (Join-Path $targets 'page4.lnk') (Join-Path $targets 'missing.html')
    Test-Item (Join-Path $targets 'page4.lnk') 'page4|LightCyan|True|False'
    $null = New-Item -ItemType Directory -Path (Join-Path $targets 'folder.html')
    Test-Item (Join-Path $targets 'folder.html') 'folder|PapayaWhip|True|True'
    foreach ($name in 'solution1.sln', 'solution2.SLN') { Test-Item (New-File (Join-Path $targets $name)) "$([System.IO.Path]::GetFileNameWithoutExtension($name))|Lavender|True|True" }
    New-Shortcut (Join-Path $targets 'solution3.lnk') (Join-Path $targets 'solution1.sln')
    Test-Item (Join-Path $targets 'solution3.lnk') 'solution3|Lavender|True|True'
    Test-Separator (New-File (Join-Path $kinds 'n★見出し★ - コピー.txt')) 'n見出し.txt'

    # コントロールの位置や内容を直接調べられるよう、ウィンドウをこのスレッドで表示して操作する
    $settings = New-Object ProjectLauncher.LauncherSettings
    Test-Equal '表示位置と幅の既定値' '0,900,300' "$($settings.WindowLeft),$($settings.WindowTop),$($settings.WindowWidth)"
    $settings.BaseDirectory = $base
    $form = New-Object ProjectLauncher.MainForm $settings
    # 他のウィンドウに隠れているとクリックできないので、最前面にする
    $form.TopMost = $true
    $form.Show()
    Start-Pumping 500
    $homeBounds = $form.Bounds
    Test-Equal 'タイトルと幅' 'ProjectLauncher,300' "$($form.Text),$($form.Width)"
    Test-Equal 'プロジェクトの一覧' 'many|run|★kinds' (Get-BodyText)
    Test-InScreen '初期画面が画面内に収まる'
    $headerButtons = @((Get-Control 'Header').Controls | Sort-Object Left)
    Test-Equal '上部のボタン' 'Setting|HOME' (@($headerButtons | ForEach-Object { $_.Text }) -join '|')
    Test-Equal '上部のボタンの間隔' 10 ($headerButtons[1].Left - $headerButtons[0].Right)

    Invoke-Click (Find-BodyControl '★kinds')
    Test-Equal 'ファイルの一覧' '★kinds|a|b|c|d|e|f|g|h&h.txt|i|j|k|l.pdf|m|n見出し.txt' (Get-BodyText)
    $title = (Get-BodyControls)[0]
    Write-Result 'プロジェクト名を太字で表示' ($title -is [System.Windows.Forms.Label] -and $title.Font.Bold)
    $mnemonics = @(Get-BodyControls | Where-Object { $_.UseMnemonic })
    Write-Result '名前の & をそのまま表示' ($mnemonics.Count -eq 0)
    $separator = Find-BodyControl 'n見出し.txt'
    Write-Result '見出しを太字・中央寄せで表示' ($separator -is [System.Windows.Forms.Label] -and $separator.Font.Bold -and $separator.TextAlign -eq 'MiddleCenter')
    $icons = @(Get-BodyControls | Where-Object { $_.Image -ne $null } | ForEach-Object { $_.Text.Trim() }) -join '|'
    Test-Equal 'アイコンの表示' 'a|b|c|d|e|f|g|i|j|k|m' $icons
    $disabled = @(Get-BodyControls | Where-Object { -not $_.Enabled } | ForEach-Object { $_.Text.Trim() }) -join '|'
    Test-Equal 'リンク先が無いボタンは無効' 'k|l.pdf' $disabled
    $iconButton = Find-BodyControl 'b'
    $iconSize = $iconButton.Image.Size
    Test-Equal 'アイコンが見切れない' ($iconSize.Width * $iconSize.Height) (Get-DrawnIconArea $iconButton)
    Test-Equal 'アイコンの有無で文字の位置が変わらない' (Get-DrawnTextLeft $iconButton) (Get-DrawnTextLeft (Find-BodyControl 'h&h.txt'))
    $body = Get-Control 'Body'
    Write-Result '画面に収まる場合はスクロールしない' (-not $body.VerticalScroll.Visible -and -not $body.HorizontalScroll.Visible)

    Invoke-Click (Get-Control 'HomeButton')
    Test-Equal 'ホームで一覧に戻る' 'many|run|★kinds' (Get-BodyText)
    Test-Equal 'ホームで元の位置と高さに戻る' $homeBounds $form.Bounds

    Invoke-Click (Find-BodyControl 'many')
    Test-Equal '多くのファイル' 101 (Get-BodyControls).Count
    Test-InScreen '多くのファイルでも画面内に収まる'
    Write-Result '収まらない場合は縦だけスクロールする' ($body.VerticalScroll.Visible -and -not $body.HorizontalScroll.Visible)
    $body.ScrollControlIntoView((Get-BodyControls)[100])
    Start-Pumping 200
    Invoke-Click (Get-Control 'HomeButton')
    Test-Equal 'スクロールした後もホームで一覧に戻る' 'many|run|★kinds|0' "$(Get-BodyText)|$((Get-BodyControls)[0].Top)"

    # アイコンの上をクリックしても開く
    Invoke-Click (Find-BodyControl 'run')
    Invoke-Click (Find-BodyControl 'item') 8 10
    Write-Result 'ボタンを押すとファイルを開く' (Wait-Until { Test-Path -LiteralPath (Join-Path $root 'item.txt') })
    $form.TopMost = $false
    Invoke-Click (Get-Control 'SettingButton')
    $shell = New-Object -ComObject Shell.Application
    $url = ([Uri]$base).AbsoluteUri
    Write-Result 'Setting ボタンでベースフォルダを開く' (Wait-Until { @($shell.Windows() | Where-Object { $_.LocationURL -eq $url }).Count -gt 0 } 30)
    @($shell.Windows() | Where-Object { $_.LocationURL -eq $url }) | ForEach-Object { $_.Quit() }
    $form.Close()

    $settings.WindowLeft = 30
    $settings.WindowTop = 40
    $settings.WindowWidth = 400
    $form = New-Object ProjectLauncher.MainForm $settings
    $form.Show()
    Test-Equal '表示位置と幅の設定' '30,40,400' "$($form.Left),$($form.Top),$($form.Width)"
    $form.Close()

    # 設定ファイルの読み込みとメッセージは、設定を書き換えたコピーを実行して確認する
    $appDir = Join-Path $root 'app'
    Copy-Item -LiteralPath (Split-Path -Parent $ExePath) -Destination $appDir -Recurse
    $exe = Join-Path $appDir 'ProjectLauncher.exe'
    Start-App ''
    Test-Message '未設定の場合は設定方法を案内する' '*ProjectLauncher.exe.config の BaseDirectory*'
    Stop-App
    Start-App '%PROJECTLAUNCHER_TEST_ROOT%\new\base'
    Write-Result 'ベースフォルダが無ければ作成する' (Wait-Until { Test-Path -LiteralPath (Join-Path $root 'new\base') -PathType Container })
    # 一覧を読み取っている途中で削除しないよう、ウィンドウが表示されるまで待つ
    $null = Wait-Until { $process.Refresh(); $process.MainWindowHandle -ne [IntPtr]::Zero }
    Remove-Item -LiteralPath (Join-Path $root 'new\base')
    Invoke-AppButton 'Setting'
    Test-Message '開けない場合はメッセージを表示する' '開けませんでした。*'
    $process.Refresh()
    $null = $process.CloseMainWindow()
    Write-Result 'ウィンドウを閉じると終了する' ($process.WaitForExit(10000))
    Start-App (New-File (Join-Path $root 'file'))
    Test-Message 'ベースフォルダを作成できない場合はメッセージを表示する' 'ベースフォルダを作成できない*'
}
finally {
    if ($form -ne $null) { $form.Dispose() }
    Stop-App
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
}

if ($failed) { exit 1 }
exit 0
