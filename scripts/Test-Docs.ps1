# src/CSharpSamples 直下の各 .cs ファイルに、同じ名前の .md ファイル（ファイルのドキュメント）があるかと、
# README.md からリンクされているかを確認する。.cs の無い .md も検出する。
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$sourceDir = Join-Path $root 'src\CSharpSamples'
$readme = Get-Content -LiteralPath (Join-Path $root 'README.md') -Raw -Encoding UTF8
$failed = $false

$classes = Get-ChildItem -LiteralPath $sourceDir -Filter *.cs | ForEach-Object { $_.BaseName }
foreach ($name in $classes) {
    if (-not (Test-Path -LiteralPath (Join-Path $sourceDir "$name.md"))) {
        Write-Host "::error::src/CSharpSamples/$name.md がありません。$name.cs のドキュメントを作成してください。"
        $failed = $true
    }

    if (-not $readme.Contains("(src/CSharpSamples/$name.md)")) {
        Write-Host "::error::README.md に src/CSharpSamples/$name.md へのリンクがありません。"
        $failed = $true
    }
}

Get-ChildItem -LiteralPath $sourceDir -Filter *.md | ForEach-Object {
    if ($classes -notcontains $_.BaseName) {
        Write-Host "::error::src/CSharpSamples/$($_.Name) に対応する $($_.BaseName).cs がありません。"
        $failed = $true
    }
}

if ($failed) { exit 1 }
Write-Host 'すべての .cs ファイルにドキュメントがあり、README.md からリンクされています。'
