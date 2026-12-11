<#
.SYNOPSIS
    Standalone, portable real UI/UX E2E & RAM verification runner for LaptopTester on Windows and WinPE.

.DESCRIPTION
    Designed to run directly from a bootable WinPE USB (Anhdv Boot, NHV BOOT, Microsoft WinPE)
    or standard Windows 10/11 without needing the source repository or C# compiler (no Add-Type).
    Operates strictly headless through agent-desktop.exe (--native-id UI Automation) -- never uses --headed.
#>

[CmdletBinding()]
param(
    [string]$ExePath = "",
    [string]$AgentDesktopPath = "",
    [string]$OutputDir = "",
    [switch]$SkipBenchmark,
    [switch]$SkipCamera,
    [switch]$SkipMic,
    [int]$MaxBenchmarkRamDeltaMB = 250,
    [int]$ScanTimeoutSec = 60
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

# Pure UTF-8 stdout/file encoding on Windows PowerShell 5.1
$utf8NoBom = [System.Text.UTF8Encoding]::new($false)
try { [Console]::InputEncoding = $utf8NoBom } catch { }
try { [Console]::OutputEncoding = $utf8NoBom } catch { }
$OutputEncoding = $utf8NoBom

# ---------------------------------------------------------------------------
# Helpers
# ---------------------------------------------------------------------------
function Get-Prop {
    param($Obj, [string]$Name)
    if ($null -eq $Obj) { return $null }
    $p = $Obj.PSObject.Properties[$Name]
    if ($null -eq $p) { return $null }
    return $p.Value
}

function Resolve-TargetExe {
    param([string]$Explicit)
    if (-not [string]::IsNullOrWhiteSpace($Explicit)) {
        if (-not (Test-Path -LiteralPath $Explicit)) {
            throw "Executable not found: $Explicit"
        }
        return (Resolve-Path -LiteralPath $Explicit).Path
    }
    foreach ($dir in @($PSScriptRoot, (Split-Path -Parent $PSScriptRoot))) {
        if ([string]::IsNullOrWhiteSpace($dir) -or -not (Test-Path -LiteralPath $dir)) { continue }
        $cand = Get-ChildItem -Path $dir -Filter "LaptopTester-v*.exe" -File -ErrorAction SilentlyContinue |
            Sort-Object LastWriteTime -Descending | Select-Object -First 1
        if ($null -ne $cand) { return $cand.FullName }
    }
    throw "Could not find LaptopTester-v*.exe beside $PSScriptRoot. Pass -ExePath explicitly."
}

function Resolve-AgentDesktop {
    param([string]$Explicit)
    if (-not [string]::IsNullOrWhiteSpace($Explicit)) {
        if (-not (Test-Path -LiteralPath $Explicit)) {
            throw "agent-desktop.exe not found: $Explicit"
        }
        return (Resolve-Path -LiteralPath $Explicit).Path
    }
    $localCands = @(
        (Join-Path $PSScriptRoot "agent-desktop.exe"),
        (Join-Path $PSScriptRoot "tools\agent-desktop.exe"),
        (Join-Path $env:USERPROFILE ".local\bin\agent-desktop.exe")
    )
    foreach ($p in $localCands) {
        if (-not [string]::IsNullOrWhiteSpace($p) -and (Test-Path -LiteralPath $p)) {
            return (Resolve-Path -LiteralPath $p).Path
        }
    }
    foreach ($cmdName in @("agent-desktop.exe", "agent-desktop")) {
        $cmd = Get-Command $cmdName -ErrorAction SilentlyContinue
        if ($null -ne $cmd) { return $cmd.Source }
    }
    throw "agent-desktop.exe not found in $PSScriptRoot, tools\, PATH, or %USERPROFILE%\.local\bin."
}

$ExePath = Resolve-TargetExe -Explicit $ExePath
$AgentDesktop = Resolve-AgentDesktop -Explicit $AgentDesktopPath
$ExeDir = Split-Path -Parent $ExePath

if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $stamp = (Get-Date).ToString("yyyyMMdd-HHmmss")
    $OutputDir = Join-Path $PSScriptRoot ("winpe-ui-e2e-results\" + $stamp)
}
$OutputDir = [System.IO.Path]::GetFullPath($OutputDir)
$ShotsDir = Join-Path $OutputDir "screenshots"
New-Item -ItemType Directory -Path $OutputDir, $ShotsDir -Force | Out-Null
$MetricsCsv = Join-Path $OutputDir "metrics.csv"
Set-Content -LiteralPath $MetricsCsv -Value "Timestamp,Label,WorkingSetMB,PrivateMemoryMB,PagedMemoryMB,Handles,Threads" -Encoding UTF8

# ---------------------------------------------------------------------------
# Detect WinPE / Environment Context
# ---------------------------------------------------------------------------
$isWinPe = $false
try { $isWinPe = Test-Path -LiteralPath "HKLM:\SYSTEM\CurrentControlSet\Control\MiniNT" } catch { }
$sysRoot = if ($env:SystemRoot) { $env:SystemRoot } else { "C:\Windows" }
$hasXDrive = Test-Path -LiteralPath "X:\"
$totalRamGB = 0.0
$freeRamGB = 0.0
try {
    $os = Get-CimInstance Win32_OperatingSystem -ErrorAction Stop
    $totalRamGB = [math]::Round($os.TotalVisibleMemorySize / 1MB, 2)
    $freeRamGB = [math]::Round($os.FreePhysicalMemory / 1MB, 2)
}
catch {
    try {
        $os = Get-WmiObject Win32_OperatingSystem -ErrorAction SilentlyContinue
        if ($null -ne $os) {
            $totalRamGB = [math]::Round($os.TotalVisibleMemorySize / 1MB, 2)
            $freeRamGB = [math]::Round($os.FreePhysicalMemory / 1MB, 2)
        }
    }
    catch { }
}

Write-Host "[WINPE-UI] Exe        : $ExePath"
Write-Host "[WINPE-UI] AgentDesk  : $AgentDesktop"
Write-Host "[WINPE-UI] OutputDir  : $OutputDir"
Write-Host "[WINPE-UI] WinPE      : $isWinPe | X:\=$hasXDrive | SystemRoot=$sysRoot | RAM=${freeRamGB}/${totalRamGB} GB free/total"

# Snapshot pre-run logs and %TEMP%
$logsDir = Join-Path $ExeDir "logs"
$preLogOffsets = @{}
if (Test-Path -LiteralPath $logsDir) {
    Get-ChildItem -Path $logsDir -Filter "*.log" -File -ErrorAction SilentlyContinue | ForEach-Object {
        $preLogOffsets[$_.FullName] = $_.Length
    }
}
$preTempNames = @{}
if ($env:TEMP -and (Test-Path -LiteralPath $env:TEMP)) {
    Get-ChildItem -Path $env:TEMP -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -like "mic_test_*.wav" -or $_.Name -like "*bench*" } |
        ForEach-Object { $preTempNames[$_.FullName] = $true }
}

