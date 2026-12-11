<#
.SYNOPSIS
    Stages a standalone USB test kit for running real UI/UX E2E tests on WinPE.
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$DestinationDir,
    [string]$ExePath = "",
    [string]$AgentDesktopPath = ""
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path

if ([string]::IsNullOrWhiteSpace($ExePath)) {
    $candidates = @(
        Get-ChildItem -Path (Join-Path $RepoRoot "src\LaptopTesterPro.UI\bin\Release\net8.0-windows") -Filter "LaptopTester-v*.exe" -File -ErrorAction SilentlyContinue
        Get-ChildItem -Path $RepoRoot -Filter "LaptopTester-v*.exe" -File -ErrorAction SilentlyContinue
    ) | Where-Object { $null -ne $_ } | Sort-Object LastWriteTime -Descending
    if ($candidates.Count -eq 0) {
        throw "No LaptopTester-v*.exe found. Pass -ExePath to the released single-file executable."
    }
    $ExePath = $candidates[0].FullName
}
if (-not (Test-Path -LiteralPath $ExePath)) {
    throw "ExePath not found: $ExePath"
}

if ([string]::IsNullOrWhiteSpace($AgentDesktopPath)) {
    $fallback = Join-Path $env:USERPROFILE ".local\bin\agent-desktop.exe"
    if (Test-Path -LiteralPath $fallback) {
        $AgentDesktopPath = $fallback
    }
    else {
        $cmd = Get-Command "agent-desktop.exe" -ErrorAction SilentlyContinue
        if ($null -ne $cmd) { $AgentDesktopPath = $cmd.Source }
    }
}
if ([string]::IsNullOrWhiteSpace($AgentDesktopPath) -or -not (Test-Path -LiteralPath $AgentDesktopPath)) {
    throw "agent-desktop.exe not found. Pass -AgentDesktopPath explicitly."
}

New-Item -ItemType Directory -Path $DestinationDir -Force | Out-Null
$destFull = (Resolve-Path -LiteralPath $DestinationDir).Path

$exeFull = (Resolve-Path -LiteralPath $ExePath).Path
$destExe = Join-Path $destFull ([System.IO.Path]::GetFileName($exeFull))
if ($exeFull -ne $destExe) {
    Copy-Item -LiteralPath $exeFull -Destination $destExe -Force
}
$adFull = (Resolve-Path -LiteralPath $AgentDesktopPath).Path
$destAd = Join-Path $destFull "agent-desktop.exe"
if ($adFull -ne $destAd) {
    Copy-Item -LiteralPath $adFull -Destination $destAd -Force
}
$adSourceDir = Split-Path -Parent $AgentDesktopPath
$vcDlls = @("msvcp140.dll", "vcruntime140.dll", "vcruntime140_1.dll")
Get-ChildItem -LiteralPath $adSourceDir -Filter "*.dll" -File -ErrorAction SilentlyContinue | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $destFull $_.Name) -Force
}
$sys32 = Join-Path $env:SystemRoot "System32"
foreach ($dll in $vcDlls) {
    $destDll = Join-Path $destFull $dll
    if (-not (Test-Path -LiteralPath $destDll)) {
        $sysDll = Join-Path $sys32 $dll
        if (Test-Path -LiteralPath $sysDll) {
            Copy-Item -LiteralPath $sysDll -Destination $destDll -Force
        }
    }
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "winpe-ui-e2e.ps1") -Destination (Join-Path $destFull "winpe-ui-e2e.ps1") -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "Run-WinPE-UI-Test.cmd") -Destination (Join-Path $destFull "Run-WinPE-UI-Test.cmd") -Force

$selfTestCmd = Join-Path $PSScriptRoot "Run-WinPE-SelfTest.cmd"
if (Test-Path -LiteralPath $selfTestCmd) {
    Copy-Item -LiteralPath $selfTestCmd -Destination (Join-Path $destFull "Run-WinPE-SelfTest.cmd") -Force
}

Write-Host "Staged WinPE Real UI/UX Test Kit -> $destFull"
Get-ChildItem -LiteralPath $destFull -File | Select-Object Name, @{ N = "SizeMB"; E = { [math]::Round($_.Length / 1MB, 2) } }, LastWriteTime | Format-Table -AutoSize
