@echo off
chcp 65001 >nul
setlocal EnableExtensions

set "SCRIPT_DIR=%~dp0"
set "EXE="

for /f "delims=" %%F in ('dir /b /o-n "%SCRIPT_DIR%LaptopTester-v*.exe" 2^>nul') do (
    set "EXE=%SCRIPT_DIR%%%F"
    goto :found
)

:found
if not defined EXE (
    echo [ERROR] Khong tim thay LaptopTester-v*.exe trong "%SCRIPT_DIR%".
    pause
    exit /b 1
)

echo ============================================================================
echo  LaptopTester WinPE Full Feature Self-Test (Zero-Click, ViewModel-Driven)
echo  EXE: %EXE%
echo  Dang tu dong CHAY THAT toan bo 33 hang muc qua ViewModel + chup 32 PNG (~80-120s)...
echo  (CommandPalette, Hardware, AntiFake, BIOS, Display, Storage Speed+SMART,
echo   Battery, Charger, Temp, CPU/RAM Stress, Camera, Speaker, Mic, Keyboard,
echo   Touchpad, WiFi/BT, USB, Benchmark, Game, Drivers, Startup, License,
echo   Physical, ShopCheckout, Hubs, Workflow, Report 6-format, QuickTest,
echo   History/Compare, Onboarding/Settings, Close X)
echo ============================================================================
echo.

"%EXE%" --winpe-selftest --force-start --selftest-out="%SCRIPT_DIR%logs"
set "RC=%ERRORLEVEL%"

set "REPORT=%SCRIPT_DIR%logs\winpe-selftest-report.txt"
if exist "%REPORT%" (
    echo.
    echo ==================== KET QUA SELF-TEST TOAN DIEN ======================
    type "%REPORT%"
    echo ========================================================================
    echo Bao cao TXT : "%REPORT%"
    echo Bao cao JSON: "%SCRIPT_DIR%logs\winpe-selftest-report.json"
    if exist "%SCRIPT_DIR%logs\selftest-exports" (
        echo File Export : "%SCRIPT_DIR%logs\selftest-exports"
    )
    if exist "%SCRIPT_DIR%logs\selftest-screenshots" (
        echo Screenshots : "%SCRIPT_DIR%logs\selftest-screenshots"
    )
) else (
    echo [WARN] Khong tim thay file bao cao tai "%REPORT%".
)

echo.
echo ExitCode=%RC%
pause
exit /b %RC%
