@echo off
setlocal EnableExtensions

set "ROOT=%~dp0"
set "AD=%ROOT%agent-desktop.exe"
if exist "%AD%" goto :has_ad
echo [ERROR] agent-desktop.exe not found in "%ROOT%"
if /i not "%~1"=="--no-pause" pause
exit /b 1

:has_ad
set "BASE=%ROOT%winpe-desktop-shots"
if not exist "%BASE%" mkdir "%BASE%"

set /a N=1
:find_slot
if %N% LSS 10 goto :pad2
if %N% LSS 100 goto :pad1
set "PAD=%N%"
goto :check_slot
:pad2
set "PAD=00%N%"
goto :check_slot
:pad1
set "PAD=0%N%"
:check_slot
set "OUT_DIR=%BASE%\shot-%PAD%"
if not exist "%OUT_DIR%" goto :make_slot
set /a N+=1
goto :find_slot

:make_slot
mkdir "%OUT_DIR%"

echo ============================================================================
echo  LaptopTester WinPE Full-Screen Capture Tool
echo ============================================================================
echo  Output folder: %OUT_DIR%
echo.
echo  [ACTION] Switch to LaptopTester and click Maximize NOW!
echo           Capturing FULL SCREEN + taskbar in 5 seconds...
echo ============================================================================

ping -n 6 127.0.0.1 >nul

"%AD%" list-displays > "%OUT_DIR%\displays.json" 2>&1
"%AD%" list-windows > "%OUT_DIR%\windows.json" 2>&1
"%AD%" screenshot --screen 0 "%OUT_DIR%\fullscreen-01.png"
set "RC1=%ERRORLEVEL%"

echo  Captured screenshot 1 - waiting 3 seconds for screenshot 2...
ping -n 4 127.0.0.1 >nul
"%AD%" screenshot --screen 0 "%OUT_DIR%\fullscreen-02.png"
set "RC2=%ERRORLEVEL%"

> "%BASE%\latest-shot.txt" echo %OUT_DIR%

echo.
if not exist "%OUT_DIR%\fullscreen-01.png" goto :cap_failed
echo  [OK] Full-screen captures saved to:
echo       %OUT_DIR%\fullscreen-01.png
if exist "%OUT_DIR%\fullscreen-02.png" echo       %OUT_DIR%\fullscreen-02.png
echo       %OUT_DIR%\windows.json
echo       %OUT_DIR%\displays.json
goto :done

:cap_failed
echo  [ERROR] Screenshot capture failed. rc1=%RC1% rc2=%RC2%

:done
echo.
if /i not "%~1"=="--no-pause" pause
exit /b 0