# ---------------------------------------------------------------------------
# Suite State & Result Tracking
# ---------------------------------------------------------------------------
$script:SessionId = $null
$script:AppName = [System.IO.Path]::GetFileName($ExePath)
$script:AppPid = 0
$script:MainWindowId = $null
$script:Results = [System.Collections.Generic.List[object]]::new()
$script:Metrics = [System.Collections.Generic.List[object]]::new()
$script:ShotCount = 0
$script:UiaBlocked = $false
$script:SuiteStartedUtc = [DateTimeOffset]::UtcNow

function Add-Check {
    param(
        [string]$Area,
        [ValidateSet("PASS", "WARN", "FAIL", "SKIP")][string]$Status,
        [string]$Detail,
        [long]$ElapsedMs = 0
    )
    $color = switch ($Status) {
        "PASS" { "Green" }
        "WARN" { "Yellow" }
        "FAIL" { "Red" }
        default { "Gray" }
    }
    Write-Host ("[{0,-4}] {1,-30} ({2,5} ms) | {3}" -f $Status, $Area, $ElapsedMs, $Detail) -ForegroundColor $color
    $script:Results.Add([pscustomobject]@{
        Area      = $Area
        Status    = $Status
        Detail    = $Detail
        ElapsedMs = $ElapsedMs
    })
}

function Invoke-Check {
    param(
        [string]$Area,
        [scriptblock]$Body
    )
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    try {
        $res = & $Body
        $sw.Stop()
        if ($res -is [hashtable]) {
            $st = if ($res.ContainsKey("Status")) { $res.Status } else { "PASS" }
            $dt = if ($res.ContainsKey("Detail")) { $res.Detail } else { "OK" }
            Add-Check -Area $Area -Status $st -Detail $dt -ElapsedMs $sw.ElapsedMilliseconds
        }
        else {
            Add-Check -Area $Area -Status "PASS" -Detail ([string]$res) -ElapsedMs $sw.ElapsedMilliseconds
        }
    }
    catch {
        $sw.Stop()
        Add-Check -Area $Area -Status "FAIL" -Detail $_.Exception.Message -ElapsedMs $sw.ElapsedMilliseconds
    }
}

# ---------------------------------------------------------------------------
# Strict Headless agent-desktop CLI Wrapper
# ---------------------------------------------------------------------------
function Invoke-AD {
    param(
        [Parameter(Mandatory = $true)][string[]]$CliArgs,
        [switch]$AllowError
    )
    foreach ($a in $CliArgs) {
        if ($a -eq "--headed") {
            throw "POLICY_VIOLATION: --headed is forbidden in winpe-ui-e2e.ps1"
        }
    }
    $full = [System.Collections.Generic.List[string]]::new()
    foreach ($a in $CliArgs) { $full.Add($a) }
    if ($null -ne $script:SessionId -and -not ($CliArgs -contains "--session") -and $CliArgs[0] -notin @("status", "version", "session", "skills")) {
        $full.Add("--session")
        $full.Add($script:SessionId)
    }

    $prev = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    [string[]]$argArray = $full.ToArray()
    $outLines = & $AgentDesktop @argArray 2>$null
    $rc = $LASTEXITCODE
    $ErrorActionPreference = $prev

    $raw = ($outLines -join "`n").Trim()
    if ([string]::IsNullOrWhiteSpace($raw)) {
        if ($AllowError) {
            return [pscustomobject]@{ ok = $false; error = [pscustomobject]@{ code = "EMPTY_OUTPUT"; message = "exit=$rc" } }
        }
        throw "agent-desktop $($CliArgs[0]) returned empty output (exit=$rc)"
    }
    $parsed = $raw | ConvertFrom-Json
    if (-not $AllowError -and (Get-Prop $parsed "ok") -ne $true) {
        $errObj = Get-Prop $parsed "error"
        $code = [string](Get-Prop $errObj "code")
        $msg = [string](Get-Prop $errObj "message")
        throw "agent-desktop $($CliArgs[0]) failed [$code]: $msg"
    }
    return $parsed
}

function Wait-UiMs {
    param([int]$Ms)
    if ($Ms -le 0) { return }
    [void](Invoke-AD -CliArgs @("wait", "$Ms") -AllowError)
}

function Get-AppWindows {
    $res = Invoke-AD -CliArgs @("list-windows", "--app", $script:AppName) -AllowError
    if ((Get-Prop $res "ok") -ne $true) { return @() }
    $data = Get-Prop $res "data"
    if ($null -eq $data) { return @() }
    return @($data)
}

