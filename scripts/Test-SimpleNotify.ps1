# SimpleNotify（通知表示）の通知の表示・削除と、閉じる操作・終了、設定ファイルの扱いを確認する。
# ウィンドウを表示するので、Windows のデスクトップがある環境で実行する
param(
    [string]$ExePath = (Join-Path $PSScriptRoot '..\app\SimpleNotify\bin\Release\SimpleNotify.exe')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -Namespace SimpleNotifyTest -Name Native -MemberDefinition @'
[DllImport("user32.dll", CharSet = CharSet.Unicode)]
public static extern IntPtr FindWindow(string className, string windowName);
[DllImport("user32.dll")]
public static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
[DllImport("user32.dll", CharSet = CharSet.Unicode)]
public static extern uint GetDlgItemText(IntPtr dialog, int id, System.Text.StringBuilder text, int maxCount);
[DllImport("user32.dll")]
public static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
'@
$ExePath = (Resolve-Path -LiteralPath $ExePath).ProviderPath
$null = [System.Reflection.Assembly]::LoadFrom((Join-Path (Split-Path -Parent $ExePath) 'CommonUtil.dll'))
$null = [System.Reflection.Assembly]::LoadFrom($ExePath)
$sjis = [System.Text.Encoding]::GetEncoding(932)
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
    Write-Host "::error::SimpleNotify: $Name"
    $script:failed = $true
}

function Test-Equal([string]$Name, $Expected, $Actual) {
    $passed = "$Expected" -ceq "$Actual"
    if (-not $passed) { Write-Host "期待: $Expected / 実際: $Actual" }
    Write-Result $Name $passed
}

function Test-Error([string]$Name, [scriptblock]$Action) {
    $thrown = $false
    try { $null = & $Action } catch { $thrown = $true }
    Write-Result $Name $thrown
}

function Get-Control([string]$Name) {
    return $script:form.Controls.Find($Name, $true)[0]
}

function Set-File([string]$Name, [string]$Text) {
    [System.IO.File]::WriteAllText((Join-Path $script:notify $Name), $Text, $script:sjis)
}

# 監視フォルダーの直下にあるファイルの名前
function Get-Files {
    return @(Get-ChildItem -LiteralPath $script:notify -File -Force | Sort-Object Name | ForEach-Object { $_.Name }) -join '|'
}

# 指定した文字列を含む通知が表示されるまで待つ
function Wait-Notify([string]$Text) {
    return Wait-Until { $script:form.Visible -and (Get-Control 'ContentBox').Text.Contains($Text) }
}

function Get-DialogText([IntPtr]$Dialog) {
    $text = New-Object System.Text.StringBuilder 1024
    $null = [SimpleNotifyTest.Native]::GetDlgItemText($Dialog, 0xFFFF, $text, $text.Capacity)
    return $text.ToString()
}

# 指定したプロセスが表示しているメッセージ ボックスを返す
function Find-Dialog([int]$OwnerId) {
    $dialog = [SimpleNotifyTest.Native]::FindWindow('#32770', 'SimpleNotify')
    $processId = [uint32]0
    if ($dialog -ne [IntPtr]::Zero) { $null = [SimpleNotifyTest.Native]::GetWindowThreadProcessId($dialog, [ref]$processId) }
    if ($processId -eq $OwnerId) { return $dialog }
    return [IntPtr]::Zero
}

# 設定を書き換えたアプリを起動する
function Start-App([string]$WatchFolder) {
    [xml]$config = Get-Content -LiteralPath "$script:exe.config" -Encoding UTF8
    $config.configuration.appSettings.SelectSingleNode("add[@key='StringCheckPath']").SetAttribute('value', $WatchFolder)
    $config.Save("$script:exe.config")
    $script:process = Start-Process -FilePath $script:exe -PassThru
}

function Stop-App {
    if ($script:process -ne $null -and -not $script:process.HasExited) { $script:process.Kill(); $null = $script:process.WaitForExit(10000) }
    $script:process = $null
}

