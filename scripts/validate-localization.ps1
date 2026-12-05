#Requires -Version 5.1
<#
.SYNOPSIS
  Validate EN/VI localization key parity for LaptopTesterPro.

.DESCRIPTION
  Compares keys between:
    1) Strings.vi.xaml vs Strings.en.xaml
    2) LocalizationData.Vi.cs vs LocalizationData.En.cs  (["key"] = "value")

  Exit code 0 = parity OK. Exit code 1 = missing keys reported to stderr.

.PARAMETER RepoRoot
  Repository root. Defaults to parent of scripts/.

.EXAMPLE
  pwsh ./scripts/validate-localization.ps1
#>
param(
    [string]$RepoRoot = ""
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
    $RepoRoot = Split-Path -Parent $PSScriptRoot
}

$uiRes = Join-Path $RepoRoot "src\LaptopTesterPro.UI\Resources"
$coreSvc = Join-Path $RepoRoot "src\LaptopTesterPro.Core\Services"
$viXaml = Join-Path $uiRes "Strings.vi.xaml"
$enXaml = Join-Path $uiRes "Strings.en.xaml"
$viCs = Join-Path $coreSvc "LocalizationData.Vi.cs"
$enCs = Join-Path $coreSvc "LocalizationData.En.cs"

function Get-XamlKeys([string]$path) {
    if (-not (Test-Path -LiteralPath $path)) {
        throw "Missing file: $path"
    }
    $text = Get-Content -LiteralPath $path -Raw -Encoding UTF8
    $set = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
    foreach ($m in [regex]::Matches($text, 'x:Key="([^"]+)"')) {
        [void]$set.Add($m.Groups[1].Value)
    }
    return $set
}

function Get-CsDictKeys([string]$path) {
    if (-not (Test-Path -LiteralPath $path)) {
        throw "Missing file: $path"
    }
    $text = Get-Content -LiteralPath $path -Raw -Encoding UTF8
    $set = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
    # LocalizationData keys: ["nav.home"] = "..."
    foreach ($m in [regex]::Matches($text, '\["([^"]+)"\]\s*=')) {
        [void]$set.Add($m.Groups[1].Value)
    }
    return $set
}

function Compare-KeySets(
    [string]$label,
    [System.Collections.Generic.HashSet[string]]$left,
    [System.Collections.Generic.HashSet[string]]$right,
    [string]$leftName,
    [string]$rightName
) {
    $onlyLeft = @($left | Where-Object { -not $right.Contains($_) } | Sort-Object)
    $onlyRight = @($right | Where-Object { -not $left.Contains($_) } | Sort-Object)

    Write-Host ("{0}: {1}={2} keys, {3}={4} keys" -f $label, $leftName, $left.Count, $rightName, $right.Count)

    $ok = $true
    if ($onlyLeft.Count -gt 0) {
        $ok = $false
        Write-Host ("  FAIL: {0} key(s) in {1} missing from {2}:" -f $onlyLeft.Count, $leftName, $rightName) -ForegroundColor Red
        $onlyLeft | Select-Object -First 40 | ForEach-Object { Write-Host "    + $_" -ForegroundColor Red }
        if ($onlyLeft.Count -gt 40) { Write-Host ("    ... and {0} more" -f ($onlyLeft.Count - 40)) -ForegroundColor Red }
    }
    if ($onlyRight.Count -gt 0) {
        $ok = $false
        Write-Host ("  FAIL: {0} key(s) in {1} missing from {2}:" -f $onlyRight.Count, $rightName, $leftName) -ForegroundColor Red
        $onlyRight | Select-Object -First 40 | ForEach-Object { Write-Host "    + $_" -ForegroundColor Red }
        if ($onlyRight.Count -gt 40) { Write-Host ("    ... and {0} more" -f ($onlyRight.Count - 40)) -ForegroundColor Red }
    }
    if ($ok) {
        Write-Host "  OK: key parity" -ForegroundColor Green
    }
    return $ok
}

Write-Host "=== LaptopTesterPro localization parity ==="
Write-Host "Repo: $RepoRoot"

$allOk = $true

$viXamlKeys = Get-XamlKeys $viXaml
$enXamlKeys = Get-XamlKeys $enXaml
if (-not (Compare-KeySets "XAML Strings" $viXamlKeys $enXamlKeys "vi" "en")) {
    $allOk = $false
}

$viCsKeys = Get-CsDictKeys $viCs
$enCsKeys = Get-CsDictKeys $enCs
if (-not (Compare-KeySets "LocalizationData C#" $viCsKeys $enCsKeys "Vi" "En")) {
    $allOk = $false
}

if ($allOk) {
    Write-Host "`nAll localization key sets are in parity." -ForegroundColor Green
    exit 0
}

Write-Host "`nLocalization key parity FAILED." -ForegroundColor Red
exit 1