function Find-ByNativeId {
    param(
        [Parameter(Mandatory = $true)][string]$NativeId,
        [string]$WindowId = $script:MainWindowId,
        [int]$TimeoutMs = 10000
    )
    $findArgs = [System.Collections.Generic.List[string]]::new()
    $findArgs.Add("find")
    $findArgs.Add("--app")
    $findArgs.Add($script:AppName)
    if (-not [string]::IsNullOrWhiteSpace($WindowId)) {
        $findArgs.Add("--window-id")
        $findArgs.Add($WindowId)
    }
    $findArgs.Add("--native-id")
    $findArgs.Add($NativeId)
    $findArgs.Add("--first")
    $findArgs.Add("--timeout-ms")
    $findArgs.Add("$TimeoutMs")
    $res = Invoke-AD -CliArgs $findArgs.ToArray() -AllowError
    if ((Get-Prop $res "ok") -ne $true) { return $null }
    $data = Get-Prop $res "data"
    return (Get-Prop $data "match")
}

function Wait-ForNativeId {
    param(
        [Parameter(Mandatory = $true)][string]$NativeId,
        [int]$TimeoutSec = 15,
        [string]$WindowId = $script:MainWindowId
    )
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($TimeoutSec)
    while ([DateTimeOffset]::UtcNow -lt $deadline) {
        $m = Find-ByNativeId -NativeId $NativeId -WindowId $WindowId -TimeoutMs 4000
        if ($null -ne $m) {
            $states = @(Get-Prop $m "states")
            if (-not ($states -contains "offscreen")) {
                return $m
            }
        }
        Wait-UiMs -Ms 350
    }
    return $null
}

function Test-NodeEnabled {
    param($Node)
    if ($null -eq $Node) { return $false }
    $states = @(Get-Prop $Node "states")
    return (-not ($states -contains "disabled")) -and (-not ($states -contains "offscreen"))
}

function Wait-UntilEnabled {
    param(
        [Parameter(Mandatory = $true)][string]$NativeId,
        [int]$TimeoutSec = 60
    )
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($TimeoutSec)
    while ([DateTimeOffset]::UtcNow -lt $deadline) {
        $m = Find-ByNativeId -NativeId $NativeId -TimeoutMs 4000
        if (Test-NodeEnabled -Node $m) { return $m }
        Wait-UiMs -Ms 1000
    }
    return $null
}

function Click-NativeId {
    param(
        [Parameter(Mandatory = $true)][string]$NativeId,
        [string]$WindowId = $script:MainWindowId,
        [int]$WaitAfterMs = 200
    )
    $m = Find-ByNativeId -NativeId $NativeId -WindowId $WindowId
    if ($null -eq $m) {
        throw "UI element not found: NativeId='$NativeId' (window=$WindowId)"
    }
    $refId = [string](Get-Prop $m "ref_id")
    [void](Invoke-AD -CliArgs @("click", $refId, "--timeout-ms", "10000"))
    if ($WaitAfterMs -gt 0) { Wait-UiMs -Ms $WaitAfterMs }
    return $m
}

function Capture-Shot {
    param([Parameter(Mandatory = $true)][string]$FileName)
    $dest = Join-Path $ShotsDir $FileName
    $shotArgs = @("screenshot", "--app", $script:AppName)
    if (-not [string]::IsNullOrWhiteSpace($script:MainWindowId)) {
        $shotArgs += @("--window-id", $script:MainWindowId)
    }
    $shotArgs += $dest
    $res = Invoke-AD -CliArgs $shotArgs -AllowError
    if ((Get-Prop $res "ok") -eq $true -and (Test-Path -LiteralPath $dest)) {
        $script:ShotCount++
        return $dest
    }
    return $null
}

function Sample-Metrics {
    param([Parameter(Mandatory = $true)][string]$Label)
    if ($script:AppPid -le 0) { return $null }
    $p = Get-Process -Id $script:AppPid -ErrorAction SilentlyContinue
    if ($null -eq $p) { return $null }
    $p.Refresh()
    $ws = [math]::Round($p.WorkingSet64 / 1MB, 2)
    $priv = [math]::Round($p.PrivateMemorySize64 / 1MB, 2)
    $paged = [math]::Round($p.PagedMemorySize64 / 1MB, 2)
    $handles = $p.HandleCount
    $threads = $p.Threads.Count
    $ts = (Get-Date).ToString("o")
    Add-Content -LiteralPath $MetricsCsv -Value "$ts,$Label,$ws,$priv,$paged,$handles,$threads" -Encoding UTF8
    $row = [pscustomobject]@{
        Label    = $Label
        WorkingMB = $ws
        PrivateMB = $priv
        Handles  = $handles
        Threads  = $threads
    }
    $script:Metrics.Add($row)
    return $row
}

# ---------------------------------------------------------------------------
# Pre-Flight: Stop stray instances & verify agent-desktop status
# ---------------------------------------------------------------------------
Get-Process -Name "LaptopTester*" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue

