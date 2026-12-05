# LaptopTester Pro - Auto Convert SVG to ICO
# Requires: ImageMagick (winget install ImageMagick.ImageMagick)

$ErrorActionPreference = "Stop"

Write-Host "=== LaptopTester Pro Icon Converter ===" -ForegroundColor Green
Write-Host ""

# Check if ImageMagick is installed
$magick = Get-Command magick -ErrorAction SilentlyContinue
if (-not $magick) {
    Write-Host "ImageMagick not found. Installing..." -ForegroundColor Yellow
    winget install ImageMagick.ImageMagick --accept-source-agreements --accept-package-agreements
    
    # Refresh PATH
    $env:Path = [System.Environment]::GetEnvironmentVariable("Path","Machine") + ";" + [System.Environment]::GetEnvironmentVariable("Path","User")
    
    $magick = Get-Command magick -ErrorAction SilentlyContinue
    if (-not $magick) {
        Write-Host "Please restart PowerShell after ImageMagick installation and run again." -ForegroundColor Red
        exit 1
    }
}

Write-Host "ImageMagick found: $($magick.Source)" -ForegroundColor Cyan

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$svgFile = Join-Path $scriptDir "icon.svg"
$icoFile = Join-Path $scriptDir "app-icon.ico"

if (-not (Test-Path $svgFile)) {
    Write-Host "Error: icon.svg not found in $scriptDir" -ForegroundColor Red
    exit 1
}

Write-Host "Converting icon.svg to app-icon.ico..." -ForegroundColor Yellow

# Convert with multiple sizes for best quality
magick convert -background none $svgFile -define icon:auto-resize=256,128,64,48,32,16 $icoFile

if (Test-Path $icoFile) {
    Write-Host ""
    Write-Host "SUCCESS! Created: $icoFile" -ForegroundColor Green
    Write-Host "File size: $((Get-Item $icoFile).Length) bytes" -ForegroundColor Cyan
    Write-Host ""
    Write-Host "Now rebuild the project to apply the icon:" -ForegroundColor Yellow
    Write-Host "  dotnet build src/LaptopTesterPro.UI" -ForegroundColor White
} else {
    Write-Host "Error: Failed to create ICO file" -ForegroundColor Red
    exit 1
}
