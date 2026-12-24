# ClipOpen（クリップボードの内容を開くアプリ）を実行し、動作を確認する。
# クリップボードと既定のアプリを使うので、Windows のデスクトップがある環境で実行する（クリップボードの内容は上書きされる）
param(
    [string]$ExePath = (Join-Path $PSScriptRoot '..\app\ClipOpen\bin\Release\ClipOpen.exe')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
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

# アプリを実行して終了コードを返す。メッセージが表示された場合は $messageShown に記録して閉じる
function Invoke-App {
    $script:messageShown = $false
    $process = Start-Process -FilePath $script:exe -WorkingDirectory $script:root -PassThru
    $null = $process.Handle # 終了コードを取得できるよう、ハンドルを保持する
    $exited = Wait-Until {
        $process.Refresh()
        if (-not $process.HasExited -and $process.MainWindowTitle -eq 'ClipOpen') {
            $script:messageShown = $true
            $null = $process.CloseMainWindow()
        }
        $process.HasExited
    }
    if (-not $exited) { $process.Kill(); return -1 }
    return $process.ExitCode
}

function Set-FileDrop([string[]]$Paths) {
    $list = New-Object System.Collections.Specialized.StringCollection
    $list.AddRange($Paths)
    [System.Windows.Forms.Clipboard]::SetFileDropList($list)
}

function Set-Text([string]$Text) {
    [System.Windows.Forms.Clipboard]::SetText($Text)
}

# ファイルが設定したフォルダへコピーされ、コピー先のファイルが開かれることを確認する。
# 開かれたことは、自分のパスを記録するバッチ ファイルで確かめる
function Test-File([string]$Name, [scriptblock]$SetClipboard) {
    Remove-Item -LiteralPath $script:marker, $script:copied -ErrorAction SilentlyContinue
    & $SetClipboard
    $code = Invoke-App
    $opened = Wait-Until { (Test-Path -LiteralPath $script:marker) -and (Get-Content -LiteralPath $script:marker -Raw) }
    $actual = if ($opened) { (Get-Content -LiteralPath $script:marker -Raw).Trim() } else { '' }
    Write-Result $Name ($code -eq 0 -and $actual -eq $script:copied)
}

function Test-Folder([string]$Name, [string]$Path, [scriptblock]$SetClipboard) {
    & $SetClipboard
    $code = Invoke-App
    $shell = New-Object -ComObject Shell.Application
    $url = ([Uri]$Path).AbsoluteUri
    $opened = Wait-Until { @($shell.Windows() | Where-Object { $_.LocationURL -eq $url }).Count -gt 0 }
    @($shell.Windows() | Where-Object { $_.LocationURL -eq $url }) | ForEach-Object { $_.Quit() }
    Write-Result $Name ($code -eq 0 -and $opened)
}

function Test-Message([string]$Name, [scriptblock]$SetClipboard) {
    & $SetClipboard
    $code = Invoke-App
    Write-Result $Name ($code -eq 1 -and $script:messageShown)
}

$root = Join-Path ([System.IO.Path]::GetTempPath()) ('ClipOpenTest_' + [Guid]::NewGuid().ToString('N'))
$root = (New-Item -ItemType Directory -Path $root).FullName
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

    Test-File 'ファイル（コピー先のフォルダは作成する）' { Set-FileDrop $source }
    New-Item -ItemType Directory -Force $copyDir | Out-Null
    Test-File '複数のファイルは先頭だけ' { Set-FileDrop $source, $folder1 }
    Test-File 'ファイルのパス' { Set-Text $source }
    Test-File '二重引用符付きの複数行のパスは先頭だけ' { Set-Text "`r`n`"$source`"`r`n`"$folder1`"" }

    Set-Content -LiteralPath $copied -Value 'old'
    Set-FileDrop $source
    $code = Invoke-App
    Write-Result '同じ名前のファイルは上書き' ($code -eq 0 -and (Get-FileHash $source).Hash -eq (Get-FileHash $copied).Hash)

    Test-Folder 'フォルダ' $folder1 { Set-FileDrop $folder1 }
    Test-Folder 'フォルダのパス' $folder2 { Set-Text $folder2 }

    # 既定のブラウザーからのアクセスを受け取って確認する
    $listener = New-Object System.Net.Sockets.TcpListener ([System.Net.IPAddress]::Loopback, 0)
    $listener.Start()
    try {
        Set-Text "http://127.0.0.1:$($listener.LocalEndpoint.Port)/clip open"
        $code = Invoke-App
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
        Write-Result 'URL' ($code -eq 0 -and $request -like 'GET /clip%20open *')
    }
    finally {
        $listener.Stop()
    }

    Test-Message '該当なしのテキスト' { Set-Text 'hello <world>' }
    Test-Message 'http・https 以外の URL' { Set-Text 'ftp://example.com/' }
    Test-Message '存在しないパス' { Set-Text (Join-Path $root 'missing.txt') }
    Test-Message '二重に引用符で囲まれた URL' { Set-Text '""https://example.com/""' }
    # カレント ディレクトリは $root なので、どれも実際にあるファイルを指す
    Test-Message '相対パス' { Set-Text 'open me.cmd' }
    Test-Message 'ドライブの相対パス' { Set-Text ($root.Substring(0, 2) + 'open me.cmd') }
    Test-Message 'ドライブ名の無いパス' { Set-Text $source.Substring(2) }
    Test-Message '空のクリップボード' { [System.Windows.Forms.Clipboard]::Clear() }
    Test-Message 'コピー先のフォルダにあるファイル' { Set-FileDrop $copied }
}
finally {
    [System.Windows.Forms.Clipboard]::Clear()
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
}

if ($failed) { exit 1 }
exit 0
