# PathFinder（フォルダとファイルを検索するフォーム アプリ）の検索処理と、画面からの検索・クリックで開く動作を確認する。
# マウスとエクスプローラーを使うので、Windows のデスクトップがある環境で実行する
param(
    [string]$ExePath = (Join-Path $PSScriptRoot '..\app\PathFinder\bin\Release\PathFinder.exe')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -Namespace PathFinderTest -Name Native -MemberDefinition @'
[DllImport("user32.dll")]
public static extern bool SetProcessDPIAware();
[DllImport("user32.dll")]
public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")]
public static extern void mouse_event(uint flags, uint x, uint y, uint data, UIntPtr extraInfo);
'@
$null = [PathFinderTest.Native]::SetProcessDPIAware()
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
        Start-Pumping 200
    }
    return $false
}

function Write-Result([string]$Name, [bool]$Passed) {
    if ($Passed) { Write-Host "OK: $Name"; return }
    Write-Host "::error::PathFinder: $Name"
    $script:failed = $true
}

# 検索処理を画面なしで呼び出し、結果（$root からの相対パス。フォルダは末尾に \ を付ける）を確認する
function Test-Search([string]$Name, [string[]]$Folders, [string]$Text, [string[]]$Expected, [int]$FailedCount = 0) {
    $search = New-Object CommonUtil.PathSearch $Folders, $Text
    $actual = @($search.Run() | ForEach-Object { $_.FullPath.Substring($root.Length + 1) + $(if ($_.IsDirectory) { '\' }) })
    $passed = ($actual -join '|') -ceq ($Expected -join '|') -and $search.FailedCount -eq $FailedCount
    if (-not $passed) { Write-Host "結果: $($actual -join '|')（読み取れなかったフォルダ: $($search.FailedCount)）" }
    Write-Result $Name $passed
}

function Test-Error([string]$Name, [scriptblock]$Action) {
    $thrown = $false
    try { $null = & $Action } catch { $thrown = $true; Write-Host $_.Exception.Message }
    Write-Result $Name $thrown
}

function Get-Control([string]$Name) {
    return $script:form.Controls.Find($Name, $true)[0]
}

# コントロールの中の位置を、マウスで 1 回クリックする
function Invoke-Click([System.Windows.Forms.Control]$Control, [int]$X, [int]$Y) {
    $point = $Control.PointToScreen((New-Object System.Drawing.Point $X, $Y))
    $null = [PathFinderTest.Native]::SetCursorPos($point.X, $point.Y)
    Start-Pumping 300
    [PathFinderTest.Native]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
    [PathFinderTest.Native]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
    Start-Pumping 100
}

# エクスプローラーのウィンドウのうち、$Path を開いているものを返す
function Get-ExplorerWindows([string]$Path) {
    $suffix = $Path.Substring((Split-Path -Parent $root).Length)
    return ,@((New-Object -ComObject Shell.Application).Windows() | Where-Object {
        try { $_.Document.Folder.Self.Path.EndsWith($suffix, [StringComparison]::OrdinalIgnoreCase) } catch { $false }
    })
}

# 画面から検索し、結果の行を 1 回クリックして、フォルダが 1 つだけ開かれることを確認する
function Test-Click([string]$Name, [string]$Text, [string]$Row, [string]$OpenedPath, [string]$SelectedName) {
    (Get-Control 'SearchBox').Text = $Text
    Invoke-Click (Get-Control 'SearchButton') 10 10
    $found = Wait-Until { (Get-Control 'StatusLabel').Text -like '完了しました。 見つかった数: 1 /*' }
    Write-Host (Get-Control 'StatusLabel').Text
    $list = Get-Control 'ResultList'
    $actual = if ($list.VirtualListSize -eq 1) { @($list.Items[0].SubItems | ForEach-Object { $_.Text }) -join '|' } else { '' }
    Write-Host $actual
    Write-Result "$Name（検索）" ($found -and $actual -ceq $Row)
    if (-not $found) { return }
    $bounds = $list.GetItemRect(0)
    Invoke-Click $list ($bounds.Left + 100) ($bounds.Top + [int]($bounds.Height / 2))
    $opened = Wait-Until { (Get-ExplorerWindows $OpenedPath).Count -gt 0 } 30
    Write-Result "$Name（フォルダを開く）" $opened
    if ($opened -and $SelectedName) {
        $selected = Wait-Until { @((Get-ExplorerWindows $OpenedPath)[0].Document.SelectedItems() | ForEach-Object { Split-Path -Leaf $_.Path }) -ccontains $SelectedName }
        Write-Result "$Name（ファイルの選択）" $selected
    }
    Start-Pumping 1000
    $windows = Get-ExplorerWindows $OpenedPath
    Write-Result "$Name（1 つだけ開く）" ($windows.Count -eq 1)
    $windows | ForEach-Object { $_.Quit() }
    $null = Wait-Until { (Get-ExplorerWindows $OpenedPath).Count -eq 0 }
}

$root = Join-Path ([System.IO.Path]::GetTempPath()) ('PathFinderTest_' + [Guid]::NewGuid().ToString('N'))
$root = (New-Item -ItemType Directory -Path $root).FullName
$denied = Join-Path $root 'denied'
$process = $null
$form = $null
try {
    foreach ($name in 'Report2024\sub', 'other', 'denied', 'many', 'empty') { $null = New-Item -ItemType Directory -Path (Join-Path $root $name) }
    foreach ($name in 'Report2024\sub\report, 見積 2024.xlsx', 'other\REPORT.txt', 'other\a.xls', 'denied\report.txt') {
        Set-Content -LiteralPath (Join-Path $root $name) -Value 'test'
    }
    # 1 回の問い合わせで読み切れない数のファイル
    foreach ($i in 1..3000) { [System.IO.File]::WriteAllText((Join-Path $root "many\item$i.dat"), '') }
    # 上のフォルダへのジャンクション（たどると終わらない）
    cmd /c mklink /J "$root\other\report_link" "$root" | Out-Null
    # 260 文字を超えるパス
    $deep = 'deep\' + ((1..6 | ForEach-Object { 'd' * 60 }) -join '\')
    cmd /c mkdir "\\?\$root\$deep\longtarget" | Out-Null
    icacls $denied /deny '*S-1-1-0:(RD)' | Out-Null

    $file = 'Report2024\sub\report, 見積 2024.xlsx'
    Test-Search '部分一致（大文字と小文字を区別しない、リンクはたどらない、読めないフォルダは飛ばす）' $root 'report' @('Report2024\', 'other\REPORT.txt', 'other\report_link\', $file) 1
    Test-Search '空白区切りの AND' $root '2024　見積' @($file) 1
    Test-Search 'ワイルドカード' $root '*.xls' @('other\a.xls') 1
    Test-Search 'ワイルドカードと部分一致' $root 'rep*.??? O' @('other\REPORT.txt') 1
    Test-Search '260 文字を超えるパス' $root 'longtarget' @("$deep\longtarget\") 1
    Test-Search '260 文字を超えるフォルダを指定' @("$root\$deep\longtarget\..\", "$root\other") 'longtarget' @("$deep\longtarget\")
    Test-Search '空のフォルダ' "$root\empty\" '*' @()
    Test-Search '二重引用符付きのパス' "`"$root\other`"" 'a.xls' @('other\a.xls')
    Test-Search '複数のフォルダ' @("$root\other", '', "$root\Report2024\") 'report' @('other\REPORT.txt', 'other\report_link\', $file)
    # 重なりや重複があっても、同じものを 2 回表示しない。リンクの先を指定した場合は、その中も調べる
    Test-Search '重なるフォルダ' @("$root\Report2024\sub", $root, "$root\OTHER", "$root\other") 'report' @('Report2024\', 'OTHER\REPORT.txt', 'OTHER\report_link\', $file) 1
    Test-Search 'リンクの先のフォルダ' @("$root\other", "$root\other\report_link\empty\..\Report2024") 'xlsx' @("other\report_link\$file")
    $search = New-Object CommonUtil.PathSearch @("$root\missing", "$root\other"), 'a.xls'
    $count = $search.Run().Count
    Write-Host ($search.GetRootErrors() -join '|')
    Write-Result '存在しないフォルダがあっても続ける' ($count -eq 1 -and $search.GetRootErrors().Count -eq 1)
    $search = New-Object CommonUtil.PathSearch $root, 'item*.dat'
    Write-Result '多くのファイル' ($search.Run().Count -eq 3000)
    $search = New-Object CommonUtil.PathSearch 'C:\', '*'
    $search.Cancel()
    Write-Result '中止' ($search.Run().Count -eq 0 -and $search.IsCancelled)
    Test-Error 'フォルダの指定なし' { New-Object CommonUtil.PathSearch @('', ' '), 'a' }
    Test-Error '相対パス' { New-Object CommonUtil.PathSearch 'other', 'a' }
    Test-Error '空の検索文字列' { New-Object CommonUtil.PathSearch $root, ' ' }

    $process = Start-Process -FilePath $ExePath -PassThru
    Write-Result '起動' (Wait-Until { $process.Refresh(); $process.MainWindowTitle -eq 'PathFinder' })
    $null = $process.CloseMainWindow()
    Write-Result 'ウィンドウを閉じると終了する' ($process.WaitForExit(10000))

    # コントロールの位置や内容を直接調べられるよう、ウィンドウをこのスレッドで表示して操作する
    $form = New-Object PathFinder.MainForm
    # 他のウィンドウに隠れているとクリックできないので、最前面にする
    $form.TopMost = $true
    $form.Show()
    Start-Pumping 500
    (Get-Control 'FolderBox').Text = "$root\other`r`n$root\Report2024"
    Test-Click 'フォルダ' 'sub' "フォルダ|sub|$root\Report2024" (Join-Path $root 'Report2024\sub') ''
    Test-Click 'ファイル' '見積' "ファイル|report, 見積 2024.xlsx|$root\Report2024\sub" (Join-Path $root 'Report2024\sub') 'report, 見積 2024.xlsx'
}
finally {
    if ($form -ne $null) { $form.Close(); $form.Dispose() }
    if ($process -ne $null -and -not $process.HasExited) { $process.Kill(); $process.WaitForExit() }
    icacls $denied /remove:d '*S-1-1-0' | Out-Null
    # 長いパスを消せて、ジャンクションの先を消さない rmdir を使う
    cmd /c rmdir /s /q "\\?\$root"
}

if ($failed) { exit 1 }
exit 0
