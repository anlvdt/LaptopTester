# LaptopTester Pro - Icon Conversion Guide
# =========================================

Write-Host "=== LaptopTester Pro Icon Conversion ===" -ForegroundColor Green
Write-Host ""
Write-Host "Files created:" -ForegroundColor Cyan
Write-Host "  - logo.svg    (512x512) - Full logo with PRO badge"
Write-Host "  - icon.svg    (256x256) - Simplified icon for taskbar/exe"
Write-Host ""
Write-Host "To create app-icon.ico for Windows:" -ForegroundColor Yellow
Write-Host ""
Write-Host "Option 1: Online Converter (Easiest)" -ForegroundColor White
Write-Host "  1. Go to https://convertio.co/svg-ico/"
Write-Host "  2. Upload icon.svg"
Write-Host "  3. Download as app-icon.ico"
Write-Host "  4. Place in this folder"
Write-Host ""
Write-Host "Option 2: CloudConvert (Better quality)" -ForegroundColor White
Write-Host "  1. Go to https://cloudconvert.com/svg-to-ico"
Write-Host "  2. Upload icon.svg"
Write-Host "  3. Set sizes: 256, 128, 64, 48, 32, 16"
Write-Host "  4. Download and rename to app-icon.ico"
Write-Host ""
Write-Host "Option 3: ImageMagick (Local)" -ForegroundColor White
Write-Host "  magick convert -background none icon.svg -define icon:auto-resize=256,128,64,48,32,16 app-icon.ico"
Write-Host ""
Write-Host "After creating app-icon.ico, rebuild the project to apply the icon." -ForegroundColor Green
