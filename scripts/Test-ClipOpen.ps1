# ClipOpen（クリップボードの内容を開くフォーム アプリ）を実行し、ボタンの表示と押したときの動作を確認する。
# クリップボードと既定のアプリを使うので、Windows のデスクトップがある環境で実行する（クリップボードの内容は上書きされる）
param(
    [string]$ExePath = (Join-Path $PSScriptRoot '..\app\ClipOpen\bin\Release\ClipOpen.exe')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -Namespace ClipOpenTest -Name Native -MemberDefinition @'
[DllImport("user32.dll", CharSet = CharSet.Unicode)]
public static extern IntPtr FindWindow(string className, string windowName);
[DllImport("user32.dll")]
public static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
[DllImport("user32.dll")]
public static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
[DllImport("user32.dll")]
public static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
'@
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
    Write-Host "::error::ClipOpen: $Name"
    $script:failed = $true
}

# 表示されているボタンを、名前と UI オートメーションの要素の組で返す
function Get-Buttons {
    $buttons = @{}
    $script:process.Refresh()
    if ($script:process.HasExited -or $script:process.MainWindowHandle -eq [IntPtr]::Zero) { return $buttons }
    $window = [System.Windows.Automation.AutomationElement]::FromHandle($script:process.MainWindowHandle)
    $all = $window.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($element in $all) {
        # 表示の切り替え中に要素が無くなった場合は、次の確認で取得し直す
        try {
            $name = $element.Current.Name
            if (@('WEB', 'FOLDER', 'FILE') -ccontains $name -and -not $element.Current.IsOffscreen) { $buttons[$name] = $element }
        }
        catch [System.Windows.Automation.ElementNotAvailableException] { }
    }
    return $buttons
}

# 表示されるボタンが $Expected（名前を空白で区切る）になるまで待つ
function Wait-Buttons([string]$Expected) {
    $names = @($Expected -split ' ' | Where-Object { $_ } | Sort-Object) -join ' '
    return Wait-Until {
        $script:shown = @((Get-Buttons).Keys | Sort-Object) -join ' '
        $script:shown -eq $names
    }
}

# ボタンを押す。メッセージが表示されても止まらないように、メッセージを送るだけにする
function Invoke-Button([string]$Name) {
    $button = (Get-Buttons)[$Name]
    if ($button -eq $null) { return }
    $null = [ClipOpenTest.Native]::PostMessage([IntPtr]$button.Current.NativeWindowHandle, 0x00F5, [IntPtr]::Zero, [IntPtr]::Zero) # BM_CLICK
}

# アプリのメッセージのウィンドウ ハンドルを返す（表示されていない場合は 0）
function Get-MessageHandle {
    $dialog = [ClipOpenTest.Native]::FindWindow('#32770', 'ClipOpen')
    $processId = [uint32]0
    if ($dialog -ne [IntPtr]::Zero) { $null = [ClipOpenTest.Native]::GetWindowThreadProcessId($dialog, [ref]$processId) }
    if ($processId -ne $script:process.Id) { return [IntPtr]::Zero }
    return $dialog
}

# アプリのメッセージが表示されたら閉じて true を返す
function Close-Message {
    return Wait-Until {
        $dialog = Get-MessageHandle
        if ($dialog -eq [IntPtr]::Zero) { return $false }
        $null = [ClipOpenTest.Native]::PostMessage($dialog, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) # WM_CLOSE
        return $true
    }
}

function Set-FileDrop([string[]]$Paths) {
    $list = New-Object System.Collections.Specialized.StringCollection
    $list.AddRange($Paths)
    [System.Windows.Forms.Clipboard]::SetFileDropList($list)
}

function Set-Text([string]$Text) {
    [System.Windows.Forms.Clipboard]::SetText($Text)
}

# FILE ボタンで、ファイルが設定したフォルダへコピーされ、コピー先のファイルが開かれることを確認する。
# 開かれたことは、自分のパスを記録するバッチ ファイルで確かめる
function Test-File([string]$Name, [scriptblock]$SetClipboard) {
    Test-Buttons "$Name（いったん非表示）" { Set-Text 'none' } ''
    Remove-Item -LiteralPath $script:marker, $script:copied -ErrorAction SilentlyContinue
    & $SetClipboard
    $shown = Wait-Buttons 'FILE FOLDER'
    Invoke-Button 'FILE'
    $opened = Wait-Until { (Test-Path -LiteralPath $script:marker) -and (Get-Content -LiteralPath $script:marker -Raw) }
    $actual = if ($opened) { (Get-Content -LiteralPath $script:marker -Raw).Trim() } else { '' }
    Write-Result $Name ($shown -and $actual -eq $script:copied)
}