try {
    Invoke-Check -Area "PreFlight.AgentDesktop" {
        $st = Invoke-AD -CliArgs @("status")
        $data = Get-Prop $st "data"
        $ver = [string](Get-Prop $data "version")
        $plat = [string](Get-Prop $data "platform")
        $a11y = [string](Get-Prop (Get-Prop (Get-Prop $data "permissions") "accessibility") "state")
        if ($plat -ne "windows" -or $a11y -ne "granted") {
            if ($a11y -ne "granted") { $script:UiaBlocked = $true }
            return @{ Status = "FAIL"; Detail = "platform=$plat, accessibility=$a11y" }
        }
        $sess = Invoke-AD -CliArgs @("session", "start", "--name", "ltp-winpe-ui", "--no-trace")
        $script:SessionId = [string](Get-Prop (Get-Prop $sess "data") "session_id")
        return "agent-desktop v$ver ($plat, a11y=$a11y, session=$($script:SessionId))"
    }
    if (@($script:Results | Where-Object { $_.Area -eq "PreFlight.AgentDesktop" -and $_.Status -eq "FAIL" }).Count -gt 0) {
        throw "PreFlight.AgentDesktop failed; aborting UI suite cleanly."
    }

    # 1. Launch app headless
    $normalBounds = $null
    Invoke-Check -Area "1.Launch" {
        $res = Invoke-AD -CliArgs @("launch", $ExePath, "--no-attach", "--arg=--force-start", "--timeout", "30000")
        $data = Get-Prop $res "data"
        $script:AppName = [string](Get-Prop $data "app")
        $script:AppPid = [int](Get-Prop $data "pid")
        $win = Get-Prop $data "window"
        if ($null -eq $win) {
            [void](Invoke-AD -CliArgs @("wait", "--window", "LaptopTester", "--timeout", "30000"))
            $wins = Get-AppWindows
            if ($wins.Count -eq 0) { throw "MainWindow did not appear" }
            $win = $wins[0]
        }
        $script:MainWindowId = [string](Get-Prop $win "id")
        $title = [string](Get-Prop $win "title")
        $normalBounds = Get-Prop $win "bounds"
        $w = Get-Prop $normalBounds "width"
        $h = Get-Prop $normalBounds "height"
        return "pid=$($script:AppPid), window=$($script:MainWindowId), title='$title', bounds=${w}x${h}"
    }
    if ($script:AppPid -le 0 -or [string]::IsNullOrWhiteSpace($script:MainWindowId)) {
        throw "Launch failed; aborting UI suite cleanly."
    }

    # 2. Dismiss Onboarding / WhatsNew (if shown) + Baseline Dashboard
    $baselineMetric = $null
    Invoke-Check -Area "2.Onboarding_And_Dashboard" {
        Wait-UiMs -Ms 500
        # Dismiss secondary dialogs (e.g. WhatsNew) if opened
        $wins = Get-AppWindows
        foreach ($w in $wins) {
            $wid = [string](Get-Prop $w "id")
            if ($wid -ne $script:MainWindowId) {
                $btn = Find-ByNativeId -NativeId "WhatsNewGotItButton" -WindowId $wid -TimeoutMs 2000
                if ($null -ne $btn) {
                    [void](Invoke-AD -CliArgs @("click", [string](Get-Prop $btn "ref_id")))
                    Wait-UiMs -Ms 300
                }
            }
        }
        $onb = Find-ByNativeId -NativeId "OnboardingNextButton" -TimeoutMs 3000
        $dismissedOnb = $false
        if (Test-NodeEnabled -Node $onb) {
            [void](Invoke-AD -CliArgs @("click", [string](Get-Prop $onb "ref_id")))
            $dismissedOnb = $true
        }
        Wait-UiMs -Ms 3000
        $dashNode = Wait-ForNativeId -NativeId "DashboardStartGuidedCheckButton" -TimeoutSec 15
        if ($null -eq $dashNode) { throw "DashboardStartGuidedCheckButton did not appear" }

        $winPeBadge = Find-ByNativeId -NativeId "DashboardWinPeBadge" -TimeoutMs 1500
        $badgeVisible = ($null -ne $winPeBadge) -and (-not ((@(Get-Prop $winPeBadge "states")) -contains "offscreen"))
        $baselineMetric = Sample-Metrics -Label "Baseline_Dashboard"
        $shot = Capture-Shot -FileName "01-dashboard.png"
        if ($isWinPe -and -not $badgeVisible) {
            return @{ Status = "WARN"; Detail = "Onboarding=$dismissedOnb, Private=$($baselineMetric.PrivateMB)MB, WinPE badge not visible" }
        }
        return "Onboarding=$dismissedOnb, WinPeBadge=$badgeVisible, Private=$($baselineMetric.PrivateMB)MB, Shot=$([bool]$shot)"
    }

    # 3. Maximize, Auto-Fit Toggle & Restore
    Invoke-Check -Area "3.Maximize_AutoFit_Restore" {
        [void](Click-NativeId -NativeId "ShellMaximize" -WaitAfterMs 600)
        $winsMax = Get-AppWindows
        if ($winsMax.Count -eq 0) { throw "Window lost after maximize" }
        $maxB = Get-Prop $winsMax[0] "bounds"
        $mw = [double](Get-Prop $maxB "width")
        $mh = [double](Get-Prop $maxB "height")
        $nw = [double](Get-Prop $normalBounds "width")
        $nh = [double](Get-Prop $normalBounds "height")
        if ($mw -lt $nw -or $mh -lt $nh) {
            throw "Maximize did not expand bounds (${mw}x${mh} vs normal ${nw}x${nh})"
        }
        [void](Capture-Shot -FileName "02-maximized-dashboard.png")

        # Toggle Auto-Fit OFF -> 100% -> ON
        $afOn = Click-NativeId -NativeId "SidebarAutoFitButton" -WaitAfterMs 500
        $afOff = Find-ByNativeId -NativeId "SidebarAutoFitButton"
        [void](Capture-Shot -FileName "03-maximized-autofit-off.png")
        [void](Click-NativeId -NativeId "SidebarAutoFitButton" -WaitAfterMs 500)

        # Restore back to normal window
        [void](Click-NativeId -NativeId "ShellMaximize" -WaitAfterMs 600)
        $winsRest = Get-AppWindows
        $restB = Get-Prop $winsRest[0] "bounds"
        $rw = [double](Get-Prop $restB "width")
        $rh = [double](Get-Prop $restB "height")
        if ($rw -gt ($mw - 10) -and $rh -gt ($mh - 10) -and $nw -lt $mw) {
            return @{ Status = "WARN"; Detail = "Max=${mw}x${mh}, Restore=${rw}x${rh} stayed maximized" }
        }
        return "Normal=${nw}x${nh}, Max=${mw}x${mh}, Restored=${rw}x${rh}, AutoFitToggled='$($afOn.name)' -> '$($afOff.name)'"
    }

    # 4. Dark <-> Light Theme & Live EN <-> VI Language Switching
    Invoke-Check -Area "4.Theme_And_Language" {
        [void](Click-NativeId -NativeId "SidebarThemeButton" -WaitAfterMs 400)
        [void](Capture-Shot -FileName "04-light-theme.png")
        [void](Click-NativeId -NativeId "SidebarThemeButton" -WaitAfterMs 400)

        $navBefore = [string](Get-Prop (Find-ByNativeId -NativeId "MainNavHome") "name")
        [void](Click-NativeId -NativeId "SidebarLangButton" -WaitAfterMs 400)
        $navAfter = [string](Get-Prop (Find-ByNativeId -NativeId "MainNavHome") "name")
        [void](Click-NativeId -NativeId "SidebarLangButton" -WaitAfterMs 400)
        $navRestored = [string](Get-Prop (Find-ByNativeId -NativeId "MainNavHome") "name")

        if ($navBefore -eq $navAfter) {
            return @{ Status = "FAIL"; Detail = "MainNavHome did not change on language toggle ('$navBefore')" }
        }
        return "Theme Dark<->Light OK; Lang '$navBefore' -> '$navAfter' -> '$navRestored'"
    }

    # 5. Command Palette (Ctrl+K)
    Invoke-Check -Area "5.CommandPalette" {
        [void](Click-NativeId -NativeId "ShellCommandPalette" -WaitAfterMs 300)
        $searchBox = Wait-ForNativeId -NativeId "CommandPaletteSearchBox" -TimeoutSec 5
        if ($null -eq $searchBox) { throw "CommandPaletteSearchBox did not appear" }
        [void](Capture-Shot -FileName "05-command-palette.png")
        [void](Click-NativeId -NativeId "CommandPaletteCloseButton" -WaitAfterMs 300)
        return "CommandPalette opened & closed cleanly"
    }

    # 6. Guided Check Flow (AutoScan -> Verdict -> Save History)
    Invoke-Check -Area "6.GuidedCheck" {
        [void](Click-NativeId -NativeId "MainNavHome" -WaitAfterMs 300)
        [void](Click-NativeId -NativeId "DashboardStartGuidedCheckButton" -WaitAfterMs 500)

        $deadline = [DateTimeOffset]::UtcNow.AddSeconds($ScanTimeoutSec)
        $reachedVerdict = $false
        while ([DateTimeOffset]::UtcNow -lt $deadline) {
            $skipBtn = Find-ByNativeId -NativeId "GuidedCheckSkipPeripheralsButton" -TimeoutMs 2000
            if (Test-NodeEnabled -Node $skipBtn) {
                [void](Invoke-AD -CliArgs @("click", [string](Get-Prop $skipBtn "ref_id")))
                Wait-UiMs -Ms 500
            }
            $verdictAction = Find-ByNativeId -NativeId "GuidedCheckSaveHistoryButton" -TimeoutMs 2500
            if ($null -eq $verdictAction) {
                $verdictAction = Find-ByNativeId -NativeId "GuidedCheckOpenReportButton" -TimeoutMs 2500
            }
            if ($null -ne $verdictAction) {
                $states = @(Get-Prop $verdictAction "states")
                if (-not ($states -contains "offscreen")) {
                    $reachedVerdict = $true
                    break
                }
            }
            Wait-UiMs -Ms 1500
        }
        if (-not $reachedVerdict) { throw "GuidedCheck did not reach verdict within ${ScanTimeoutSec}s" }

        [void](Capture-Shot -FileName "06-guided-verdict.png")
        $saveBtn = Find-ByNativeId -NativeId "GuidedCheckSaveHistoryButton" -TimeoutMs 3000
        if (Test-NodeEnabled -Node $saveBtn) {
            [void](Invoke-AD -CliArgs @("click", [string](Get-Prop $saveBtn "ref_id")))
            Wait-UiMs -Ms 300
        }
        $m = Sample-Metrics -Label "After_GuidedCheck"
        return "Verdict reached & saved; Private=$($m.PrivateMB)MB"
    }

    # 7. Single Tests Hub (21 Modules) & Filters
    Invoke-Check -Area "7.SingleTests_Hub" {
        [void](Click-NativeId -NativeId "MainNavHardware" -WaitAfterMs 400)
        [void](Click-NativeId -NativeId "ToolsFilterHardware" -WaitAfterMs 250)
        [void](Click-NativeId -NativeId "ToolsFilterDevices" -WaitAfterMs 250)
        [void](Click-NativeId -NativeId "ToolsFilterAll" -WaitAfterMs 250)
        [void](Capture-Shot -FileName "07-tools-hub.png")
        return "Hub filters Hardware/Devices/All OK"
    }

    # 8. Benchmark x2 + LOH RAM Reclamation Gate
    if (-not $SkipBenchmark) {
        Invoke-Check -Area "8.Benchmark_x2_RAM" {
            [void](Click-NativeId -NativeId "MainNavHardware" -WaitAfterMs 300)
            [void](Click-NativeId -NativeId "HardwareHubBenchmarkTile" -WaitAfterMs 400)
            [void](Click-NativeId -NativeId "BenchmarkRunAllButton" -WaitAfterMs 1000)
            $btn1 = Wait-UntilEnabled -NativeId "BenchmarkRunAllButton" -TimeoutSec 60
            if ($null -eq $btn1) { throw "Benchmark Run 1 timed out" }
            $m1 = Sample-Metrics -Label "Benchmark_Run1"

            [void](Click-NativeId -NativeId "BenchmarkRunAllButton" -WaitAfterMs 1000)
            $btn2 = Wait-UntilEnabled -NativeId "BenchmarkRunAllButton" -TimeoutSec 60
            if ($null -eq $btn2) { throw "Benchmark Run 2 timed out" }
            $m2 = Sample-Metrics -Label "Benchmark_Run2"
            [void](Capture-Shot -FileName "08-benchmark.png")

            $delta = [math]::Round($m2.PrivateMB - $baselineMetric.PrivateMB, 2)
            if ($delta -gt $MaxBenchmarkRamDeltaMB) {
                return @{ Status = "FAIL"; Detail = "LOH/RAM delta +${delta}MB exceeded ${MaxBenchmarkRamDeltaMB}MB (Run1=$($m1.PrivateMB)MB, Run2=$($m2.PrivateMB)MB)" }
            }
            return "Run1=$($m1.PrivateMB)MB, Run2=$($m2.PrivateMB)MB (delta vs baseline=+${delta}MB <= ${MaxBenchmarkRamDeltaMB}MB)"
        }
    }
    else {
        Add-Check -Area "8.Benchmark_x2_RAM" -Status "SKIP" -Detail "Skipped via -SkipBenchmark"
    }

    # 9. Core Hardware & Peripheral UI Checks
    Invoke-Check -Area "9a.CoreInfo_Battery_BIOS" {
        foreach ($tile in @("HardwareHubHardwareTile", "HardwareHubAntiFakeTile", "HardwareHubBatteryTile", "HardwareHubBiosTile")) {
            [void](Click-NativeId -NativeId "MainNavHardware" -WaitAfterMs 250)
            [void](Click-NativeId -NativeId $tile -WaitAfterMs 350)
        }
        return "HardwareInfo, AntiFake, Battery, BIOS views loaded cleanly"
    }

    Invoke-Check -Area "9b.Storage_Speed_SMART" {
        [void](Click-NativeId -NativeId "MainNavHardware" -WaitAfterMs 250)
        [void](Click-NativeId -NativeId "HardwareHubStorageTile" -WaitAfterMs 400)
        $runBtn = Wait-UntilEnabled -NativeId "StorageRunFullTestButton" -TimeoutSec 10
        if ($null -eq $runBtn) {
            return @{ Status = "WARN"; Detail = "No writable target drive available (X:\ WinPE excluded)" }
        }
        [void](Invoke-AD -CliArgs @("click", [string](Get-Prop $runBtn "ref_id")))
        Wait-UiMs -Ms 3000
        $doneBtn = Wait-UntilEnabled -NativeId "StorageRunFullTestButton" -TimeoutSec 45
        if ($null -eq $doneBtn) { throw "Storage test timed out" }
        $m = Sample-Metrics -Label "Storage_Benchmark"
        return "Storage speed & SMART completed; Private=$($m.PrivateMB)MB"
    }

    Invoke-Check -Area "9c.Temperature_CPU_Stress" {
        [void](Click-NativeId -NativeId "MainNavHardware" -WaitAfterMs 250)
        [void](Click-NativeId -NativeId "HardwareHubTemperatureTile" -WaitAfterMs 400)
        [void](Click-NativeId -NativeId "TemperatureStartStressButton" -WaitAfterMs 400)

        # Handle confirmation modal if opened
        $wins = Get-AppWindows
        foreach ($w in $wins) {
            $wid = [string](Get-Prop $w "id")
            if ($wid -ne $script:MainWindowId) {
                $okRes = Invoke-AD -CliArgs @("find", "--app", $script:AppName, "--window-id", $wid, "--role", "button", "--last") -AllowError
                $okBtn = Get-Prop (Get-Prop $okRes "data") "match"
                if ($null -ne $okBtn) {
                    [void](Invoke-AD -CliArgs @("click", [string](Get-Prop $okBtn "ref_id")))
                }
            }
        }
        Wait-UiMs -Ms 3000
        $stopBtn = Find-ByNativeId -NativeId "TemperatureStopStressButton" -TimeoutMs 3000
        if (Test-NodeEnabled -Node $stopBtn) {
            [void](Invoke-AD -CliArgs @("click", [string](Get-Prop $stopBtn "ref_id")))
            Wait-UiMs -Ms 800
        }
        $m = Sample-Metrics -Label "CpuStress_Stopped"
        return "CPU Stress start/stop completed; Private=$($m.PrivateMB)MB"
    }

    if (-not $SkipCamera) {
        Invoke-Check -Area "9d.Webcam_Start_Capture_Stop" {
            [void](Click-NativeId -NativeId "MainNavHardware" -WaitAfterMs 250)
            [void](Click-NativeId -NativeId "DeviceHubCameraTile" -WaitAfterMs 500)
            $toggle = Find-ByNativeId -NativeId "CameraToggleButton" -TimeoutMs 4000
            if (-not (Test-NodeEnabled -Node $toggle)) {
                return @{ Status = "WARN"; Detail = "Camera toggle unavailable/disabled (no camera driver in this WinPE)" }
            }
            [void](Invoke-AD -CliArgs @("click", [string](Get-Prop $toggle "ref_id")))
            Wait-UiMs -Ms 2000
            $capBtn = Find-ByNativeId -NativeId "CameraCaptureButton" -TimeoutMs 2500
            $captured = $false
            if (Test-NodeEnabled -Node $capBtn) {
                [void](Invoke-AD -CliArgs @("click", [string](Get-Prop $capBtn "ref_id")))
                $captured = $true
                Wait-UiMs -Ms 400
            }
            $stopCam = Find-ByNativeId -NativeId "CameraToggleButton" -TimeoutMs 2500
            if (Test-NodeEnabled -Node $stopCam) {
                [void](Invoke-AD -CliArgs @("click", [string](Get-Prop $stopCam "ref_id")))
                Wait-UiMs -Ms 800
            }
            $m = Sample-Metrics -Label "Camera_Stopped"
            if (-not $captured) {
                return @{ Status = "WARN"; Detail = "Camera toggled but capture button remained disabled (camera absent/busy); Private=$($m.PrivateMB)MB" }
            }
            return "Camera live start/capture/stop OK; Private=$($m.PrivateMB)MB"
        }
    }
    else {
        Add-Check -Area "9d.Webcam_Start_Capture_Stop" -Status "SKIP" -Detail "Skipped via -SkipCamera"
    }

    if (-not $SkipMic) {
        Invoke-Check -Area "9e.Microphone_Rec_Play_Clear" {
            [void](Click-NativeId -NativeId "MainNavHardware" -WaitAfterMs 250)
            [void](Click-NativeId -NativeId "DeviceHubMicrophoneTile" -WaitAfterMs 500)
            $recBtn = Find-ByNativeId -NativeId "MicStartButton" -TimeoutMs 3000
            if (-not (Test-NodeEnabled -Node $recBtn)) {
                return @{ Status = "WARN"; Detail = "MicStartButton disabled (audio input missing/unloaded in WinPE)" }
            }
            [void](Invoke-AD -CliArgs @("click", [string](Get-Prop $recBtn "ref_id")))
            Wait-UiMs -Ms 1800
            $stopBtn = Find-ByNativeId -NativeId "MicStopButton" -TimeoutMs 2000
            if (Test-NodeEnabled -Node $stopBtn) {
                [void](Invoke-AD -CliArgs @("click", [string](Get-Prop $stopBtn "ref_id")))
                Wait-UiMs -Ms 300
            }
            $playBtn = Find-ByNativeId -NativeId "MicPlayButton" -TimeoutMs 2000
            $played = $false
            if (Test-NodeEnabled -Node $playBtn) {
                [void](Invoke-AD -CliArgs @("click", [string](Get-Prop $playBtn "ref_id")))
                $played = $true
                Wait-UiMs -Ms 800
            }
            $clrBtn = Find-ByNativeId -NativeId "MicClearButton" -TimeoutMs 2000
            if (Test-NodeEnabled -Node $clrBtn) {
                [void](Invoke-AD -CliArgs @("click", [string](Get-Prop $clrBtn "ref_id")))
                Wait-UiMs -Ms 300
            }
            $m = Sample-Metrics -Label "Mic_Cleared"
            if (-not $played) {
                return @{ Status = "WARN"; Detail = "Mic recording triggered without playable capture (no active mic driver in WinPE); Private=$($m.PrivateMB)MB" }
            }
            return "Mic record/stop/play/clear OK; Private=$($m.PrivateMB)MB"
        }
    }
    else {
        Add-Check -Area "9e.Microphone_Rec_Play_Clear" -Status "SKIP" -Detail "Skipped via -SkipMic"
    }

    Invoke-Check -Area "9f.Remaining_Device_Views" {
        foreach ($tile in @(
            "HardwareHubDriverHealthTile",
            "DeviceHubDisplayTile",
            "DeviceHubKeyboardTile",
            "DeviceHubTouchpadTile",
            "DeviceHubSpeakerTile",
            "DeviceHubUsbTile",
            "DeviceHubConnectivityTile"
        )) {
            [void](Click-NativeId -NativeId "MainNavHardware" -WaitAfterMs 200)
            [void](Click-NativeId -NativeId $tile -WaitAfterMs 300)
        }
        return "Driver, Display, Keyboard, Touchpad, Speaker, USB, Connectivity views loaded cleanly"
    }

    # 10. Export Report & History Compare
    Invoke-Check -Area "10.Report_And_HistoryCompare" {
        [void](Click-NativeId -NativeId "MainNavReport" -WaitAfterMs 400)
        [void](Capture-Shot -FileName "09-report.png")
        $saveRep = Find-ByNativeId -NativeId "ReportSaveToHistoryButton" -TimeoutMs 3000
        if (Test-NodeEnabled -Node $saveRep) {
            [void](Invoke-AD -CliArgs @("click", [string](Get-Prop $saveRep "ref_id")))
            Wait-UiMs -Ms 300
        }

        [void](Click-NativeId -NativeId "MainNavHistory" -WaitAfterMs 400)
        $cmpBtn = Find-ByNativeId -NativeId "HistoryCompareLatestButton" -TimeoutMs 3000
        $compared = $false
        if (Test-NodeEnabled -Node $cmpBtn) {
            [void](Invoke-AD -CliArgs @("click", [string](Get-Prop $cmpBtn "ref_id")))
            Wait-UiMs -Ms 800
            $compared = $true
        }
        [void](Capture-Shot -FileName "10-compare.png")
        return "Report saved; HistoryCompare=$compared"
    }

    # 11. Settle + Single-Click Close (X) While Maximized
    Invoke-Check -Area "11.Maximized_1Click_CloseX" {
        [void](Click-NativeId -NativeId "MainNavHome" -WaitAfterMs 2500)
        $settled = Sample-Metrics -Label "PostE2E_Settled"
        [void](Click-NativeId -NativeId "ShellMaximize" -WaitAfterMs 600)
        $closeBtn = Find-ByNativeId -NativeId "ShellClose" -TimeoutMs 3000
        if ($null -eq $closeBtn) { throw "ShellClose button missing while maximized" }
        [void](Invoke-AD -CliArgs @("click", [string](Get-Prop $closeBtn "ref_id")))
        Wait-UiMs -Ms 2000

        $stillAlive = Get-Process -Id $script:AppPid -ErrorAction SilentlyContinue
        if ($null -ne $stillAlive) {
            [void](Invoke-AD -CliArgs @("close-app", $script:AppName) -AllowError)
            throw "Single-click ShellClose while maximized did NOT exit process (pid=$($script:AppPid) stayed open)"
        }
        return "Single-click Close (X) while maximized exited cleanly (0 leftover procs, Settled Private=$($settled.PrivateMB)MB)"
    }

    # 12. Zero-Error Log Gate & Temp File Audit
    Invoke-Check -Area "12.Logs_And_Temp_Audit" {
        $errLines = [System.Collections.Generic.List[string]]::new()
        if (Test-Path -LiteralPath $logsDir) {
            Get-ChildItem -Path $logsDir -Filter "*.log" -File -ErrorAction SilentlyContinue | ForEach-Object {
                $startOffset = if ($preLogOffsets.ContainsKey($_.FullName)) { [long]$preLogOffsets[$_.FullName] } else { 0L }
                if ($_.Length -gt $startOffset) {
                    $fs = [System.IO.FileStream]::new($_.FullName, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite)
                    try {
                        [void]$fs.Seek($startOffset, [System.IO.SeekOrigin]::Begin)
                        $sr = [System.IO.StreamReader]::new($fs, [System.Text.Encoding]::UTF8)
                        $newText = $sr.ReadToEnd()
                        foreach ($line in ($newText -split "`r?`n")) {
                            if ($line -match '\[ERR\]|\[FTL\]|OutOfMemory') {
                                $errLines.Add("$($_.Name): $line")
                            }
                        }
                    }
                    finally { $fs.Dispose() }
                }
            }
        }
        $crashFiles = @(Get-ChildItem -Path $ExeDir -Filter "*crash*" -File -ErrorAction SilentlyContinue)
        $newTemp = @()
        if ($env:TEMP -and (Test-Path -LiteralPath $env:TEMP)) {
            $newTemp = @(Get-ChildItem -Path $env:TEMP -ErrorAction SilentlyContinue |
                Where-Object { ($_.Name -like "mic_test_*.wav" -or $_.Name -like "*bench*") -and -not $preTempNames.ContainsKey($_.FullName) } |
                Select-Object -ExpandProperty FullName)
        }
        if ($errLines.Count -gt 0 -or $crashFiles.Count -gt 0 -or $newTemp.Count -gt 0) {
            throw "Errors=$($errLines.Count), CrashFiles=$($crashFiles.Count), LeftoverTemp=$($newTemp.Count)"
        }
        return "0 [ERR]/[FTL] log entries, 0 crash files, 0 leftover temp files"
    }
}
catch {
    $abortMsg = $_.Exception.Message
    if ($abortMsg -match 'EnumWindows|UIAutomation|accessibility|a11y|denied|interactive desktop|window station') {
        $script:UiaBlocked = $true
    }
    foreach ($r in $script:Results) {
        if ($r.Status -eq "FAIL" -and $r.Detail -match 'EnumWindows|UIAutomation|a11y=denied|ACCESS_DENIED|interactive desktop|window station') {
            $script:UiaBlocked = $true
        }
    }
    Add-Check -Area "Suite.Abort" -Status "FAIL" -Detail $abortMsg
}
finally {
    if ($script:AppPid -gt 0) {
        $left = Get-Process -Id $script:AppPid -ErrorAction SilentlyContinue
        if ($null -ne $left -and $null -ne $AgentDesktop) {
            [void](Invoke-AD -CliArgs @("close-app", $script:AppName) -AllowError)
        }
    }
    if ($null -ne $script:SessionId) {
        [void](Invoke-AD -CliArgs @("session", "end", $script:SessionId) -AllowError)
    }
}

