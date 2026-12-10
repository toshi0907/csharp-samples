# 各 csproj のフォルダにある .cs ファイルが、すべて <Compile Include> に登録されているか確認する。
# 旧形式の csproj はファイルを自動で取り込まないため、登録漏れを CI で検出する。
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$failed = $false

Get-ChildItem -Path $root -Recurse -Filter *.csproj | ForEach-Object {
    $projectDir = $_.DirectoryName
    [xml]$xml = Get-Content -LiteralPath $_.FullName -Encoding UTF8
    $ns = @{ m = 'http://schemas.microsoft.com/developer/msbuild/2003' }
    $registered = Select-Xml -Xml $xml -XPath '//m:Compile/@Include' -Namespace $ns |
        ForEach-Object { $_.Node.Value.Replace('/', '\').ToLowerInvariant() }

    $files = Get-ChildItem -Path $projectDir -Recurse -Filter *.cs |
        Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' } |
        ForEach-Object { $_.FullName.Substring($projectDir.Length + 1).Replace('/', '\') }

    foreach ($file in $files) {
        if ($registered -notcontains $file.ToLowerInvariant()) {
            Write-Host "::error file=$($_.Name)::$file が $($_.Name) に登録されていません。"
            $failed = $true
        }
    }
}

if ($failed) { exit 1 }
Write-Host 'すべての .cs ファイルが csproj に登録されています。'
