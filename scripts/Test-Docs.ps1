# src/CSharpSamples 直下の各 .cs ファイルに、同じ名前の .md ファイル（ファイルのドキュメント）があるかと、
# README.md からリンクされているかを確認する。.cs の無い .md も検出する。
# あわせて、.cs ファイルの 1 行目のバージョン、ドキュメントの「バージョン:」の行、
# ドキュメント末尾の「## 更新履歴」の表の先頭行のバージョンが揃っているかを確認する。
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$sourceDir = Join-Path $root 'src\CSharpSamples'
$readme = Get-Content -LiteralPath (Join-Path $root 'README.md') -Raw -Encoding UTF8
$failed = $false
$versionPattern = '(\d+)\.(\d+)\.(\d+)'

# バージョン文字列を比較できる値（メジャー・マイナー・パッチの配列）に変換する
function ConvertTo-VersionParts([string]$version) {
    $parts = $version.Split('.')
    return @([int]$parts[0], [int]$parts[1], [int]$parts[2])
}

# バージョン a が b より新しいかを返す
function Test-NewerVersion([string]$a, [string]$b) {
    $x = ConvertTo-VersionParts $a
    $y = ConvertTo-VersionParts $b
    for ($i = 0; $i -lt 3; $i++) {
        if ($x[$i] -ne $y[$i]) { return $x[$i] -gt $y[$i] }
    }
    return $false
}

# .cs ファイルとドキュメントのバージョン・更新履歴を確認し、問題があれば false を返す
function Test-Version([string]$name) {
    $ok = $true
    $csLines = @(Get-Content -LiteralPath (Join-Path $sourceDir "$name.cs") -Encoding UTF8)
    $csVersion = $null
    if ($csLines.Count -gt 0 -and $csLines[0] -match "^// バージョン: $versionPattern（変更点は $([regex]::Escape($name))\.md の「更新履歴」を参照）$") {
        $csVersion = "$($Matches[1]).$($Matches[2]).$($Matches[3])"
    } else {
        Write-Host "::error::src/CSharpSamples/$name.cs の 1 行目に「// バージョン: x.y.z（変更点は $name.md の「更新履歴」を参照）」がありません。"
        $ok = $false
    }

    $mdLines = @(Get-Content -LiteralPath (Join-Path $sourceDir "$name.md") -Encoding UTF8)
    $mdVersions = @()
    $lastHeading = $null
    $historyIndex = -1
    $inCode = $false
    for ($i = 0; $i -lt $mdLines.Count; $i++) {
        $line = $mdLines[$i]
        if ($line.StartsWith('```')) { $inCode = -not $inCode; continue }
        if ($inCode) { continue }
        if ($line -match "^バージョン: $versionPattern（") { $mdVersions += "$($Matches[1]).$($Matches[2]).$($Matches[3])" }
        if ($line.StartsWith('## ')) {
            $lastHeading = $line
            if ($line -eq '## 更新履歴') { $historyIndex = $i }
        }
    }

    if ($mdVersions.Count -ne 1) {
        Write-Host "::error::src/CSharpSamples/$name.md に「バージョン: x.y.z（…）」の行が 1 つだけある必要があります（$($mdVersions.Count) 個）。"
        $ok = $false
    } elseif ($csVersion -and $mdVersions[0] -ne $csVersion) {
        Write-Host "::error::src/CSharpSamples/$name.md のバージョン（$($mdVersions[0])）が $name.cs のバージョン（$csVersion）と異なります。"
        $ok = $false
    }

    if ($lastHeading -ne '## 更新履歴') {
        Write-Host "::error::src/CSharpSamples/$name.md の末尾（最後の ## 見出し）に「## 更新履歴」がありません。"
        return $false
    }

    # 表の行（| で始まる行）は空白の有無にかかわらずすべて解析し、見出し行と区切り行以外は形式を確認する。
    # セルはエスケープされていない | だけで区切る（変更点に書いた \| は区切りにしない）
    $history = @()
    for ($i = $historyIndex + 1; $i -lt $mdLines.Count; $i++) {
        $row = $mdLines[$i].Trim()
        if (-not $row.StartsWith('|')) { continue }
        $parts = [regex]::Split($row, '(?<!\\)\|')
        $last = $parts.Count - 1
        if ($last -gt 0 -and $parts[$last].Trim() -eq '') { $last-- }
        $cells = @()
        if ($last -ge 1) { $cells = @($parts[1..$last] | ForEach-Object { $_.Trim() }) }
        if ($cells.Count -gt 0 -and $cells[0] -eq 'バージョン') { continue }
        if (@($cells | Where-Object { $_ -notmatch '^:?-+:?$' }).Count -eq 0) { continue }
        if ($cells.Count -eq 3 -and $cells[0] -match "^$versionPattern$" -and $cells[1] -match '^\d{4}-\d{2}-\d{2}$' -and $cells[2] -ne '') {
            $history += $cells[0]
        } else {
            Write-Host "::error::src/CSharpSamples/$name.md の更新履歴の行の形式が正しくありません（「| x.y.z | yyyy-MM-dd | 変更点 |」の形式で書いてください）: $($mdLines[$i])"
            $ok = $false
        }
    }

    if ($history.Count -eq 0) {
        Write-Host "::error::src/CSharpSamples/$name.md の「## 更新履歴」に「| x.y.z | yyyy-MM-dd | 変更点 |」の行がありません。"
        return $false
    }

    if ($csVersion -and $history[0] -ne $csVersion) {
        Write-Host "::error::src/CSharpSamples/$name.md の更新履歴の先頭のバージョン（$($history[0])）が $name.cs のバージョン（$csVersion）と異なります。更新履歴は新しいバージョンを上に書いてください。"
        $ok = $false
    }

    for ($i = 1; $i -lt $history.Count; $i++) {
        if (-not (Test-NewerVersion $history[$i - 1] $history[$i])) {
            Write-Host "::error::src/CSharpSamples/$name.md の更新履歴が新しい順になっていないか、同じバージョンが重複しています（$($history[$i - 1]) の次が $($history[$i])）。"
            $ok = $false
        }
    }

    return $ok
}

$classes = Get-ChildItem -LiteralPath $sourceDir -Filter *.cs | ForEach-Object { $_.BaseName }
foreach ($name in $classes) {
    if (-not (Test-Path -LiteralPath (Join-Path $sourceDir "$name.md"))) {
        Write-Host "::error::src/CSharpSamples/$name.md がありません。$name.cs のドキュメントを作成してください。"
        $failed = $true
    } elseif (-not (Test-Version $name)) {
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
Write-Host 'すべての .cs ファイルにドキュメントがあり、README.md からリンクされ、バージョンと更新履歴が揃っています。'
