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
[DllImport("user32.dll", CharSet = CharSet.Unicode)]
public static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, System.Text.StringBuilder lParam);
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
            if (@('WEB', 'FOLDER', 'FILE', 'ISSUE') -ccontains $name -and -not $element.Current.IsOffscreen) { $buttons[$name] = $element }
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

# ウィンドウの下部に表示されている内容（ラベルの文字列）を返す
function Get-ContentText {
    $script:process.Refresh()
    if ($script:process.HasExited -or $script:process.MainWindowHandle -eq [IntPtr]::Zero) { return $null }
    $window = [System.Windows.Automation.AutomationElement]::FromHandle($script:process.MainWindowHandle)
    # ラベルはコントロールの種類（Text）では見つからないことがあるので、ウィンドウ クラスの名前で探す
    $script:elements = @()
    $all = $window.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($element in $all) {
        try {
            $current = $element.Current
            if ($current.ClassName -like '*.STATIC.*') {
                # Name では & が取り除かれるので、ウィンドウの文字列をそのまま読み取る
                $text = New-Object System.Text.StringBuilder 1024
                $null = [ClipOpenTest.Native]::SendMessage([IntPtr]$current.NativeWindowHandle, 0x000D, [IntPtr]$text.Capacity, $text) # WM_GETTEXT
                return $text.ToString()
            }
            $script:elements += "$($current.ControlType.ProgrammaticName) $($current.ClassName)"
        }
        catch [System.Windows.Automation.ElementNotAvailableException] { }
    }
    return $null
}

# 表示されているボタンに合わせて、下部の内容が $Expected になることを確認する
function Test-Content([string]$Name, [string]$Expected) {
    $passed = Wait-Until {
        $script:contentText = Get-ContentText
        $script:contentText -ne $null -and $script:contentText -ceq $Expected
    } 5
    if (-not $passed) {
        if ($script:contentText -eq $null) { Write-Host "ラベルが見つかりません: $($script:elements -join ', ')" }
        else { Write-Host "表示された内容: $script:contentText" }
    }
    Write-Result "$Name（内容の表示）" $passed
}

# ボタンを押す。メッセージが表示されても止まらないように、メッセージを送るだけにする
function Invoke-Button([string]$Name) {
    $button = (Get-Buttons)[$Name]
    if ($button -eq $null) { return }
    $null = [ClipOpenTest.Native]::PostMessage([IntPtr]$button.Current.NativeWindowHandle, 0x00F5, [IntPtr]::Zero, [IntPtr]::Zero) # BM_CLICK
}

