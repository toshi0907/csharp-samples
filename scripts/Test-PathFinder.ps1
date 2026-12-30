# PathFinder（フォルダとファイルを検索するフォーム アプリ）の検索処理と、画面からの検索・クリックで開く動作を確認する。
# マウスとエクスプローラーを使うので、Windows のデスクトップがある環境で実行する
param(
    [string]$ExePath = (Join-Path $PSScriptRoot '..\app\PathFinder\bin\Release\PathFinder.exe')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -Namespace PathFinderTest -Name Native -MemberDefinition @'
[DllImport("user32.dll")]
public static extern bool SetProcessDPIAware();
[DllImport("user32.dll")]
public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")]
public static extern void mouse_event(uint flags, uint x, uint y, uint data, UIntPtr extraInfo);
[DllImport("user32.dll")]
public static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
[DllImport("user32.dll", CharSet = CharSet.Unicode)]
public static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, string lParam);
'@
$null = [PathFinderTest.Native]::SetProcessDPIAware()
$ExePath = (Resolve-Path -LiteralPath $ExePath).ProviderPath
$null = [System.Reflection.Assembly]::LoadFrom($ExePath)
$failed = $false

function Wait-Until([scriptblock]$Condition, [int]$Seconds = 15) {
    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    while ($watch.Elapsed.TotalSeconds -lt $Seconds) {
        if (& $Condition) { return $true }
        Start-Sleep -Milliseconds 200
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
    $search = New-Object PathFinder.PathSearch $Folders, $Text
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

# 画面の要素を探す。起動した直後などでまだ見つからない場合は待ち、最後まで見つからなければ画面の要素の一覧を出力する
function Find-Element([string]$Property, [string]$Value) {
    $elementCondition = New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::"${Property}Property"), $Value
    $null = Wait-Until {
        $script:process.Refresh()
        $script:window = [System.Windows.Automation.AutomationElement]::FromHandle($script:process.MainWindowHandle)
        $script:element = $script:window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $elementCondition)
        $script:element -ne $null
    }
    if ($script:element -eq $null) {
        foreach ($item in $script:window.FindAll([System.Windows.Automation.TreeScope]::Subtree, [System.Windows.Automation.Condition]::TrueCondition)) {
            Write-Host ('{0} / {1} / {2}' -f $item.Current.ControlType.ProgrammaticName, $item.Current.AutomationId, $item.Current.Name)
        }
        throw "画面の要素が見つかりません: $Property = $Value"
    }
    return $script:element
}

function Set-Box([string]$Id, [string]$Value) {
    # 複数行の入力欄は ValuePattern に対応していないので、メッセージで設定する
    $null = [PathFinderTest.Native]::SendMessage([IntPtr](Find-Element 'AutomationId' $Id).Current.NativeWindowHandle, 0x000C, [IntPtr]::Zero, $Value) # WM_SETTEXT
}

# 要素の左端の近くを 1 回クリックする
function Invoke-Click([System.Windows.Automation.AutomationElement]$Element) {
    $bounds = $Element.Current.BoundingRectangle
    $null = [PathFinderTest.Native]::SetCursorPos([int]($bounds.Left + 15), [int]($bounds.Top + $bounds.Height / 2))
    Start-Sleep -Milliseconds 300
    [PathFinderTest.Native]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
    [PathFinderTest.Native]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
}

# エクスプローラーのウィンドウのうち、$Path を開いているものを返す
function Get-ExplorerWindows([string]$Path) {
    $suffix = $Path.Substring((Split-Path -Parent $root).Length)
    return @((New-Object -ComObject Shell.Application).Windows() | Where-Object {
        try { $_.Document.Folder.Self.Path.EndsWith($suffix, [StringComparison]::OrdinalIgnoreCase) } catch { $false }
    })
}

