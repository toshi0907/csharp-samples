# src/CommonUtil 直下の各 .cs ファイルを 1 ファイルずつ単独でコンパイルし、他のファイルに依存していないか確認する。
# ファイル単体でコピーして使えるようにするため、ライブラリ内の他のファイルにある型やメソッドを使うとエラーになる。
param(
    # .NET Framework 4.5 の参照アセンブリのフォルダ（mscorlib.dll などがある場所）
    [Parameter(Mandatory = $true)]
    [string]$ReferencePath
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$sourceDir = Join-Path $root 'src\CommonUtil'

# msbuild と同じ場所にある Roslyn の csc を使う
$msbuildDir = Split-Path -Parent (Get-Command msbuild.exe).Source
$csc = @((Join-Path $msbuildDir 'Roslyn\csc.exe'), (Join-Path $msbuildDir '..\Roslyn\csc.exe')) |
    Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $csc) { throw "csc.exe が見つかりません。" }

$references = @('mscorlib.dll', 'System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Web.Extensions.dll', 'System.Windows.Forms.dll') |
    ForEach-Object { '/reference:' + (Join-Path $ReferencePath $_) }

$outDir = Join-Path ([System.IO.Path]::GetTempPath()) ('CommonUtil.Standalone.' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $outDir | Out-Null
$failed = $false

try {
    Get-ChildItem -LiteralPath $sourceDir -Filter *.cs | ForEach-Object {
        $out = Join-Path $outDir ($_.BaseName + '.dll')
        $output = & $csc /nologo /noconfig /nostdlib+ /target:library /langversion:5 $references "/out:$out" $_.FullName 2>&1
        if ($LASTEXITCODE -ne 0) {
            $output | ForEach-Object { Write-Host $_ }
            Write-Host "::error file=src/CommonUtil/$($_.Name)::$($_.Name) が単独でコンパイルできません。他のファイルに依存していないか確認してください。"
            $failed = $true
        }
    }
}
finally {
    Remove-Item -LiteralPath $outDir -Recurse -Force -ErrorAction SilentlyContinue
}

if ($failed) { exit 1 }
Write-Host 'すべての .cs ファイルが単独でコンパイルできます。'