# アプリのメッセージが表示されたら閉じて true を返す
function Close-Message {
    return Wait-Until {
        $dialog = [ClipOpenTest.Native]::FindWindow('#32770', 'ClipOpen')
        $processId = [uint32]0
        if ($dialog -ne [IntPtr]::Zero) { $null = [ClipOpenTest.Native]::GetWindowThreadProcessId($dialog, [ref]$processId) }
        if ($processId -ne $script:process.Id) { return $false }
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
    Test-Content "$Name（直前）" 'folder1'
    Test-Buttons $Name $SetClipboard ''
    Test-Content $Name ''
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

    Test-Folder 'フォルダ' $folder1 'FOLDER' { Set-FileDrop $folder1 }
    Test-Folder 'フォルダのパス' $folder2 'FOLDER' { Set-Text $folder2 }
    $nested = Join-Path $folder3 'nested.txt'
    Set-Content -LiteralPath $nested -Value 'nested'
    Test-Folder 'ファイルがあるフォルダ' $folder3 'FILE FOLDER' { Set-Text $nested }

    Test-Content 'ファイルのパス' 'nested.txt'

    # 同じ内容のままでも、ファイルの削除と作成が表示に反映される
    Test-Buttons '削除されたファイル' { Remove-Item -LiteralPath $nested } ''
    Test-Content '削除されたファイル' ''
    Test-Buttons '作成されたファイル' { Set-Content -LiteralPath $nested -Value 'nested' } 'FILE FOLDER'
    Test-Content '作成されたファイル' 'nested.txt'

    Test-Buttons 'ドロップ リストのファイル' { Set-FileDrop $source } 'FILE FOLDER'
    Test-Content 'ドロップ リストのファイル' 'open me.cmd'
    $ampersand = (New-Item -ItemType Directory -Path (Join-Path $root 'a & b')).FullName
    Test-Buttons '末尾に区切り文字があるフォルダのパス' { Set-Text "$ampersand\" } 'FOLDER'
    Test-Content '末尾に区切り文字があるフォルダのパス' 'a & b'
    $drive = [System.IO.Path]::GetPathRoot($root)
    Test-Buttons 'ドライブのルート' { Set-Text $drive } 'FOLDER'
    Test-Content 'ドライブのルート' $drive

    # 既定のブラウザーからのアクセスを受け取って確認する
    $listener = New-Object System.Net.Sockets.TcpListener ([System.Net.IPAddress]::Loopback, 0)
    $listener.Start()
    try {
        Set-Text "http://127.0.0.1:$($listener.LocalEndpoint.Port)/clip open"
        Test-Buttons 'URL（表示）' { } 'WEB'
        Test-Content 'URL' "http://127.0.0.1:$($listener.LocalEndpoint.Port)/clip open"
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
    Test-NoButton '無害化された URL（本体では変換しない）' { Set-Text 'hxxps://example[.]com/' }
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
    $closed = Wait-Until {
        if ($process.HasExited) { return $true }
        $null = $process.CloseMainWindow()
        return $false
    }
    Write-Result 'ウィンドウを閉じると終了する' $closed

    # ClipOpenPanel と ClipOpenTarget を継承したアプリを作り、追加したボタンと差し替えた処理、元のボタンの動作を確認する。
    # Add-Type では .exe のアプリを作りにくいので、.NET Framework 付属の C# 5.0 のコンパイラーを使う。コピー先は CopyDirectory で指定する
    $issueMarker = Join-Path $root 'issue.txt'
    $extendedExe = Join-Path $appDir 'ClipOpenEx.exe'
    $references = [string[]]@((Join-Path $appDir 'CommonUtil.dll'), 'System.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll')
    $parameters = New-Object System.CodeDom.Compiler.CompilerParameters -ArgumentList $references, $extendedExe
    $parameters.GenerateExecutable = $true
    $parameters.CompilerOptions = '/target:winexe'
    $parameters.TreatWarningsAsErrors = $true
    $provider = New-Object Microsoft.CSharp.CSharpCodeProvider
    $compiled = $provider.CompileAssemblyFromSource($parameters, @'
using System;
using System.IO;
using System.Windows.Forms;
using CommonUtil;

namespace ClipOpenEx
{
    public class ExtendedProgram
    {
        [STAThread]
        public static void Main()
        {
            var panel = new ExtendedPanel();
            panel.CopyDirectory = Path.Combine(Environment.GetEnvironmentVariable("CLIPOPEN_TEST_ROOT"), "copy");
            panel.Dock = DockStyle.Fill;

            var form = new Form();
            form.Text = "ClipOpen";
            form.ClientSize = new System.Drawing.Size(480, 96);
            form.Controls.Add(panel);
            Application.Run(form);
        }
    }

    public class ExtendedPanel : ClipOpenPanel
    {
        private readonly Button issueButton;

        public ExtendedPanel()
        {
            issueButton = AddButton("ISSUE", (sender, e) => Open(OpenIssue));
        }

        protected override ClipOpenTarget CreateTarget()
        {
            return new ExtendedTarget();
        }

        protected override void ShowTarget(ClipOpenTarget value)
        {
            base.ShowTarget(value);
            issueButton.Visible = ((ExtendedTarget)value).IssueNumber != null;
        }

        protected override string ConvertContent(string value, bool fromFileDrop)
        {
            if (value == "null")
            {
                return null;
            }

            if (fromFileDrop || !value.StartsWith("hxxp", StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }

            return "http" + value.Substring(4).Replace("[:]", ":").Replace("[.]", ".");
        }

        private string OpenIssue()
        {
            string number = ((ExtendedTarget)Target).IssueNumber;
            if (number == "0")
            {
                return "番号が正しくありません。";
            }

            File.WriteAllText(Path.Combine(Environment.GetEnvironmentVariable("CLIPOPEN_TEST_ROOT"), "issue.txt"), number);
            return null;
        }
    }

    public class ExtendedTarget : ClipOpenTarget
    {
        public string IssueNumber { get; private set; }

        public override void Load(string content, bool isFileDrop)
        {
            base.Load(content, isFileDrop);
            if (!isFileDrop && content.StartsWith("#", StringComparison.Ordinal))
            {
                IssueNumber = content.Substring(1);
            }
        }
    }
}
'@)
    $compiled.Errors | ForEach-Object { Write-Host $_ }
    Write-Result '継承したアプリのコンパイル' (-not $compiled.Errors.HasErrors)

    Set-Text 'none'
    $process = Start-Process -FilePath $extendedExe -WorkingDirectory $root -PassThru
    Write-Result '継承したアプリの起動' (Wait-Until { $process.Refresh(); $process.MainWindowTitle -eq 'ClipOpen' })
    $null = [ClipOpenTest.Native]::SetWindowPos($process.MainWindowHandle, [IntPtr](-1), 0, 0, 0, 0, 0x0003)
    Test-Buttons '継承したアプリの追加したボタン（表示）' { Set-Text '#123' } 'ISSUE'
    Test-Content '継承したアプリの追加したボタン' '#123'
    Invoke-Button 'ISSUE'
    Write-Result '継承したアプリの追加したボタン' (Wait-Until { (Test-Path -LiteralPath $issueMarker) -and (Get-Content -LiteralPath $issueMarker -Raw) -eq '123' })
    Test-Buttons '継承したアプリの事前変換' { Set-Text 'hxxps[:]//example[.]com/a?b=1&c=2' } 'WEB'
    Test-Content '継承したアプリの事前変換' 'https://example.com/a?b=1&c=2'
    Test-Buttons '継承したアプリの事前変換が null' { Set-Text 'null' } ''
    Test-Content '継承したアプリの事前変換が null' ''
    Test-File '継承したアプリの FILE ボタン' { Set-FileDrop $source }
    Test-Buttons '継承したアプリのエラー（表示）' { Set-Text '#0' } 'ISSUE'
    Invoke-Button 'ISSUE'
    Write-Result '継承したアプリのエラー' (Close-Message)
}
finally {
    if ($process -ne $null -and -not $process.HasExited) { $process.Kill(); $process.WaitForExit() }
    [System.Windows.Forms.Clipboard]::Clear()
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
}

if ($failed) { exit 1 }
exit 0
