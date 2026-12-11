@echo off
chcp 65001 >nul
setlocal EnableExtensions

set "SCRIPT_DIR=%~dp0"
set "EXE="

for /f "delims=" %%F in ('dir /b /o-n "%SCRIPT_DIR%LaptopTester-v*.exe" 2^>nul') do (
    set "EXE=%SCRIPT_DIR%%%F"
    goto :found_exe
)

:found_exe
if not defined EXE (
    echo [ERROR] Khong tim thay LaptopTester-v*.exe trong "%SCRIPT_DIR%".
    pause
    exit /b 1
)

set "AD_BIN="
if exist "%SCRIPT_DIR%agent-desktop.exe" set "AD_BIN=%SCRIPT_DIR%agent-desktop.exe"
if not defined AD_BIN if exist "%SCRIPT_DIR%tools\agent-desktop.exe" set "AD_BIN=%SCRIPT_DIR%tools\agent-desktop.exe"
if not defined AD_BIN (
    for /f "delims=" %%A in ('where agent-desktop.exe 2^>nul') do (
        set "AD_BIN=%%A"
        goto :run_native_ui
    )
)

:run_native_ui
if defined AD_BIN (
    echo ============================================================================
    echo  LaptopTester WinPE Real UI/UX E2E Test ^(Zero-PowerShell Native UIA^)
    echo  EXE   : %EXE%
    echo  UIA   : %AD_BIN%
    echo ============================================================================
    echo.
    "%EXE%" --winpe-ui-e2e --agent-desktop="%AD_BIN%" --out="%SCRIPT_DIR%winpe-ui-e2e-logs"
    set "RC=%ERRORLEVEL%"
    if "%RC%"=="2" (
        echo.
        echo [WARN] Moi truong hien tai khong truy cap duoc UIA Desktop ^(ExitCode=2^).
        echo [INFO] Tu dong chuyen sang che do tich hop --winpe-selftest...
        echo.
        "%EXE%" --winpe-selftest --force-start --selftest-out="%SCRIPT_DIR%winpe-selftest-logs"
        set "RC=%ERRORLEVEL%"
    )
    echo.
    echo ExitCode=%RC%
    pause
    exit /b %RC%
)

echo ============================================================================
echo  [INFO] Khong tim thay agent-desktop.exe tren WinPE nay.
echo  Tu dong chuyen sang che do tich hop --winpe-selftest...
echo  EXE: %EXE%
echo ============================================================================
echo.
"%EXE%" --winpe-selftest --force-start --selftest-out="%SCRIPT_DIR%winpe-selftest-logs"
set "RC=%ERRORLEVEL%"
echo.
echo ExitCode=%RC%
pause
exit /b %RC%