# FOLDER ボタンで、$Path がエクスプローラーで開かれることを確認する
function Test-Folder([string]$Name, [string]$Path, [string]$Buttons, [scriptblock]$SetClipboard) {
    Test-Buttons "$Name（いったん非表示）" { Set-Text 'none' } ''
    & $SetClipboard
    $shown = Wait-Buttons $Buttons
    Invoke-Button 'FOLDER'
    $shell = New-Object -ComObject Shell.Application
    $url = ([Uri]$Path).AbsoluteUri
    $opened = Wait-Until { @($shell.Windows() | Where-Object { $_.LocationURL -eq $url }).Count -gt 0 }
    @($shell.Windows() | Where-Object { $_.LocationURL -eq $url }) | ForEach-Object { $_.Quit() }
    Write-Result $Name ($shown -and $opened)
}

function Test-Buttons([string]$Name, [scriptblock]$SetClipboard, [string]$Expected) {
    & $SetClipboard
    $passed = Wait-Buttons $Expected
    if (-not $passed) { Write-Host "表示されたボタン: $script:shown" }
    Write-Result $Name $passed
}

# ボタンが表示されない内容を確認する。直前にボタンを表示させて、非表示に変わることを確かめる
function Test-NoButton([string]$Name, [scriptblock]$SetClipboard) {
    Test-Buttons "$Name（直前）" { Set-Text $script:folder1 } 'FOLDER'
    Test-Buttons $Name $SetClipboard ''
}

