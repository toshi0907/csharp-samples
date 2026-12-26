# doc フォルダのドキュメント（HTML）を確認する。
# - src/CommonUtil 直下の各 .cs ファイルに doc/src/<ファイル名>/index.html が、app の各アプリに doc/app/<アプリ名>/index.html があり、
#   一覧（doc/src/index.html、doc/app/index.html）と README.md からリンクされているか（対応するソースの無いドキュメントも検出する）
# - 各ページが XML として読み込め、リンク先のファイルと見出しがあり、見出しが目次からリンクされているか
# - .cs ファイルの 1 行目、ドキュメントの「バージョン:」の行、末尾の「更新履歴」の表の先頭行のバージョンが揃っているか
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$sourceDir = Join-Path $root 'src/CommonUtil'
$appDir = Join-Path $root 'app'
$docDir = Join-Path $root 'doc'
$versionPattern = '\d+\.\d+\.\d+'
$script:failed = $false
$pages = @{}

function Write-Failure([string]$message) {
    Write-Host "::error::$message"
    $script:failed = $true
}

# doc フォルダからの相対パスを、/ 区切りで返す
function Get-DocPath([string]$fullPath) {
    return $fullPath.Substring($docDir.Length + 1).Replace('\', '/')
}

# リンク先を、ファイルのフルパスと見出しの id に分ける。ページ内のリンクはページ自身のパスにする
function Resolve-Link([string]$pagePath, [string]$href) {
    $parts = $href.Split([char[]]'#', 2)
    $path = $pagePath
    if ($parts[0] -ne '') {
        $path = [System.IO.Path]::GetFullPath((Join-Path (Split-Path -Parent $pagePath) ([Uri]::UnescapeDataString($parts[0]))))
    }

    $id = ''
    if ($parts.Count -eq 2) { $id = [Uri]::UnescapeDataString($parts[1]) }
    return @{ Path = $path; Id = $id }
}

# ページのリンクと目次を確認する
function Test-Page([string]$path) {
    $name = 'doc/' + (Get-DocPath $path)
    $page = $pages[$path]

    $ids = @($page.SelectNodes('//*[@id]') | ForEach-Object { $_.GetAttribute('id') })
    $ids | Group-Object -CaseSensitive | Where-Object { $_.Count -gt 1 } | ForEach-Object {
        Write-Failure "$name の id「$($_.Name)」が重複しています。"
    }

    foreach ($node in $page.SelectNodes('//a[@href] | //link[@href]')) {
        $href = $node.GetAttribute('href')
        if ($href -match '^[a-z][a-z0-9+.-]*:') { continue }
        $target = Resolve-Link $path $href
        if (-not (Test-Path -LiteralPath $target.Path -PathType Leaf)) {
            Write-Failure "$name のリンク先「$href」がありません。"
        } elseif ($target.Id -ne '' -and $pages.ContainsKey($target.Path)) {
            $targetIds = @($pages[$target.Path].SelectNodes('//*[@id]') | ForEach-Object { $_.GetAttribute('id') })
            if ($targetIds -cnotcontains $target.Id) { Write-Failure "$name のリンク先「$href」の見出しがありません。" }
        }
    }

    # 目次は、機能ごとのページにだけある
    $toc = $page.SelectSingleNode('//nav[@class="toc"]')
    if ($toc -eq $null) {
        if ((Get-DocPath $path).Split('/').Count -ge 3) { Write-Failure "$name に目次（<nav class=""toc"">）がありません。" }
        return
    }

    $tocLinks = @($toc.SelectNodes('.//a') | ForEach-Object { $_.GetAttribute('href') })
    foreach ($heading in $page.SelectNodes('//main//h2 | //main//h3')) {
        $id = $heading.GetAttribute('id')
        if ($id -eq '' -or $tocLinks -cnotcontains "#$id") {
            Write-Failure "$name の見出し「$($heading.InnerText)」に id が無いか、目次からリンクされていません。"
        }
    }
}

# .cs ファイルとドキュメントのバージョン・更新履歴を確認する
function Test-Version([string]$name, [System.Xml.XmlDocument]$page) {
    $docName = "doc/src/$name/index.html"
    $csVersion = $null
    $firstLine = [string](Get-Content -LiteralPath (Join-Path $sourceDir "$name.cs") -Encoding UTF8 -TotalCount 1)
    if ($firstLine -match "^// バージョン: ($versionPattern)（変更点は $([regex]::Escape($docName)) の「更新履歴」を参照）$") {
        $csVersion = $Matches[1]
    } else {
        Write-Failure "src/CommonUtil/$name.cs の 1 行目に「// バージョン: x.y.z（変更点は $docName の「更新履歴」を参照）」がありません。"
    }

    $versions = @($page.SelectNodes('//main/p[@class="version"]'))
    if ($versions.Count -ne 1 -or $versions[0].InnerText -notmatch "^バージョン: ($versionPattern)（") {
        Write-Failure "$docName に「<p class=""version"">バージョン: x.y.z（…）</p>」が 1 つだけある必要があります。"
    } elseif ($csVersion -and $Matches[1] -ne $csVersion) {
        Write-Failure "$docName のバージョン（$($Matches[1])）が $name.cs のバージョン（$csVersion）と異なります。"
    }

    $lastHeading = $page.SelectSingleNode('//main/h2[last()]')
    if ($lastHeading -eq $null -or $lastHeading.GetAttribute('id') -ne 'history' -or $lastHeading.InnerText -ne '更新履歴') {
        Write-Failure "$docName の末尾（最後の <h2>）に「<h2 id=""history"">更新履歴</h2>」がありません。"
        return
    }

    $history = @()
    foreach ($row in $lastHeading.SelectNodes('following-sibling::*//tbody/tr')) {
        $cells = @($row.SelectNodes('td') | ForEach-Object { $_.InnerText.Trim() })
        if ($cells.Count -eq 3 -and $cells[0] -match "^$versionPattern$" -and $cells[1] -match '^\d{4}-\d{2}-\d{2}$' -and $cells[2] -ne '') {
            $history += $cells[0]
        } else {
            Write-Failure "$docName の更新履歴の行の形式が正しくありません（バージョン x.y.z、日付 yyyy-MM-dd、変更点の 3 列で書いてください）: $($row.InnerText)"
        }
    }

    if ($history.Count -eq 0) {
        Write-Failure "$docName の更新履歴に行がありません。"
        return
    }

    if ($csVersion -and $history[0] -ne $csVersion) {
        Write-Failure "$docName の更新履歴の先頭のバージョン（$($history[0])）が $name.cs のバージョン（$csVersion）と異なります。更新履歴は新しいバージョンを上に書いてください。"
    }

    for ($i = 1; $i -lt $history.Count; $i++) {
        if ([Version]$history[$i - 1] -le [Version]$history[$i]) {
            Write-Failure "$docName の更新履歴が新しい順になっていないか、同じバージョンが重複しています（$($history[$i - 1]) の次が $($history[$i])）。"
        }
    }
}

# ソースとドキュメントが 1 対 1 で対応し、一覧と README からリンクされているかを確認する
function Test-Section([string]$section, [string[]]$names, [string]$readmePath, [string]$linkPrefix) {
    $indexPath = [System.IO.Path]::GetFullPath((Join-Path $docDir "$section/index.html"))
    $indexLinks = @()
    if ($pages.ContainsKey($indexPath)) {
        $indexLinks = @($pages[$indexPath].SelectNodes('//main//a[@href]') | ForEach-Object { $_.GetAttribute('href') })
    } else {
        Write-Failure "doc/$section/index.html が無いか、読み込めません。"
    }

    $readme = Get-Content -LiteralPath (Join-Path $root $readmePath) -Raw -Encoding UTF8
    foreach ($name in $names) {
        if (-not (Test-Path -LiteralPath (Join-Path $docDir "$section/$name/index.html"))) {
            Write-Failure "doc/$section/$name/index.html がありません。$name のドキュメントを作成してください。"
        }
        if ($indexLinks -cnotcontains "$name/index.html") {
            Write-Failure "doc/$section/index.html に $name/index.html へのリンクがありません。"
        }
        if (-not $readme.Contains("($linkPrefix$section/$name/index.html)")) {
            Write-Failure "$readmePath に $linkPrefix$section/$name/index.html へのリンクがありません。"
        }
    }

    Get-ChildItem -LiteralPath (Join-Path $docDir $section) | Where-Object { $_.PSIsContainer -and $names -cnotcontains $_.Name } | ForEach-Object {
        Write-Failure "doc/$section/$($_.Name) に対応するソースがありません。"
    }
}

foreach ($file in Get-ChildItem -LiteralPath $docDir -Recurse -Filter *.html) {
    try {
        $page = New-Object System.Xml.XmlDocument
        $page.XmlResolver = $null
        $page.LoadXml([System.IO.File]::ReadAllText($file.FullName, [System.Text.Encoding]::UTF8))
        $pages[$file.FullName] = $page
    } catch {
        Write-Failure "doc/$(Get-DocPath $file.FullName) を XML として読み込めません（タグの閉じ忘れや、エスケープしていない <・& がないか確認してください）: $($_.Exception.Message)"
    }
}

foreach ($path in $pages.Keys) { Test-Page $path }

$classes = @(Get-ChildItem -LiteralPath $sourceDir -Filter *.cs | ForEach-Object { $_.BaseName })
$apps = @(Get-ChildItem -LiteralPath $appDir | Where-Object { $_.PSIsContainer } | ForEach-Object { $_.Name })
Test-Section 'src' $classes 'README.md' 'doc/'
Test-Section 'app' $apps 'app/README.md' '../doc/'

foreach ($name in $classes) {
    $path = [System.IO.Path]::GetFullPath((Join-Path $docDir "src/$name/index.html"))
    if ($pages.ContainsKey($path)) { Test-Version $name $pages[$path] }
}

Get-ChildItem -LiteralPath $sourceDir -Filter *.md | ForEach-Object {
    Write-Failure "src/CommonUtil/$($_.Name) があります。ドキュメントは doc/src に HTML で書いてください。"
}

if ($script:failed) { exit 1 }
Write-Host "ドキュメント（$($pages.Count) ページ）は、ソースとの対応、リンク、バージョンと更新履歴がすべて揃っています。"
