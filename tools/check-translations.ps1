<#
.SYNOPSIS
    Checks every translation in src/PadPeek/Lang against the English master file.

.DESCRIPTION
    Reports, for each language:
      - missing keys (the app shows the English text for them)
      - unknown keys (typos, or keys removed from en.json)
      - placeholders that differ from English ({0}, {1:0.0}, ...)
    Plural forms (.one / .few / .many / .other) are accepted for any key that is plural in English.
    Exits with code 1 when a file is broken or a placeholder is wrong, so it can run in CI.

.EXAMPLE
    pwsh tools/check-translations.ps1
    pwsh tools/check-translations.ps1 -Language fr
#>
param([string]$Language)

$ErrorActionPreference = 'Stop'
$langDir = Join-Path $PSScriptRoot '..\src\PadPeek\Lang'
$pluralSuffixes = '.one', '.few', '.many', '.other'

function Read-Strings([string]$path) {
    $raw = Get-Content -LiteralPath $path -Raw -Encoding utf8
    # JSON with // comments is accepted by the app; strip whole-line comments here too.
    $raw = ($raw -split "`n" | Where-Object { $_ -notmatch '^\s*//' }) -join "`n"
    $obj = $raw | ConvertFrom-Json -AsHashtable
    $result = [ordered]@{}
    foreach ($k in $obj.Keys) { if (-not $k.StartsWith('_')) { $result[$k] = [string]$obj[$k] } }
    return $result
}

function Get-Placeholders([string]$s) {
    # {0} {1:0.0} ... but not escaped {{ }}
    ([regex]::Matches($s, '(?<!\{)\{(\d+)(:[^}]*)?\}(?!\})') | ForEach-Object { $_.Groups[1].Value } |
        Sort-Object -Unique) -join ','
}

function Get-PluralBase([string]$key) {
    foreach ($s in $pluralSuffixes) { if ($key.EndsWith($s)) { return $key.Substring(0, $key.Length - $s.Length) } }
    return $null
}

$en = Read-Strings (Join-Path $langDir 'en.json')
$pluralBases = @{}
foreach ($k in $en.Keys) { $b = Get-PluralBase $k; if ($b) { $pluralBases[$b] = $true } }

$files = Get-ChildItem $langDir -Filter *.json | Where-Object { $_.BaseName -ne 'en' }
if ($Language) { $files = $files | Where-Object { $_.BaseName -eq $Language } }
if (-not $files) { Write-Host "No translation found for '$Language'." -ForegroundColor Yellow; exit 1 }

$failed = $false
foreach ($f in $files) {
    Write-Host "`n== $($f.BaseName)" -ForegroundColor Cyan
    try { $tr = Read-Strings $f.FullName }
    catch { Write-Host "  Invalid JSON: $($_.Exception.Message)" -ForegroundColor Red; $failed = $true; continue }

    $missing = @(); $unknown = @(); $bad = @()
    foreach ($k in $en.Keys) {
        $b = Get-PluralBase $k
        if ($b) {
            # Plural: fine if the language has .other (or any form) for this base.
            if (-not ($pluralSuffixes | Where-Object { $tr.Contains($b + $_) })) { $missing += $b + '.*' }
        }
        elseif (-not $tr.Contains($k)) { $missing += $k }
    }
    foreach ($k in $tr.Keys) {
        $b = Get-PluralBase $k
        $known = $en.Contains($k) -or ($b -and $pluralBases.ContainsKey($b))
        if (-not $known) { $unknown += $k; continue }
        if ($b -and $pluralBases.ContainsKey($b)) {
            # Plural forms may drop {0} ("one hour") but must not invent placeholders.
            $allowed = (Get-Placeholders $en[$b + '.other']) -split ',' | Where-Object { $_ }
            $used = (Get-Placeholders $tr[$k]) -split ',' | Where-Object { $_ }
            $extra = $used | Where-Object { $_ -notin $allowed }
            if ($extra) { $bad += "$k  (unknown placeholder {$($extra -join ',')})" }
        }
        elseif ((Get-Placeholders $en[$k]) -ne (Get-Placeholders $tr[$k])) {
            $bad += "$k  (English: {$(Get-Placeholders $en[$k])}  here: {$(Get-Placeholders $tr[$k])})"
        }
    }
    $missing = $missing | Sort-Object -Unique

    $done = [math]::Round(100 * ($en.Count - $missing.Count) / [math]::Max(1, $en.Count))
    Write-Host "  $done% translated, $($tr.Count) strings"
    foreach ($m in $missing) { Write-Host "  missing      $m" -ForegroundColor Yellow }
    foreach ($u in $unknown) { Write-Host "  unknown key  $u" -ForegroundColor Yellow }
    foreach ($x in $bad) { Write-Host "  placeholder  $x" -ForegroundColor Red; $failed = $true }
    if (-not ($missing -or $unknown -or $bad)) { Write-Host '  OK' -ForegroundColor Green }
}
if ($failed) { exit 1 }