$root = Join-Path ([System.IO.Path]::GetTempPath()) ('ClipOpenTest_' + [Guid]::NewGuid().ToString('N'))
$root = (New-Item -ItemType Directory -Path $root).FullName
$process = $null
try {
    # 設定を書き換えるので、アプリはコピーしたものを実行する
    $appDir = Join-Path $root 'app'
    Copy-Item -LiteralPath (Split-Path -Parent (Resolve-Path -LiteralPath $ExePath)) -Destination $appDir -Recurse
    $exe = Join-Path $appDir 'ClipOpen.exe'
    $copyDir = Join-Path $root 'copy'
    [xml]$config = Get-Content -LiteralPath "$exe.config" -Encoding UTF8
    $config.configuration.appSettings.add.value = '%CLIPOPEN_TEST_ROOT%\copy'
    $config.Save("$exe.config")
    $env:CLIPOPEN_TEST_ROOT = $root

    $marker = Join-Path $root 'marker.txt'
    $source = Join-Path $root 'open me.cmd'
    $copied = Join-Path $copyDir 'open me.cmd'
    Set-Content -LiteralPath $source -Encoding ASCII -Value '@echo off', '>"%CLIPOPEN_TEST_ROOT%\marker.txt" echo %~f0'
    $folder1 = (New-Item -ItemType Directory -Path (Join-Path $root 'folder1')).FullName
    $folder2 = (New-Item -ItemType Directory -Path (Join-Path $root 'folder2')).FullName
    $folder3 = (New-Item -ItemType Directory -Path (Join-Path $root 'folder3')).FullName

    $process = Start-Process -FilePath $exe -WorkingDirectory $root -PassThru
    Write-Result '起動' (Wait-Until { $process.Refresh(); $process.MainWindowTitle -eq 'ClipOpen' })
    # ボタンは他のウィンドウ（エクスプローラーやブラウザー）に隠れているとクリックできないので、最前面にする
    $null = [ClipOpenTest.Native]::SetWindowPos($process.MainWindowHandle, [IntPtr](-1), 0, 0, 0, 0, 0x0003) # HWND_TOPMOST、位置と大きさは変えない

    Test-File 'ファイル（コピー先のフォルダは作成する）' { Set-FileDrop $source }
    New-Item -ItemType Directory -Force $copyDir | Out-Null
    Test-File '複数のファイルは先頭だけ' { Set-FileDrop $source, $folder1 }
    Test-File 'ファイルのパス' { Set-Text $source }
    Test-File '二重引用符付きの複数行のパスは先頭だけ' { Set-Text "`r`n`"$source`"`r`n`"$folder1`"" }

    Test-Buttons '同じ名前のファイルは上書き（いったん非表示）' { Set-Text 'none' } ''
    Set-Content -LiteralPath $copied -Value 'old'
    Test-Buttons '同じ名前のファイルは上書き（表示）' { Set-FileDrop $source } 'FILE FOLDER'
    Invoke-Button 'FILE'
    Write-Result '同じ名前のファイルは上書き' (Wait-Until { (Get-FileHash $source).Hash -eq (Get-FileHash $copied).Hash })

    # 変更したコピーは終了時に残ることを確認するため、開かれた（コピーが終わった）後に変更する
    $edited = Join-Path $root 'edited.cmd'
    $editedCopy = Join-Path $copyDir 'edited.cmd'
    Copy-Item -LiteralPath $source -Destination $edited
    Remove-Item -LiteralPath $marker -ErrorAction SilentlyContinue
    Test-Buttons '変更するコピー（いったん非表示）' { Set-Text 'none' } ''
    Test-Buttons '変更するコピー（表示）' { Set-FileDrop $edited } 'FILE FOLDER'
    Invoke-Button 'FILE'
    # 直前の確認で開いたバッチ ファイルが遅れて記録することがあるので、記録されたパスまで確認する
    Write-Result '変更するコピー' (Wait-Until { (Test-Path -LiteralPath $marker) -and "$(Get-Content -LiteralPath $marker -Raw)".Trim() -eq $editedCopy })
    Add-Content -LiteralPath $editedCopy -Value 'rem edited'
    $unrelated = Join-Path $copyDir 'unrelated.txt'
    Set-Content -LiteralPath $unrelated -Value 'unrelated'

    Test-Folder 'フォルダ' $folder1 'FOLDER' { Set-FileDrop $folder1 }
    Test-Folder 'フォルダのパス' $folder2 'FOLDER' { Set-Text $folder2 }
    $nested = Join-Path $folder3 'nested.txt'
    Set-Content -LiteralPath $nested -Value 'nested'
    Test-Folder 'ファイルがあるフォルダ' $folder3 'FILE FOLDER' { Set-Text $nested }

    # 同じ内容のままでも、ファイルの削除と作成が表示に反映される
    Test-Buttons '削除されたファイル' { Remove-Item -LiteralPath $nested } ''
    Test-Buttons '作成されたファイル' { Set-Content -LiteralPath $nested -Value 'nested' } 'FILE FOLDER'

    # 既定のブラウザーからのアクセスを受け取って確認する
    $listener = New-Object System.Net.Sockets.TcpListener ([System.Net.IPAddress]::Loopback, 0)
    $listener.Start()
    try {
        Set-Text "http://127.0.0.1:$($listener.LocalEndpoint.Port)/clip open"
        Test-Buttons 'URL（表示）' { } 'WEB'
        Invoke-Button 'WEB'
        # ブラウザーはリクエストを送らない接続（事前接続）もするので、リクエストが届くまで順に受け取る
        $script:request = ''
        $null = Wait-Until {
            if ($listener.Pending()) {
                $client = $listener.AcceptTcpClient()
                $client.ReceiveTimeout = 2000
                try { $script:request = (New-Object System.IO.StreamReader $client.GetStream()).ReadLine() }
                catch { Write-Host "接続からリクエストを読み取れませんでした: $($_.Exception.Message)" }
                finally { $client.Close() }
            }
            [bool]$script:request
        } 30
        Write-Host "request: $request"
        Write-Result 'URL' ($request -like 'GET /clip%20open *')
    }
    finally {
        $listener.Stop()
    }

    Test-NoButton '該当なしのテキスト' { Set-Text 'hello <world>' }
    Test-NoButton 'http・https 以外の URL' { Set-Text 'ftp://example.com/' }
    Test-NoButton '存在しないパス' { Set-Text (Join-Path $root 'missing.txt') }
    Test-NoButton '二重に引用符で囲まれた URL' { Set-Text '""https://example.com/""' }
    # カレント ディレクトリは $root なので、どれも実際にあるファイルを指す
    Test-NoButton '相対パス' { Set-Text 'open me.cmd' }
    Test-NoButton 'ドライブの相対パス' { Set-Text ($root.Substring(0, 2) + 'open me.cmd') }
    Test-NoButton 'ドライブ名の無いパス' { Set-Text $source.Substring(2) }
    Test-NoButton '空のクリップボード' { [System.Windows.Forms.Clipboard]::Clear() }

    Test-Buttons 'コピー先のフォルダにあるファイル（表示）' { Set-FileDrop $copied } 'FILE FOLDER'
    Invoke-Button 'FILE'
    Write-Result 'コピー先のフォルダにあるファイル' (Close-Message)

    Write-Result 'ボタンを押した後も起動したまま' (-not $process.HasExited)
    # メッセージが閉じ終わるまではウィンドウが無効で閉じる要求が無視されるので、終了するまで繰り返す
    $null = Wait-Until { (Get-MessageHandle) -eq [IntPtr]::Zero }
    $script:notified = $false
    $closed = Wait-Until {
        if ($process.HasExited) { return $true }
        $dialog = Get-MessageHandle
        if ($dialog -ne [IntPtr]::Zero) {
            $script:notified = $true
            $null = [ClipOpenTest.Native]::PostMessage($dialog, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) # WM_CLOSE
            return $false
        }
        $null = $process.CloseMainWindow()
        return $false
    }
    Write-Result 'ウィンドウを閉じると終了する' $closed
    Write-Result '終了するとコピーを削除する' ($closed -and -not (Test-Path -LiteralPath $copied))
    Write-Host "知らせた: $notified、残っている: $(Test-Path -LiteralPath $editedCopy)"
    Write-Result '変更したコピーは残して知らせる' ($notified -and (Test-Path -LiteralPath $editedCopy))
    Write-Result '元のファイルとほかのファイルは削除しない' ((Test-Path -LiteralPath $source) -and (Test-Path -LiteralPath $unrelated))
}
finally {
    if ($process -ne $null -and -not $process.HasExited) { $process.Kill(); $process.WaitForExit() }
    [System.Windows.Forms.Clipboard]::Clear()
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
}

if ($failed) { exit 1 }
exit 0