# 設定に問題がある場合のメッセージを確認する。パスが含まれないことも確認する
function Test-SettingError([string]$Name, [string]$WatchFolder) {
    Start-App $WatchFolder
    $script:message = ''
    $null = Wait-Until {
        $dialog = Find-Dialog $script:process.Id
        if ($dialog -eq [IntPtr]::Zero) { return $false }
        $script:message = Get-DialogText $dialog
        return $script:message -ne ''
    }
    Write-Result $Name ($script:message -like '*StringCheckPath*' -and -not $script:message.Contains((Split-Path -Leaf $script:root)))
    Stop-App
}

$root = Join-Path ([System.IO.Path]::GetTempPath()) ('SimpleNotifyTest_' + [Guid]::NewGuid().ToString('N'))
$root = (New-Item -ItemType Directory -Path $root).FullName
$process = $null
$form = $null
$stream = $null
try {
    Test-Error '相対パスは使わない' { New-Object SimpleNotify.NotifyStore 'Notify' }
    Test-Error 'ドライブの無いパスは使わない' { New-Object SimpleNotify.NotifyStore '\Notify' }

    $notify = Join-Path $root 'Notify'
    $store = New-Object SimpleNotify.NotifyStore $notify
    $store.EnsureFolder()
    Write-Result '監視フォルダーが無ければ作成する' (Test-Path -LiteralPath $notify)
    $null = New-Item -ItemType Directory -Path (Join-Path $notify 'sub')
    [System.IO.File]::WriteAllText((Join-Path $notify 'sub\keep.txt'), 'x')

    $form = New-Object SimpleNotify.FormSimpleNotify $store
    $form.Show()
    Start-Pumping 2500
    Test-Equal '通知が無ければ表示しない' 'False' $form.Visible

    # 表示。書き込み中のファイル（空）も含める
    Set-File 'a & b.txt' '通知1'
    $stream = New-Object System.IO.FileStream (Join-Path $notify 'b.txt'), 'Create', 'Write', 'ReadWrite'
    Write-Result '通知を表示する' (Wait-Notify 'b.txt】')
    Start-Pumping 2100
    Test-Equal 'ファイル名' "＜通知＞`r`na & b.txt`r`nb.txt" (Get-Control 'TitleLabel').Text
    Test-Equal '内容' "`r`n【a & b.txt】`r`n通知1`r`n--------------------`r`n【b.txt】" (Get-Control 'ContentBox').Text
    $stream.Dispose()
    Test-Equal '最前面・枠なし・大きさ' 'True|None|400x250|0,0' "$($form.TopMost)|$($form.FormBorderStyle)|$($form.Width)x$($form.Height)|$($form.Left),$($form.Top)"
    $form.Location = New-Object System.Drawing.Point 50, 60
    Test-Equal '位置を元に戻す' '0,0' "$($form.Left),$($form.Top)"
    $form.Size = New-Object System.Drawing.Size 300, 200
    Write-Result '大きさを元に戻す' (Wait-Until { $form.Width -eq 400 -and $form.Height -eq 250 })

    # 表示した後に追加・変更したファイルは、OK ボタンで削除しない（間でメッセージを処理しないので、表示は更新されない）
    Set-File 'b.txt' '変更'
    Set-File 'c.txt' '追加'
    (Get-Control 'OkButton').PerformClick()
    Test-Equal '表示したファイルだけを削除して隠す' 'b.txt|c.txt|False' "$(Get-Files)|$($form.Visible)"
    Write-Result '残したファイルを次の確認で表示する' (Wait-Notify '追加')
    Write-Result 'サブフォルダーのファイルは対象にしない' (Test-Path -LiteralPath (Join-Path $notify 'sub\keep.txt'))

    # 閉じる操作（Alt+F4 と同じ WM_SYSCOMMAND の SC_CLOSE）
    $null = [SimpleNotifyTest.Native]::SendMessage($form.Handle, 0x112, [IntPtr]0xF060, [IntPtr]::Zero)
    Test-Equal '閉じる操作では隠すだけにする' 'False|False|b.txt|c.txt' "$($form.Visible)|$($form.IsDisposed)|$(Get-Files)"
    Write-Result '通知が残っていれば再び表示する' (Wait-Until { $form.Visible })
    $method = [System.Windows.Forms.Form].GetMethod('OnFormClosing', [System.Reflection.BindingFlags]'Instance, NonPublic')
    $closing = New-Object System.Windows.Forms.FormClosingEventArgs 'WindowsShutDown', $false
    $null = $method.Invoke($form, [object[]]@($closing.PSObject.BaseObject))
    Test-Equal 'シャットダウンは妨げない' 'False' $closing.Cancel

    Remove-Item -LiteralPath (Join-Path $notify 'b.txt'), (Join-Path $notify 'c.txt')
    Write-Result '通知が無くなれば隠す' (Wait-Until { -not $form.Visible })

    # 読み取りも削除もできないファイル。ほかのファイルは表示・削除する
    Set-File 'd.txt' 'ロック'
    Set-File 'e.txt' '通知2'
    $stream = New-Object System.IO.FileStream (Join-Path $notify 'd.txt'), 'Open', 'Read', 'None'
    Write-Result '読み取りエラーを表示する' (Wait-Notify '【d.txt】' )
    Write-Result '読み取れないファイルがあっても、ほかの通知を表示する' ((Get-Control 'ContentBox').Text -like '*読み取りエラー: *通知2*')
    $message = ''
    $closer = New-Object System.Windows.Forms.Timer
    $closer.Interval = 200
    $closer.Add_Tick({
        $dialog = Find-Dialog $PID
        if ($dialog -ne [IntPtr]::Zero) {
            $script:message = Get-DialogText $dialog
            $null = [SimpleNotifyTest.Native]::SendMessage($dialog, 0x10, [IntPtr]::Zero, [IntPtr]::Zero)
        }
    })
    $closer.Start()
    (Get-Control 'OkButton').PerformClick()
    $closer.Dispose()
    Write-Result '削除の失敗を表示する' ($message -like 'ファイルの削除に失敗しました: *')
    Test-Equal '削除できないファイルがあっても、残りは削除する' 'd.txt' (Get-Files)
    $stream.Dispose()
    Write-Result '読み取れるようになったら内容を表示する' (Wait-Notify 'ロック')
    (Get-Control 'OkButton').PerformClick()
    Test-Equal 'すべて削除' '' (Get-Files)

    $menu = $form.GetType().GetField('trayMenu', [System.Reflection.BindingFlags]'Instance, NonPublic').GetValue($form)
    Test-Equal 'トレイのメニュー' '終了' $menu.Items[0].Text
    $menu.Items[0].PerformClick()
    Start-Pumping 100
    Write-Result '隠れていてもメニューから終了できる' $form.IsDisposed

    # 設定ファイルの読み込みは、設定を書き換えたコピーを実行して確認する
    $appDir = Join-Path $root 'app'
    Copy-Item -LiteralPath (Split-Path -Parent $ExePath) -Destination $appDir -Recurse
    $exe = Join-Path $appDir 'SimpleNotify.exe'
    Start-App ''
    Write-Result '既定のフォルダ' (Wait-Until { Test-Path -LiteralPath "$appDir\Notify" })
    Stop-App
    $env:SIMPLENOTIFY_TEST_ROOT = $root
    Start-App '%SIMPLENOTIFY_TEST_ROOT%\new\watch'
    Write-Result '設定したフォルダ' (Wait-Until { Test-Path -LiteralPath "$root\new\watch" })
    Stop-App
    Test-SettingError '相対パスの設定はメッセージを表示する' 'Notify'
    [System.IO.File]::WriteAllText("$root\file", '')
    Test-SettingError 'フォルダを作成できない場合はメッセージを表示する' "$root\file"
}
finally {
    if ($stream -ne $null) { $stream.Dispose() }
    if ($form -ne $null) { $form.Dispose() }
    Stop-App
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
}

if ($failed) { exit 1 }
exit 0
