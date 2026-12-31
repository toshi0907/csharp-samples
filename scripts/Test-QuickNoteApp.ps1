# QuickNoteApp（クイックメモ）の保存・一覧・読み込み・削除と、画像の保存・コピー、設定ファイルの扱いを確認する。
# クリップボードとエクスプローラーを使うので、Windows のデスクトップがある環境で実行する（クリップボードの内容は上書きされる）
param(
    [string]$ExePath = (Join-Path $PSScriptRoot '..\app\QuickNoteApp\bin\Release\QuickNoteApp.exe')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -Namespace QuickNoteAppTest -Name Native -MemberDefinition @'
[DllImport("user32.dll", CharSet = CharSet.Unicode)]
public static extern IntPtr FindWindow(string className, string windowName);
[DllImport("user32.dll")]
public static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
[DllImport("user32.dll", CharSet = CharSet.Unicode)]
public static extern uint GetDlgItemText(IntPtr dialog, int id, System.Text.StringBuilder text, int maxCount);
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
        Start-Pumping 100
    }
    return $false
}

function Write-Result([string]$Name, [bool]$Passed) {
    if ($Passed) { Write-Host "OK: $Name"; return }
    Write-Host "::error::QuickNoteApp: $Name"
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

# 一覧にある、指定した名前のコントロールを上から順に返す
function Get-Rows([string]$Page, [string]$Name) {
    return @((Get-Control $Page).Controls | Where-Object { $_.Name -eq $Name } | Sort-Object Top)
}

function Get-FileNames([string]$Page) {
    return @(Get-Rows $Page 'FileButton' | ForEach-Object { $_.Text }) -join '|'
}

function Get-Status {
    return (Get-Control 'StatusLabel').Text
}

function Invoke-Button($Button) {
    $Button.PerformClick()
    Start-Pumping 50
}

# 保護メンバー（OnClick、OnKeyDown など）を呼んで、利用者の操作と同じイベントを発生させる
function Invoke-Event($Control, [string]$Method, $EventArgs) {
    $flags = [System.Reflection.BindingFlags]'Instance, NonPublic'
    $null = [System.Windows.Forms.Control].GetMethod($Method, $flags).Invoke($Control, [object[]]@($EventArgs.PSObject.BaseObject))
    Start-Pumping 50
}

function Send-Key([System.Windows.Forms.Keys]$Key) {
    $e = New-Object System.Windows.Forms.KeyEventArgs $Key
    Invoke-Event (Get-Control 'InputBox') 'OnKeyDown' $e
    return $e.SuppressKeyPress
}

function New-Picture([int]$Width, [int]$Height, [System.Drawing.Color]$Color) {
    $bitmap = New-Object System.Drawing.Bitmap $Width, $Height
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.Clear($Color)
    $graphics.Dispose()
    return $bitmap
}

# 設定を書き換えたアプリを起動する
function Start-App([string]$SaveFolder, [string]$TrashFolder) {
    [xml]$config = Get-Content -LiteralPath "$script:exe.config" -Encoding UTF8
    foreach ($add in $config.configuration.appSettings.SelectNodes('add')) {
        if ($add.key -eq 'SaveFolderPath') { $add.value = $SaveFolder }
        if ($add.key -eq 'TrashFolderPath') { $add.value = $TrashFolder }
    }
    $config.Save("$script:exe.config")
    $script:process = Start-Process -FilePath $script:exe -PassThru
}

function Stop-App {
    if ($script:process -ne $null -and -not $script:process.HasExited) { $script:process.Kill(); $null = $script:process.WaitForExit(10000) }
    $script:process = $null
}

# 設定に問題がある場合のメッセージを確認する。パスが含まれないことも確認する
function Test-SettingError([string]$Name, [string]$SaveFolder, [string]$TrashFolder) {
    Start-App $SaveFolder $TrashFolder
    $script:message = ''
    $null = Wait-Until {
        $dialog = [QuickNoteAppTest.Native]::FindWindow('#32770', 'QuickNoteApp')
        $processId = [uint32]0
        if ($dialog -ne [IntPtr]::Zero) { $null = [QuickNoteAppTest.Native]::GetWindowThreadProcessId($dialog, [ref]$processId) }
        if ($processId -ne $script:process.Id) { return $false }
        $text = New-Object System.Text.StringBuilder 1024
        $null = [QuickNoteAppTest.Native]::GetDlgItemText($dialog, 0xFFFF, $text, $text.Capacity)
        $script:message = $text.ToString()
        return $script:message -ne ''
    }
    Write-Result $Name ($script:message -like '*SaveFolderPath*TrashFolderPath*' -and -not $script:message.Contains((Split-Path -Leaf $script:root)))
    Stop-App
}

$root = Join-Path ([System.IO.Path]::GetTempPath()) ('QuickNoteAppTest_' + [Guid]::NewGuid().ToString('N'))
$root = (New-Item -ItemType Directory -Path $root).FullName
$process = $null
$form = $null
try {
    Test-Error '相対パスは使わない' { New-Object QuickNoteApp.NoteStore 'Notes', "$root\Trash" }
    Test-Error 'ドライブの無いパスは使わない' { New-Object QuickNoteApp.NoteStore '\Notes', "$root\Trash" }
    Test-Error '同じフォルダは使わない' { New-Object QuickNoteApp.NoteStore "$root\Notes", "$root\NOTES\" }

    $notes = Join-Path $root 'Notes'
    $trash = Join-Path $root 'Trash'
    $store = New-Object QuickNoteApp.NoteStore $notes, $trash
    $form = New-Object QuickNoteApp.QuickNoteForm $store
    $form.Show()
    Start-Pumping 300
    Write-Result 'フォルダが無ければ作成する' ((Test-Path -LiteralPath $notes) -and (Test-Path -LiteralPath $trash))
    $inputBox = Get-Control 'InputBox'
    $firstName = (Get-Control 'FileNameLabel').Text
    Write-Result 'ファイル名の形式' ($firstName -cmatch '^QuickNote_\d{8}_\d{4}_\d{2}_\d{3}\.txt$')

    Invoke-Button (Get-Control 'SaveButton')
    Test-Equal '空の場合は保存しない' 0 @(Get-ChildItem -LiteralPath $notes).Count
    Write-Host (Get-Status)

    $inputBox.Text = "メモ1`r`n2 行目"
    Invoke-Button (Get-Control 'SaveButton')
    Test-Equal '保存ボタンで保存' $inputBox.Text ([System.IO.File]::ReadAllText((Join-Path $notes $firstName)))
    Test-Equal '保存したメモを一覧に表示' "$firstName|$($inputBox.Text)" "$(Get-FileNames 'TextPage')|$((Get-Rows 'TextPage' 'NoteBox')[0].Text)"
    $inputBox.Text = 'メモ1 変更'
    Test-Equal 'Ctrl+Enter で上書き保存' 'True|1|メモ1 変更' "$(Send-Key 'Control, Return')|$(@(Get-ChildItem -LiteralPath $notes).Count)|$([System.IO.File]::ReadAllText((Join-Path $notes $firstName)))"
    Write-Result 'Enter だけでは保存しない' (-not (Send-Key 'Return'))

    Invoke-Button (Get-Control 'NewButton')
    $secondName = (Get-Control 'FileNameLabel').Text
    Test-Equal '新規で入力欄を残したままファイル名を変える' 'True|メモ1 変更' "$($secondName -cne $firstName)|$($inputBox.Text)"
    $inputBox.Text = 'メモ2'
    Test-Equal 'Shift+Enter で保存' "True|$secondName|$firstName" "$(Send-Key 'Shift, Return')|$(Get-FileNames 'TextPage')"

    Invoke-Button (Get-Rows 'TextPage' 'FileButton')[1]
    Test-Equal 'ファイル名のクリックで読み込む' "$firstName|メモ1 変更" "$((Get-Control 'FileNameLabel').Text)|$($inputBox.Text)"

    # ごみ箱に同じ名前のファイルがある場合は、上書きしない
    [System.IO.File]::WriteAllText((Join-Path $trash $firstName), 'old')
    Invoke-Button (Get-Rows 'TextPage' 'DeleteButton')[1]
    Test-Equal '削除したメモを一覧から消す' $secondName (Get-FileNames 'TextPage')
    $trashed = @(Get-ChildItem -LiteralPath $trash | Sort-Object { $_.Name.Length } | ForEach-Object { [System.IO.File]::ReadAllText($_.FullName) }) -join '|'
    Test-Equal 'ごみ箱フォルダーへ上書きせずに移動' 'old|メモ1 変更' $trashed

    # 一覧の件数と、長いメモ・別の改行や文字コードのメモ・対象にしないファイル
    foreach ($i in 10..69) { [System.IO.File]::WriteAllText((Join-Path $notes "a$i.txt"), "no$i") }
    [System.IO.File]::WriteAllText((Join-Path $notes 'z1.txt'), ((1..500) -join "`n"))
    [System.IO.File]::WriteAllText((Join-Path $notes 'z2 & a.txt'), "日本`n語", [System.Text.Encoding]::GetEncoding(932))
    [System.IO.File]::WriteAllText((Join-Path $notes 'z3.txtx'), 'x')
    Invoke-Button (Get-Control 'NewButton')
    $names = (Get-FileNames 'TextPage').Split('|')
    Test-Equal '新しい順に最大 50 件' "50|z2 & a.txt|z1.txt|$secondName|a69.txt|a23.txt" "$($names.Count)|$($names[0..3] -join '|')|$($names[49])"
    $boxes = Get-Rows 'TextPage' 'NoteBox'
    Test-Equal 'LF と Shift_JIS のメモを読み込む' "日本`r`n語" $boxes[0].Text
    Test-Equal '長いメモは高さを制限してスクロールする' '600|Vertical|None' "$($boxes[1].Height)|$($boxes[1].ScrollBars)|$($boxes[0].ScrollBars)"
    $page = Get-Control 'TextPage'
    $wheel = New-Object System.Windows.Forms.HandledMouseEventArgs 'None', 0, 0, 0, -120
    Invoke-Event $boxes[0] 'OnMouseWheel' $wheel
    Test-Equal 'ホイールで一覧をスクロール' '-120|True' "$($page.AutoScrollPosition.Y)|$($wheel.Handled)"
    $form.Width += 100
    Start-Pumping 100
    Write-Result '幅に合わせて並べ直す' ($boxes[0].Width -gt $page.ClientSize.Width - 10 -and $boxes[0].Width -le $page.ClientSize.Width -and -not $page.HorizontalScroll.Visible)
    Test-Equal '並べ直してもスクロール位置を保つ' -120 $page.AutoScrollPosition.Y

    # 画像。壊れたファイルがあっても、ほかの画像は表示する
    (Get-Control 'Tabs').SelectedTab = Get-Control 'ImagePage'
    Start-Pumping 100
    [CommonUtil.ClipboardUtility]::SetText('text')
    Invoke-Button (Get-Control 'SaveImageButton')
    Test-Equal '画像が無ければ保存しない' 'クリップボードに画像がありません。|0' "$(Get-Status)|$(@(Get-ChildItem -LiteralPath $notes -Filter *.png).Count)"
    $picture = New-Picture 600 800 ([System.Drawing.Color]::Red)
    [CommonUtil.ClipboardUtility]::SetImage($picture)
    $picture.Dispose()
    [System.IO.File]::WriteAllText((Join-Path $notes 'broken.png'), 'broken')
    $textName = (Get-Control 'FileNameLabel').Text
    Invoke-Button (Get-Control 'SaveImageButton')
    Test-Equal '画像を保存してもテキストのファイル名は変えない' $textName (Get-Control 'FileNameLabel').Text
    $imageName = (Get-FileNames 'ImagePage').Split('|')[0]
    Write-Result '画像を PNG で保存' ((Get-Status) -ceq '画像を保存しました。' -and $imageName -cmatch '^QuickNote_\d{8}_\d{4}_\d{2}_\d{3}\.png$')
    Test-Equal '読み込めない画像があっても一覧を表示' '2|1|1' "$((Get-Rows 'ImagePage' 'FileButton').Count)|$((Get-Rows 'ImagePage' 'NotePicture').Count)|$((Get-Rows 'ImagePage' 'ErrorLabel').Count)"
    $signature = [System.IO.File]::ReadAllBytes((Join-Path $notes $imageName))[1..3]
    Test-Equal 'PNG 形式' 'PNG' ([System.Text.Encoding]::ASCII.GetString([byte[]]$signature))
    [CommonUtil.ClipboardUtility]::Clear()
    Invoke-Event (Get-Rows 'ImagePage' 'NotePicture')[0] 'OnClick' ([System.EventArgs]::Empty)
    $copied = [CommonUtil.ClipboardUtility]::GetImage()
    Test-Equal '画像のクリックで元の大きさのままコピー' '600x800' "$($copied.Width)x$($copied.Height)"
    if ($copied) { $copied.Dispose() }
    Invoke-Button (Get-Rows 'ImagePage' 'DeleteButton')[0]
    Write-Result '表示中の画像を削除' ((Test-Path -LiteralPath (Join-Path $trash $imageName)) -and (Get-FileNames 'ImagePage') -ceq 'broken.png')

    Invoke-Button (Get-Control 'OpenFolderButton')
    $shell = New-Object -ComObject Shell.Application
    $url = ([Uri]$notes).AbsoluteUri
    Write-Result '保存フォルダーを開く' (Wait-Until { @($shell.Windows() | Where-Object { $_.LocationURL -eq $url }).Count -gt 0 } 30)
    @($shell.Windows() | Where-Object { $_.LocationURL -eq $url }) | ForEach-Object { $_.Quit() }

    # 保存できない場合は、パスなどを出さずに失敗したことだけを表示する
    $blocked = (Get-Control 'FileNameLabel').Text
    $null = New-Item -ItemType Directory -Path (Join-Path $notes $blocked)
    $inputBox.Text = 'メモ3'
    Invoke-Button (Get-Control 'SaveButton')
    Test-Equal '保存の失敗を表示' '保存に失敗しました。|0' "$(Get-Status)|$(@(Get-ChildItem -LiteralPath $notes -Filter *.tmp).Count)"
    $form.Close()

    # 設定ファイルの読み込みは、設定を書き換えたコピーを実行して確認する
    $appDir = Join-Path $root 'app'
    Copy-Item -LiteralPath (Split-Path -Parent $ExePath) -Destination $appDir -Recurse
    $exe = Join-Path $appDir 'QuickNoteApp.exe'
    Start-App '' ''
    Write-Result '既定のフォルダ' (Wait-Until { (Test-Path -LiteralPath "$appDir\Notes") -and (Test-Path -LiteralPath "$appDir\Trash") })
    $null = Wait-Until { $process.Refresh(); $process.MainWindowTitle -eq 'QuickNoteApp' }
    $null = $process.CloseMainWindow()
    Write-Result 'ウィンドウを閉じると終了する' ($process.WaitForExit(10000))
    $env:QUICKNOTEAPP_TEST_ROOT = $root
    Start-App '%QUICKNOTEAPP_TEST_ROOT%\new\save' '%QUICKNOTEAPP_TEST_ROOT%\new\trash'
    Write-Result '設定したフォルダ' (Wait-Until { (Test-Path -LiteralPath "$root\new\save") -and (Test-Path -LiteralPath "$root\new\trash") })
    Stop-App
    Test-SettingError '相対パスの設定はメッセージを表示する' 'Notes' ''
    [System.IO.File]::WriteAllText("$root\file", '')
    Test-SettingError 'フォルダを作成できない場合はメッセージを表示する' "$root\file" ''
}
finally {
    if ($form -ne $null) { $form.Dispose() }
    Stop-App
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
}

if ($failed) { exit 1 }
exit 0