# ---------------------------------------------------------------------------
# Emit Reports (TXT + JSON)
# ---------------------------------------------------------------------------
$passCount = @($script:Results | Where-Object { $_.Status -eq "PASS" }).Count
$warnCount = @($script:Results | Where-Object { $_.Status -eq "WARN" }).Count
$failCount = @($script:Results | Where-Object { $_.Status -eq "FAIL" }).Count
$skipCount = @($script:Results | Where-Object { $_.Status -eq "SKIP" }).Count

$reportObj = [ordered]@{
    exePath      = $ExePath
    isWinPe      = $isWinPe
    hasXDrive    = $hasXDrive
    totalRamGB   = $totalRamGB
    freeRamGB    = $freeRamGB
    startedUtc   = $script:SuiteStartedUtc.ToString("o")
    finishedUtc  = [DateTimeOffset]::UtcNow.ToString("o")
    summary      = [ordered]@{
        pass       = $passCount
        warn       = $warnCount
        fail       = $failCount
        skip       = $skipCount
        screenshots = $script:ShotCount
    }
    checks       = $script:Results
    metrics      = $script:Metrics
}
$jsonPath = Join-Path $OutputDir "winpe-ui-e2e-report.json"
$txtPath = Join-Path $OutputDir "winpe-ui-e2e-report.txt"
[System.IO.File]::WriteAllText($jsonPath, ($reportObj | ConvertTo-Json -Depth 8), $utf8NoBom)

