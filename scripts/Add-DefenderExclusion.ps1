#Requires -RunAsAdministrator
<#
.SYNOPSIS
  Optional local developer helper to exclude a local LaptopTester build folder
  from Microsoft Defender on developer workstations. End users should never be
  asked to disable Defender.

.DESCRIPTION
  Defender may flag LibreHardwareMonitor's WinRing0 driver as:
    VulnerableDriver:WinNT/Winring0
  That is a known vulnerable-driver block, not malware. The app is a laptop
  diagnostic tool; the driver is only used for advanced sensor access.

  This script adds path + process exclusions so shop machines can run the tool.
  It does NOT disable Defender or Memory Integrity.

.EXAMPLE
  Right-click PowerShell → Run as administrator, then:
  cd C:\Tools\LaptopTester
  .\scripts\Add-DefenderExclusion.ps1
#>

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
# Script lives in <repo>/scripts → repo root is parent of scripts
$repoRoot = Split-Path $PSScriptRoot -Parent

$paths = @(
    $repoRoot,
    (Join-Path $repoRoot "publish"),
    (Join-Path $repoRoot "publish\win-arm64"),
    (Join-Path $repoRoot "publish\win-x64"),
    (Join-Path $env:LOCALAPPDATA "Temp\.net\LaptopTesterPro")
) | Where-Object { $_ -and (Test-Path $_) }

Write-Host "Adding Defender exclusions..." -ForegroundColor Cyan
foreach ($p in $paths) {
    try {
        Add-MpPreference -ExclusionPath $p
        Write-Host "  + path  $p" -ForegroundColor Green
    }
    catch {
        Write-Host "  ! path  $p  — $($_.Exception.Message)" -ForegroundColor Yellow
    }
}

try {
    Add-MpPreference -ExclusionProcess "LaptopTesterPro.exe"
    Add-MpPreference -ExclusionProcess "LaptopTester-v*.exe"
    Write-Host "  + process LaptopTesterPro.exe / LaptopTester-v*.exe" -ForegroundColor Green
}
catch {
    Write-Host "  ! process — $($_.Exception.Message)" -ForegroundColor Yellow
}

# Clean leftover driver files next to portable exe (recreated if LHM opens)
Get-ChildItem (Join-Path $repoRoot "publish") -Recurse -Filter "LaptopTesterPro.sys" -ErrorAction SilentlyContinue |
    ForEach-Object {
        try {
            Remove-Item $_.FullName -Force
            Write-Host "  removed $($_.FullName)" -ForegroundColor DarkGray
        }
        catch {
            Write-Host "  could not remove $($_.FullName): $($_.Exception.Message)" -ForegroundColor Yellow
        }
    }

Write-Host ""
Write-Host "Done. If Windows still blocks WinRing0 under Core Isolation / Memory Integrity," -ForegroundColor Cyan
Write-Host "temperature via WMI still works; advanced LHM sensors may stay limited." -ForegroundColor Cyan
Write-Host ""
Write-Host "Permanent reputation for distribution: code-sign the EXE with a trusted certificate." -ForegroundColor DarkGray
Write-Host "Do not submit WinRing0 as a 'false malware' sample expecting a full allowlist —" -ForegroundColor DarkGray
Write-Host "Microsoft intentionally blocks this vulnerable driver family." -ForegroundColor DarkGray
