# Deploy Firebase Hosting (version.json + marketing site).
# Requires: Node.js + firebase-tools (npm i -g firebase-tools)
# First time: firebase login   (browser; once per machine)

$ErrorActionPreference = "Stop"
$env:Path = [System.Environment]::GetEnvironmentVariable("Path", "Machine") + ";" +
            [System.Environment]::GetEnvironmentVariable("Path", "User")

$firebaseDir = Join-Path (Split-Path $PSScriptRoot -Parent) "firebase"
if (-not (Test-Path $firebaseDir)) { throw "firebase/ folder not found" }

$firebase = Get-Command firebase.cmd -ErrorAction SilentlyContinue
if (-not $firebase) { throw "firebase-tools not found. Run: npm.cmd install -g firebase-tools" }

Set-Location $firebaseDir
Write-Host "Project dir: $firebaseDir"
Write-Host "version.json:"
Get-Content (Join-Path $firebaseDir "public\version.json") -Raw

& firebase.cmd deploy --only hosting
if ($LASTEXITCODE -ne 0) { throw "firebase deploy failed (exit $LASTEXITCODE). Try: firebase login" }

Write-Host ""
Write-Host "Live check: https://www.laptoptester.io.vn/version.json"