$sb = [System.Text.StringBuilder]::new()
[void]$sb.AppendLine("LaptopTester Real UI/UX E2E Report (Windows / WinPE)")
[void]$sb.AppendLine("Exe        : $ExePath")
[void]$sb.AppendLine("Environment: WinPE=$isWinPe | X:\=$hasXDrive | RAM=${freeRamGB}/${totalRamGB} GB")
[void]$sb.AppendLine("Summary    : PASS=$passCount, WARN=$warnCount, FAIL=$failCount, SKIP=$skipCount, Shots=$($script:ShotCount)")
[void]$sb.AppendLine(("-" * 78))
foreach ($r in $script:Results) {
    [void]$sb.AppendLine(("[{0,-4}] {1,-30} ({2,5} ms) | {3}" -f $r.Status, $r.Area, $r.ElapsedMs, $r.Detail))
}
[void]$sb.AppendLine(("-" * 78))
[void]$sb.AppendLine("RAM / Handle Telemetry:")
foreach ($m in $script:Metrics) {
    [void]$sb.AppendLine(("  {0,-24} WS={1,7} MB | Private={2,7} MB | Handles={3,5} | Threads={4,3}" -f $m.Label, $m.WorkingMB, $m.PrivateMB, $m.Handles, $m.Threads))
}
[System.IO.File]::WriteAllText($txtPath, $sb.ToString(), [System.Text.UTF8Encoding]::new($true))

foreach ($r in $script:Results) {
    if ($r.Area -in @("PreFlight.AgentDesktop", "1.Launch") -and $r.Status -eq "FAIL" -and
        $r.Detail -match 'EnumWindows|UIAutomation|a11y=denied|ACCESS_DENIED|interactive desktop|window station') {
        $script:UiaBlocked = $true
    }
}

Write-Host ""
Write-Host "================ WINPE REAL UI/UX E2E SUMMARY ================" -ForegroundColor Cyan
Write-Host "PASS=$passCount  WARN=$warnCount  FAIL=$failCount  SKIP=$skipCount  Screenshots=$($script:ShotCount)"
Write-Host "Report TXT : $txtPath"
Write-Host "Report JSON: $jsonPath"
Write-Host "Metrics CSV: $MetricsCsv"

if ($script:UiaBlocked) {
    Write-Host "[WARN] UI Automation desktop access unavailable (ExitCode=2 for --winpe-selftest fallback)." -ForegroundColor Yellow
    exit 2
}
if ($failCount -gt 0) { exit 1 }
exit 0