# 画面から検索し、結果の行を 1 回クリックして、フォルダが 1 つだけ開かれることを確認する
function Test-Click([string]$Name, [string]$Text, [string]$RowText, [string]$OpenedPath, [string]$SelectedName) {
    Set-Box 'SearchBox' $Text
    Invoke-Click (Find-Element 'AutomationId' 'SearchButton')
    $found = Wait-Until {
        $script:status = (Find-Element 'AutomationId' 'StatusLabel').Current.Name
        $script:status -like '完了しました。 見つかった数: 1 /*'
    }
    Write-Host $script:status
    Write-Result "$Name（検索）" $found
    $row = Find-Element 'Name' $RowText
    Invoke-Click $row
    $opened = Wait-Until { (Get-ExplorerWindows $OpenedPath).Count -gt 0 } 30
    Write-Result "$Name（フォルダを開く）" $opened
    if ($opened -and $SelectedName) {
        $selected = Wait-Until { @((Get-ExplorerWindows $OpenedPath)[0].Document.SelectedItems() | ForEach-Object { Split-Path -Leaf $_.Path }) -ccontains $SelectedName }
        Write-Result "$Name（ファイルの選択）" $selected
    }
    Start-Sleep -Seconds 1
    $windows = Get-ExplorerWindows $OpenedPath
    Write-Result "$Name（1 つだけ開く）" ($windows.Count -eq 1)
    $windows | ForEach-Object { $_.Quit() }
    $null = Wait-Until { (Get-ExplorerWindows $OpenedPath).Count -eq 0 }
}

$root = Join-Path ([System.IO.Path]::GetTempPath()) ('PathFinderTest_' + [Guid]::NewGuid().ToString('N'))
$root = (New-Item -ItemType Directory -Path $root).FullName
$denied = Join-Path $root 'denied'
$process = $null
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
    Test-Search '空のフォルダ' "$root\empty\" '*' @()
    Test-Search '二重引用符付きのパス' "`"$root\other`"" 'a.xls' @('other\a.xls')
    Test-Search '複数のフォルダ' @("$root\other", '', "$root\Report2024\") 'report' @('other\REPORT.txt', 'other\report_link\', $file)
    # 重なりや重複があっても、同じものを 2 回表示しない。リンクの先を指定した場合は、その中も調べる
    Test-Search '重なるフォルダ' @("$root\Report2024\sub", $root, "$root\OTHER", "$root\other") 'report' @('Report2024\', 'OTHER\REPORT.txt', 'OTHER\report_link\', $file) 1
    Test-Search 'リンクの先のフォルダ' @("$root\other", "$root\other\report_link\empty\..\Report2024") 'xlsx' @("other\report_link\$file")
    $search = New-Object PathFinder.PathSearch @("$root\missing", "$root\other"), 'a.xls'
    $count = $search.Run().Count
    Write-Host ($search.GetRootErrors() -join '|')
    Write-Result '存在しないフォルダがあっても続ける' ($count -eq 1 -and $search.GetRootErrors().Count -eq 1)
    $search = New-Object PathFinder.PathSearch $root, 'item*.dat'
    Write-Result '多くのファイル' ($search.Run().Count -eq 3000)
    $search = New-Object PathFinder.PathSearch 'C:\', '*'
    $search.Cancel()
    Write-Result '中止' ($search.Run().Count -eq 0 -and $search.IsCancelled)
    Test-Error 'フォルダの指定なし' { New-Object PathFinder.PathSearch @('', ' '), 'a' }
    Test-Error '相対パス' { New-Object PathFinder.PathSearch 'other', 'a' }
    Test-Error '空の検索文字列' { New-Object PathFinder.PathSearch $root, ' ' }

    $process = Start-Process -FilePath $ExePath -PassThru
    Write-Result '起動' (Wait-Until { $process.Refresh(); $process.MainWindowTitle -eq 'PathFinder' })
    # 他のウィンドウに隠れているとクリックできないので、最前面にする
    $null = [PathFinderTest.Native]::SetWindowPos($process.MainWindowHandle, [IntPtr](-1), 0, 0, 0, 0, 0x0003) # HWND_TOPMOST、位置と大きさは変えない
    Set-Box 'FolderBox' "$root\other`r`n$root\Report2024"
    Test-Click 'フォルダ' 'sub' 'フォルダ' (Join-Path $root 'Report2024\sub') ''
    Test-Click 'ファイル' '見積' 'ファイル' (Join-Path $root 'Report2024\sub') 'report, 見積 2024.xlsx'

    Write-Result '開いた後も起動したまま' (-not $process.HasExited)
    $null = $process.CloseMainWindow()
    Write-Result 'ウィンドウを閉じると終了する' ($process.WaitForExit(10000))
}
finally {
    if ($process -ne $null -and -not $process.HasExited) { $process.Kill(); $process.WaitForExit() }
    icacls $denied /remove:d '*S-1-1-0' | Out-Null
    # 長いパスを消せて、ジャンクションの先を消さない rmdir を使う
    cmd /c rmdir /s /q "\\?\$root"
}

if ($failed) { exit 1 }
exit 0
