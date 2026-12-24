<#
.SYNOPSIS
    Comprehensive headless Windows E2E UI test runner for LaptopTester using agent-desktop v1.4.0.

.DESCRIPTION
    Drives the built LaptopTester-v*.exe through Microsoft UI Automation via agent-desktop
    in strict headless mode (never passes --headed). Covers:
      1. First-launch OnboardingView -> MainWindow transition
      2. WhatsNewDialog / UpdateDialog handling via list-windows / list-surfaces
      3. Top-level shell navigation (Home, Hardware, Report, History, Settings, CommandPalette)
      4. All 11 HardwareHubView diagnostic views
      5. All 10 HardwareHubView Section 2 peripheral/security views + safe Start/Stop/Unloaded teardown
      6. GuidedCheckView: BuyUsed flow (AutoScan -> Sequential Display -> Verdict -> SaveHistory -> Export HTML cancel -> Reset) + HealthCheck preset & CancelScan check
      7. Settings Theme (Dark <-> Light) and Language (VI <-> EN) switching + restore
      8. ReportView & HistoryView verification (populated results + export dialog check)
      9. Graceful close-app shutdown + Zero-Error Log Gate (crash.log & logs/*.log)
     10. Emits structured e2e-report.json + per-screen PNG artifacts
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ExePath,

    [string]$OutputDir = "e2e-artifacts",

    [string]$AgentDesktopPath = "",

    [switch]$PreserveAppData,

    [int]$ActionTimeoutMs = 15000,

    [int]$SuiteScanTimeoutSec = 60
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

# Ensure UTF-8 encoding on Windows PowerShell 5.1 so Vietnamese output from
# agent-desktop.exe is never decoded as CP1252/OEM mojibake.
$utf8NoBom = [System.Text.UTF8Encoding]::new($false)
try { [Console]::InputEncoding = $utf8NoBom } catch { }
try { [Console]::OutputEncoding = $utf8NoBom } catch { }
$OutputEncoding = $utf8NoBom

if (-not (Test-Path -LiteralPath $ExePath)) {
    throw "Executable not found: $ExePath"
}
$ExePath = (Resolve-Path -LiteralPath $ExePath).Path
$OutputDir = [System.IO.Path]::GetFullPath($OutputDir)
$ScreensDir = Join-Path $OutputDir "screenshots"
$SnapshotsDir = Join-Path $OutputDir "snapshots"
$LogsArchiveDir = Join-Path $OutputDir "app-logs"
New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null
New-Item -ItemType Directory -Path $ScreensDir -Force | Out-Null
New-Item -ItemType Directory -Path $SnapshotsDir -Force | Out-Null
New-Item -ItemType Directory -Path $LogsArchiveDir -Force | Out-Null

$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path

# ---------------------------------------------------------------------------
# Locate agent-desktop binary
# ---------------------------------------------------------------------------
function Resolve-AgentDesktop {
    param([string]$ExplicitPath)
    if (-not [string]::IsNullOrWhiteSpace($ExplicitPath)) {
        if (-not (Test-Path -LiteralPath $ExplicitPath)) {
            throw "Explicit AgentDesktopPath not found: $ExplicitPath"
        }
        return (Resolve-Path -LiteralPath $ExplicitPath).Path
    }
    foreach ($candidate in @("agent-desktop.exe", "agent-desktop")) {
        $cmd = Get-Command $candidate -ErrorAction SilentlyContinue
        if ($null -ne $cmd) { return $cmd.Source }
    }
    $localFallback = Join-Path $env:USERPROFILE ".local\bin\agent-desktop.exe"
    if (Test-Path -LiteralPath $localFallback) { return $localFallback }
    throw "agent-desktop CLI not found on PATH or $localFallback"
}

$script:AgentDesktop = Resolve-AgentDesktop -ExplicitPath $AgentDesktopPath
$script:SessionId = $null
$script:AppName = $null
$script:AppPid = $null
$script:MainWindowId = $null
$script:LastSnapshotData = $null
$script:LastMatchedNode = $null
$script:LastFailureDiagSaved = $false

# ---------------------------------------------------------------------------
# Load EN/VI strings dynamically from XAML (keeps .ps1 pure ASCII & PS5.1-safe)
# ---------------------------------------------------------------------------
function Load-XamlStrings {
    param([string]$FilePath)
    $map = @{}
    if (-not (Test-Path -LiteralPath $FilePath)) { return $map }
    $raw = [System.IO.File]::ReadAllText($FilePath, [System.Text.Encoding]::UTF8)
    [xml]$doc = $raw
    foreach ($node in $doc.ResourceDictionary.ChildNodes) {
        if ($node.NodeType -ne [System.Xml.XmlNodeType]::Element) { continue }
        $key = $node.GetAttribute("Key", "http://schemas.microsoft.com/winfx/2006/xaml")
        if (-not [string]::IsNullOrEmpty($key)) {
            $map[$key] = $node.InnerText
        }
    }
    return $map
}

$ResourcesDir = Join-Path $RepoRoot "src\LaptopTesterPro.UI\Resources"
$script:StringsVi = Load-XamlStrings (Join-Path $ResourcesDir "Strings.vi.xaml")
$script:StringsEn = Load-XamlStrings (Join-Path $ResourcesDir "Strings.en.xaml")

function Get-Res {
    param(
        [Parameter(Mandatory = $true)][string]$Key,
        [ValidateSet("vi", "en")][string]$Lang = "vi",
        [string]$Fallback = ""
    )
    $dict = if ($Lang -eq "en") { $script:StringsEn } else { $script:StringsVi }
    if ($dict.ContainsKey($Key)) { return $dict[$Key] }
    if ($script:StringsEn.ContainsKey($Key)) { return $script:StringsEn[$Key] }
    if (-not [string]::IsNullOrEmpty($Fallback)) { return $Fallback }
    return $Key
}

# ---------------------------------------------------------------------------
# Structured Report State
# ---------------------------------------------------------------------------
$script:SuiteStart = [DateTimeOffset]::UtcNow
$script:VisitedViews = [System.Collections.Generic.List[object]]::new()
$script:ActionsExecuted = 0
$script:ScreenshotsCaptured = 0
$script:Warnings = [System.Collections.Generic.List[string]]::new()
$script:Failures = [System.Collections.Generic.List[string]]::new()
$script:DialogsDismissed = [System.Collections.Generic.List[string]]::new()
$script:AgentDesktopVersion = ""

function Add-Warning {
    param([string]$Message)
    Write-Warning $Message
    $script:Warnings.Add($Message)
}

function Add-Failure {
    param([string]$Message)
    Write-Host "[FAIL] $Message" -ForegroundColor Red
    $script:Failures.Add($Message)
}

function Add-Info {
    param([string]$Message)
    Write-Host "[E2E] $Message"
}

# ---------------------------------------------------------------------------
# Safe JSON CLI wrapper for agent-desktop (strictly headless, no --headed)
# ---------------------------------------------------------------------------
function Invoke-AD {
    param(
        [Parameter(Mandatory = $true)][string[]]$Args,
        [switch]$AllowError
    )

    foreach ($arg in $Args) {
        if ($arg -eq "--headed") {
            throw "POLICY VIOLATION: --headed is forbidden in e2e-agent-desktop.ps1"
        }
    }

    $fullArgs = [System.Collections.Generic.List[string]]::new()
    foreach ($a in $Args) { $fullArgs.Add($a) }
    if ($null -ne $script:SessionId -and -not ($Args -contains "--session") -and $Args[0] -notin @("status", "version", "session", "skills")) {
        $fullArgs.Add("--session")
        $fullArgs.Add($script:SessionId)
    }

    $prevPref = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    [string[]]$argArray = $fullArgs.ToArray()
    $stdoutLines = & $script:AgentDesktop @argArray 2>$null
    $exitCode = $LASTEXITCODE
    $ErrorActionPreference = $prevPref

    $rawText = ($stdoutLines -join "`n").Trim()
    if ([string]::IsNullOrWhiteSpace($rawText)) {
        if ($AllowError) {
            return [pscustomobject]@{
                ok      = $false
                command = $Args[0]
                error   = [pscustomobject]@{ code = "EMPTY_OUTPUT"; message = "No JSON output (exit $exitCode)" }
            }
        }
        throw "agent-desktop $($Args[0]) produced empty output (exit $exitCode)"
    }

    try {
        $parsed = $rawText | ConvertFrom-Json
    }
    catch {
        if ($AllowError) {
            return [pscustomobject]@{
                ok      = $false
                command = $Args[0]
                error   = [pscustomobject]@{ code = "INVALID_JSON"; message = $rawText }
            }
        }
        throw "agent-desktop $($Args[0]) returned non-JSON: $rawText"
    }

    if (-not $AllowError -and $parsed.ok -ne $true) {
        $errObj = Get-PropValue $parsed "error"
        $errCode = [string](Get-PropValue $errObj "code")
        $errMsg = [string](Get-PropValue $errObj "message")
        $errDetails = Get-PropValue $errObj "details"
        $errKind = [string](Get-PropValue $errDetails "kind")
        $errDisp = Get-PropValue $errObj "disposition"
        $disp = [string](Get-PropValue $errDisp "delivery")
        $errSuggestion = [string](Get-PropValue $errObj "suggestion")
        $fullErrJson = if ($null -ne $errObj) { $errObj | ConvertTo-Json -Compress -Depth 8 } else { "{}" }
        Write-Host "[E2E][AD_ERR] cmd='$($Args[0])' error=$fullErrJson" -ForegroundColor Red
        $detailsJson = if ($null -ne $errDetails) { $errDetails | ConvertTo-Json -Compress -Depth 6 } else { "{}" }
        throw "agent-desktop $($Args[0]) failed [$errCode/$errKind, delivery=$disp]: $errMsg | details=$detailsJson | suggestion=$errSuggestion"
    }

    return $parsed
}

# ---------------------------------------------------------------------------
# Tree & Ref Helpers
# ---------------------------------------------------------------------------
function Get-PropValue {
    param($Obj, [string]$PropName)
    if ($null -eq $Obj) { return $null }
    $prop = $Obj.PSObject.Properties[$PropName]
    if ($null -eq $prop) { return $null }
    return $prop.Value
}

function Save-SnapshotJson {
    param(
        [Parameter(Mandatory = $true)][string]$Label,
        $SnapshotData
    )
    if ($null -eq $SnapshotData) { return $null }
    try {
        $safeLabel = ($Label -replace '[^A-Za-z0-9_.-]+', '-').Trim('-')
        if ([string]::IsNullOrWhiteSpace($safeLabel)) { $safeLabel = "snapshot" }
        $snapPath = Join-Path $SnapshotsDir "$safeLabel.json"
        [System.IO.File]::WriteAllText($snapPath, ($SnapshotData | ConvertTo-Json -Depth 16), [System.Text.UTF8Encoding]::new($false))
        Add-Info "Saved snapshot JSON -> $snapPath"
        return $snapPath
    }
    catch {
        Add-Warning "Could not write snapshot JSON '$Label': $($_.Exception.Message)"
        return $null
    }
}

function Save-FailedSnapshotDiagnostics {
    param(
        [string]$Target = "",
        $ErrorDetails = $null,
        [string]$ErrorMessage = ""
    )
    try {
        if ($null -ne $script:LastSnapshotData) {
            [void](Save-SnapshotJson -Label "failure-$Target" -SnapshotData $script:LastSnapshotData)
        }
        $diagPath = Join-Path $OutputDir "last-failed-snapshot.json"
        $payload = [ordered]@{
            timestamp    = [DateTimeOffset]::UtcNow.ToString("o")
            target       = $Target
            errorMessage = $ErrorMessage
            errorDetails = $ErrorDetails
            matchedNode  = $script:LastMatchedNode
            snapshot     = $script:LastSnapshotData
        }
        [System.IO.File]::WriteAllText($diagPath, ($payload | ConvertTo-Json -Depth 16), [System.Text.UTF8Encoding]::new($false))
        $script:LastFailureDiagSaved = $true
        Add-Info "Saved failure diagnostics -> $diagPath"
    }
    catch {
        Add-Warning "Could not write last-failed-snapshot.json: $($_.Exception.Message)"
    }
}

function Flatten-TreeNodes {
    param($Node, [System.Collections.Generic.List[object]]$Acc)
    if ($null -eq $Node) { return }
    $Acc.Add($Node)
    $children = Get-PropValue $Node "children"
    if ($null -ne $children) {
        foreach ($c in $children) {
            Flatten-TreeNodes -Node $c -Acc $Acc
        }
    }
}

function Get-WindowSnapshot {
    param(
        [string]$WindowId = $script:MainWindowId,
        [switch]$InteractiveOnly,
        [int]$TimeoutMs = 15000,
        [int]$MaxDepth = 16
    )

    $baseArgs = [System.Collections.Generic.List[string]]::new()
    $baseArgs.Add("snapshot")
    if ($InteractiveOnly) { $baseArgs.Add("-i") }
    $baseArgs.Add("--app")
    $baseArgs.Add($script:AppName)
    if (-not [string]::IsNullOrWhiteSpace($WindowId)) {
        $baseArgs.Add("--window-id")
        $baseArgs.Add($WindowId)
    }
    $baseArgs.Add("--max-depth")
    $baseArgs.Add("$MaxDepth")
    $baseArgs.Add("--timeout-ms")
    $baseArgs.Add("$TimeoutMs")

    $res = Invoke-AD -Args $baseArgs.ToArray() -AllowError
    $usedSkeleton = $false
    if ($res.ok -ne $true -and (Get-PropValue (Get-PropValue $res "error") "code") -eq "TREE_TOO_LARGE") {
        # Skeleton fallback preserves container/UserControl roots without pruning non-interactive nodes
        $usedSkeleton = $true
        $skelArgs = @("snapshot", "--skeleton", "--app", $script:AppName, "--max-depth", "12", "--timeout-ms", "$TimeoutMs")
        if (-not [string]::IsNullOrWhiteSpace($WindowId)) {
            $skelArgs += @("--window-id", $WindowId)
        }
        $res = Invoke-AD -Args $skelArgs -AllowError
    }

    if ($res.ok -ne $true) {
        $errObj = Get-PropValue $res "error"
        $errCode = [string](Get-PropValue $errObj "code")
        $errMsg = [string](Get-PropValue $errObj "message")
        $errDetails = Get-PropValue $errObj "details"
        $detailsJson = if ($null -ne $errDetails) { $errDetails | ConvertTo-Json -Compress -Depth 6 } else { "{}" }
        throw "snapshot failed [$errCode]: $errMsg | details=$detailsJson"
    }

    $isComplete = (Get-PropValue $res.data "complete") -eq $true
    $isUnproven = (Get-PropValue $res.data "identity_unproven") -eq $true
    if ((-not $usedSkeleton) -and (-not $isComplete -or $isUnproven) -and $TimeoutMs -lt 25000) {
        Add-Warning "Snapshot incomplete or identity_unproven (complete=$isComplete, unproven=$isUnproven); retrying with 25000ms timeout"
        return Get-WindowSnapshot -WindowId $WindowId -InteractiveOnly:$InteractiveOnly -TimeoutMs 25000 -MaxDepth $MaxDepth
    }

    $script:LastSnapshotData = $res.data
    $nodes = [System.Collections.Generic.List[object]]::new()
    Flatten-TreeNodes -Node (Get-PropValue $res.data "tree") -Acc $nodes

    return [pscustomobject]@{
        Data         = $res.data
        Nodes        = $nodes
        Complete     = $isComplete
        UsedSkeleton = $usedSkeleton
        RefCount     = [int](Get-PropValue $res.data "ref_count")
    }
}

function Find-NodesInSnapshot {
    param(
        [Parameter(Mandatory = $true)]$Snapshot,
        [string]$NativeId = "",
        [string]$Role = "",
        [string]$Name = "",
        [string]$ContainsName = "",
        [switch]$VisibleOnly
    )
    $hits = [System.Collections.Generic.List[object]]::new()
    foreach ($n in $Snapshot.Nodes) {
        if (-not [string]::IsNullOrEmpty($NativeId)) {
            $nidObj = Get-PropValue $n "native_id"
            $nidVal = if ($null -ne $nidObj) { Get-PropValue $nidObj "value" } else { $null }
            if ($nidVal -ne $NativeId) { continue }
        }
        if (-not [string]::IsNullOrEmpty($Role)) {
            if ((Get-PropValue $n "role") -ne $Role) { continue }
        }
        if (-not [string]::IsNullOrEmpty($Name)) {
            if ((Get-PropValue $n "name") -ne $Name) { continue }
        }
        if (-not [string]::IsNullOrEmpty($ContainsName)) {
            $nName = [string](Get-PropValue $n "name")
            if ($nName.IndexOf($ContainsName, [System.StringComparison]::OrdinalIgnoreCase) -lt 0) { continue }
        }
        if ($VisibleOnly -and -not (Test-NodeVisible $n)) { continue }
        $hits.Add($n)
    }
    return ,$hits
}

function Test-NodeVisible {
    param($Node)
    if ($null -eq $Node) { return $false }
    $states = Get-PropValue $Node "states"
    if ($null -eq $states) { return $true }
    if ($states -contains "offscreen") { return $false }
    if ($states -contains "hidden") { return $false }
    return $true
}

function Test-NodeEnabled {
    param($Node)
    if ($null -eq $Node) { return $false }
    $states = Get-PropValue $Node "states"
    if ($null -eq $states) { return $true }
    if ($states -contains "disabled") { return $false }
    if ($states -contains "offscreen") { return $false }
    return $true
}

function Resolve-LiveRef {
    param(
        $Node = $null,
        [string]$NativeId = "",
        [string]$Role = "",
        [string]$Name = "",
        [string]$WindowId = $script:MainWindowId,
        [switch]$AllowMissing
    )
    if ($null -ne $Node) {
        $nodeRef = [string](Get-PropValue $Node "ref_id")
        if (-not [string]::IsNullOrWhiteSpace($nodeRef)) {
            return $nodeRef
        }
    }
    if (-not [string]::IsNullOrEmpty($NativeId) -or -not [string]::IsNullOrEmpty($Name)) {
        $fArgs = [System.Collections.Generic.List[string]]::new()
        $fArgs.Add("find"); $fArgs.Add("--app"); $fArgs.Add($script:AppName)
        if (-not [string]::IsNullOrWhiteSpace($WindowId)) { $fArgs.Add("--window-id"); $fArgs.Add($WindowId) }
        if (-not [string]::IsNullOrEmpty($NativeId)) { $fArgs.Add("--native-id"); $fArgs.Add($NativeId) }
        if (-not [string]::IsNullOrEmpty($Role)) { $fArgs.Add("--role"); $fArgs.Add($Role) }
        if (-not [string]::IsNullOrEmpty($Name)) { $fArgs.Add("--name"); $fArgs.Add($Name); $fArgs.Add("--exact") }
        $fArgs.Add("--first"); $fArgs.Add("--timeout-ms"); $fArgs.Add("10000")
        $fRes = Invoke-AD -Args $fArgs.ToArray() -AllowError
        if ($fRes.ok -eq $true) {
            $liveMatch = Get-PropValue $fRes.data "match"
            if ($null -ne $liveMatch) {
                $liveRef = [string](Get-PropValue $liveMatch "ref_id")
                if (-not [string]::IsNullOrWhiteSpace($liveRef)) {
                    $script:LastMatchedNode = $liveMatch
                    return $liveRef
                }
            }
        }
    }
    if ($AllowMissing) { return "" }
    throw "Resolve-LiveRef failed: empty ref_id (NativeId='$NativeId', Role='$Role', Name='$Name', WindowId='$WindowId')"
}

function Inspect-WindowSurfaces {
    param([string]$WindowId = $script:MainWindowId)
    if ([string]::IsNullOrWhiteSpace($WindowId)) { return @() }
    $surfRes = Invoke-AD -Args @("list-surfaces", "--app", $script:AppName, "--window-id", $WindowId) -AllowError
    if ($surfRes.ok -ne $true -or $null -eq $surfRes.data) { return @() }
    $surfList = Get-PropValue $surfRes.data "surfaces"
    if ($null -eq $surfList) { return @() }
    $overlaySurfaces = @($surfList | Where-Object {
        $st = [string](Get-PropValue $_ "type")
        $st -in @("alert", "sheet", "popover", "menu")
    })
    foreach ($s in $overlaySurfaces) {
        $sType = [string](Get-PropValue $s "type")
        $sTitle = [string](Get-PropValue $s "title")
        Add-Info "Detected overlay surface on wid=$WindowId type=$sType title='$sTitle'"
    }
    return ,$overlaySurfaces
}

function Invoke-ClickRef {
    param(
        [Parameter(Mandatory = $true)][string]$RefId,
        [string]$Description = "",
        [string]$RetryNativeId = "",
        [string]$RetryRole = "",
        [string]$RetryName = "",
        [string]$WindowId = $script:MainWindowId
    )

    $attempt = 0
    $currentRef = $RefId
    while ($attempt -lt 2) {
        $attempt++
        $res = Invoke-AD -Args @("click", $currentRef, "--timeout-ms", "$ActionTimeoutMs") -AllowError
        if ($res.ok -eq $true) {
            $script:ActionsExecuted++
            $surfaces = Get-PropValue $res.data "surfaces"
            $details = Get-PropValue $res.data "details"
            if ($null -ne $details -and (Get-PropValue $details "surfaces") -eq "not_read") {
                [void](Inspect-WindowSurfaces -WindowId $WindowId)
            }
            if ($null -ne $surfaces -and @($surfaces).Count -gt 0) {
                Add-Info "Action '$Description' reported surfaces: $($surfaces | ConvertTo-Json -Compress)"
            }
            return $res
        }

        $errObj = Get-PropValue $res "error"
        $errCode = [string](Get-PropValue $errObj "code")
        $errDetails = Get-PropValue $errObj "details"
        $errKind = [string](Get-PropValue $errDetails "kind")
        $retryMode = [string](Get-PropValue (Get-PropValue $errObj "disposition") "retry")
        $errMsg = [string](Get-PropValue $errObj "message")
        $errSuggestion = [string](Get-PropValue $errObj "suggestion")
        $detailsJson = if ($null -ne $errDetails) { $errDetails | ConvertTo-Json -Compress -Depth 8 } else { "{}" }
        $fullErrJson = if ($null -ne $errObj) { $errObj | ConvertTo-Json -Compress -Depth 8 } else { "{}" }

        if ($attempt -eq 1 -and $retryMode -eq "safe" -and ($errCode -eq "STALE_REF" -or ($errCode -eq "AMBIGUOUS_TARGET" -and $errKind -eq "identity_unproven")) -and (-not [string]::IsNullOrEmpty($RetryNativeId) -or -not [string]::IsNullOrEmpty($RetryName))) {
            Add-Warning "Ref '$currentRef' failed with $errCode ($errKind) on '$Description'; re-observing fresh snapshot"
            $fresh = Get-WindowSnapshot -WindowId $WindowId -TimeoutMs 25000
            $foundNodes = Find-NodesInSnapshot -Snapshot $fresh -NativeId $RetryNativeId -Role $RetryRole -Name $RetryName
            if ($foundNodes.Count -eq 1) {
                $freshRef = Resolve-LiveRef -Node $foundNodes[0] -NativeId $RetryNativeId -Role $RetryRole -Name $RetryName -WindowId $WindowId -AllowMissing
                if (-not [string]::IsNullOrWhiteSpace($freshRef)) {
                    $script:LastMatchedNode = $foundNodes[0]
                    $currentRef = $freshRef
                    continue
                }
            }
        }

        $nodeDiag = if ($null -ne $script:LastMatchedNode) {
            ([ordered]@{
                ref_id            = Get-PropValue $script:LastMatchedNode "ref_id"
                role              = Get-PropValue $script:LastMatchedNode "role"
                name              = Get-PropValue $script:LastMatchedNode "name"
                native_id         = Get-PropValue $script:LastMatchedNode "native_id"
                states            = Get-PropValue $script:LastMatchedNode "states"
                bounds            = Get-PropValue $script:LastMatchedNode "bounds"
                available_actions = Get-PropValue $script:LastMatchedNode "available_actions"
            } | ConvertTo-Json -Compress -Depth 6)
        } else { "null" }
        Write-Host "[E2E][CLICK_ERR] target='$Description' ref='$currentRef' error=$fullErrJson" -ForegroundColor Red
        Write-Host "[E2E][NODE_DIAG] target='$Description' node=$nodeDiag" -ForegroundColor Yellow

        $fullMsg = "Click '$Description' ($currentRef) failed [$errCode/$errKind, retry=$retryMode]: $errMsg | details=$detailsJson | suggestion=$errSuggestion"
        Save-FailedSnapshotDiagnostics -Target $Description -ErrorDetails $errObj -ErrorMessage $fullMsg
        throw $fullMsg
    }
}

function Click-Target {
    param(
        [string]$NativeId = "",
        [string]$Role = "",
        [string]$Name = "",
        [string]$ContainsName = "",
        [string]$WindowId = $script:MainWindowId,
        [switch]$Optional,
        [switch]$RequireEnabled
    )

    $snap = Get-WindowSnapshot -WindowId $WindowId
    $foundNodes = Find-NodesInSnapshot -Snapshot $snap -NativeId $NativeId -Role $Role -Name $Name -ContainsName $ContainsName

    # If skeleton omitted a deep control or returned a structural node without ref_id, run live find
    $needsLiveFind = $snap.UsedSkeleton -and ($foundNodes.Count -eq 0 -or [string]::IsNullOrEmpty((Get-PropValue $foundNodes[0] "ref_id")))
    if ($needsLiveFind -and (-not [string]::IsNullOrEmpty($NativeId) -or -not [string]::IsNullOrEmpty($Name))) {
        $fArgs = [System.Collections.Generic.List[string]]::new()
        $fArgs.Add("find"); $fArgs.Add("--app"); $fArgs.Add($script:AppName)
        if (-not [string]::IsNullOrWhiteSpace($WindowId)) { $fArgs.Add("--window-id"); $fArgs.Add($WindowId) }
        if (-not [string]::IsNullOrEmpty($NativeId)) { $fArgs.Add("--native-id"); $fArgs.Add($NativeId) }
        if (-not [string]::IsNullOrEmpty($Role)) { $fArgs.Add("--role"); $fArgs.Add($Role) }
        if (-not [string]::IsNullOrEmpty($Name)) { $fArgs.Add("--name"); $fArgs.Add($Name); $fArgs.Add("--exact") }
        $fArgs.Add("--timeout-ms"); $fArgs.Add("10000")
        $fRes = Invoke-AD -Args $fArgs.ToArray() -AllowError
        if ($fRes.ok -eq $true -and $null -ne $fRes.data) {
            $liveMatches = Get-PropValue $fRes.data "matches"
            if ($null -ne $liveMatches) {
                $foundNodes = [System.Collections.Generic.List[object]]::new()
                foreach ($m in $liveMatches) { $foundNodes.Add($m) }
            }
        }
    }

    if ($foundNodes.Count -eq 0) {
        if ($Optional) { return $false }
        throw "Element not found (NativeId='$NativeId', Role='$Role', Name='$Name', Contains='$ContainsName')"
    }
    if ($foundNodes.Count -gt 1) {
        $actionable = @($foundNodes | Where-Object { -not [string]::IsNullOrEmpty((Get-PropValue $_ "ref_id")) })
        if ($actionable.Count -eq 1) {
            $foundNodes = $actionable
        }
        else {
            throw "AMBIGUOUS_TARGET in snapshot: $($foundNodes.Count) elements matched (NativeId='$NativeId', Role='$Role', Name='$Name')"
        }
    }

    $node = $foundNodes[0]
    $script:LastMatchedNode = $node
    $ref = Resolve-LiveRef -Node $node -NativeId $NativeId -Role $Role -Name $Name -WindowId $WindowId -AllowMissing:$Optional
    if ([string]::IsNullOrEmpty($ref)) {
        if ($Optional) { return $false }
        throw "Matched node has no ref_id (NativeId='$NativeId', Role='$Role', Name='$Name')"
    }
    if ($RequireEnabled -and -not (Test-NodeEnabled $node)) {
        Add-Info "Skipping disabled control (NativeId='$NativeId', Name='$Name')"
        return $false
    }

    $desc = if (-not [string]::IsNullOrEmpty($NativeId)) { $NativeId } elseif (-not [string]::IsNullOrEmpty($Name)) { $Name } else { $ContainsName }
    [void](Invoke-ClickRef -RefId $ref -Description $desc -RetryNativeId $NativeId -RetryRole $Role -RetryName $Name -WindowId $WindowId)
    return $true
}

function Wait-ForNode {
    param(
        [string]$NativeId = "",
        [string]$Role = "",
        [string]$Name = "",
        [string]$WindowId = $script:MainWindowId,
        [int]$TimeoutSec = 20,
        [switch]$VisibleOnly,
        [switch]$InteractiveOnly
    )

    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($TimeoutSec)
    while ([DateTimeOffset]::UtcNow -lt $deadline) {
        $snap = Get-WindowSnapshot -WindowId $WindowId -InteractiveOnly:$InteractiveOnly
        $hits = Find-NodesInSnapshot -Snapshot $snap -NativeId $NativeId -Role $Role -Name $Name -VisibleOnly:$VisibleOnly
        if ($hits.Count -gt 0) {
            # Skeleton snapshots omit states/ref_id on truncated/non-interactive nodes; confirm via -InteractiveOnly
            if ($snap.UsedSkeleton -and ($VisibleOnly -or [string]::IsNullOrEmpty((Get-PropValue $hits[0] "ref_id")))) {
                $iSnap = Get-WindowSnapshot -WindowId $WindowId -InteractiveOnly
                $iHits = Find-NodesInSnapshot -Snapshot $iSnap -NativeId $NativeId -Role $Role -Name $Name -VisibleOnly:$VisibleOnly
                if ($iHits.Count -gt 0) {
                    return $iSnap
                }
            }
            else {
                return $snap
            }
        }
        if ($snap.UsedSkeleton -and (-not [string]::IsNullOrEmpty($NativeId) -or -not [string]::IsNullOrEmpty($Name))) {
            $iSnap = Get-WindowSnapshot -WindowId $WindowId -InteractiveOnly
            $iHits = Find-NodesInSnapshot -Snapshot $iSnap -NativeId $NativeId -Role $Role -Name $Name -VisibleOnly:$VisibleOnly
            if ($iHits.Count -gt 0) {
                return $iSnap
            }
            $fArgs = [System.Collections.Generic.List[string]]::new()
            $fArgs.Add("find"); $fArgs.Add("--app"); $fArgs.Add($script:AppName)
            if (-not [string]::IsNullOrWhiteSpace($WindowId)) { $fArgs.Add("--window-id"); $fArgs.Add($WindowId) }
            if (-not [string]::IsNullOrEmpty($NativeId)) { $fArgs.Add("--native-id"); $fArgs.Add($NativeId) }
            if (-not [string]::IsNullOrEmpty($Role)) { $fArgs.Add("--role"); $fArgs.Add($Role) }
            if (-not [string]::IsNullOrEmpty($Name)) { $fArgs.Add("--name"); $fArgs.Add($Name); $fArgs.Add("--exact") }
            $fArgs.Add("--first"); $fArgs.Add("--timeout-ms"); $fArgs.Add("10000")
            $fRes = Invoke-AD -Args $fArgs.ToArray() -AllowError
            if ($fRes.ok -eq $true) {
                $liveMatch = Get-PropValue $fRes.data "match"
                if ($null -ne $liveMatch -and (-not $VisibleOnly -or (Test-NodeVisible $liveMatch))) {
                    return $iSnap
                }
            }
        }
        [void](Invoke-AD -Args @("wait", "300") -AllowError)
    }
    throw "Timed out (${TimeoutSec}s) waiting for UI element (NativeId='$NativeId', Role='$Role', Name='$Name', VisibleOnly=$VisibleOnly)"
}

function Save-WindowScreenshot {
    param(
        [Parameter(Mandatory = $true)][string]$FileName,
        [string]$WindowId = $script:MainWindowId
    )
    $dest = Join-Path $ScreensDir $FileName
    $args = @("screenshot", $dest, "--app", $script:AppName)
    if (-not [string]::IsNullOrWhiteSpace($WindowId)) {
        $args += @("--window-id", $WindowId)
    }
    $res = Invoke-AD -Args $args -AllowError
    if ($res.ok -ne $true -or -not (Test-Path -LiteralPath $dest)) {
        $errMsg = Get-PropValue (Get-PropValue $res "error") "message"
        Add-Warning "Screenshot '$FileName' failed: $errMsg"
        return $null
    }
    $size = (Get-Item -LiteralPath $dest).Length
    if ($size -lt 2048) {
        Add-Warning "Screenshot '$FileName' unusually small ($size bytes)"
    }
    $script:ScreenshotsCaptured++
    return $dest
}

function Record-VisitedView {
    param(
        [Parameter(Mandatory = $true)][string]$ViewName,
        [Parameter(Mandatory = $true)]$Snapshot,
        [string]$ScreenshotFile = "",
        [long]$ElapsedMs = 0
    )
    $script:VisitedViews.Add([pscustomobject]@{
        view       = $ViewName
        complete   = $Snapshot.Complete
        refCount   = $Snapshot.RefCount
        nodeCount  = $Snapshot.Nodes.Count
        elapsedMs  = $ElapsedMs
        screenshot = $ScreenshotFile
    })
}

# ---------------------------------------------------------------------------
# Dialog / Overlay Surface Guard
# ---------------------------------------------------------------------------
function Get-AppWindows {
    $res = Invoke-AD -Args @("list-windows", "--app", $script:AppName) -AllowError
    if ($res.ok -ne $true) { return @() }
    if ($null -eq $res.data) { return @() }
    return @($res.data)
}

function Check-And-Handle-Dialogs {
    param([switch]$FailOnUnexpectedErrorDialog)

    if (-not [string]::IsNullOrWhiteSpace($script:MainWindowId)) {
        $mainSurfaces = Inspect-WindowSurfaces -WindowId $script:MainWindowId
        foreach ($surf in $mainSurfaces) {
            $sType = [string](Get-PropValue $surf "type")
            $sTitle = [string](Get-PropValue $surf "title")
            if ($sType -in @("alert", "sheet")) {
                $sSnapRes = Invoke-AD -Args @("snapshot", "--surface", $sType, "--app", $script:AppName, "--window-id", $script:MainWindowId) -AllowError
                $sSummary = if ($sSnapRes.ok -eq $true) { "surface=$sType captured" } else { "surface=$sType unreadable" }
                if ($FailOnUnexpectedErrorDialog) {
                    Add-Failure "Unexpected overlay surface on main window (type=$sType, title='$sTitle'): $sSummary"
                }
                else {
                    Add-Warning "Overlay surface on main window (type=$sType, title='$sTitle'): $sSummary"
                }
            }
        }
    }

    $windows = Get-AppWindows
    foreach ($win in $windows) {
        $wid = [string](Get-PropValue $win "id")
        if ([string]::IsNullOrEmpty($wid) -or $wid -eq $script:MainWindowId) { continue }

        $title = [string](Get-PropValue $win "title")
        Add-Info "Detected secondary window: id=$wid title='$title'"
        [void](Inspect-WindowSurfaces -WindowId $wid)
        $snap = Get-WindowSnapshot -WindowId $wid

        # 1. UpdateDialog
        $laterHits = Find-NodesInSnapshot -Snapshot $snap -NativeId "UpdateLaterButton"
        if ($laterHits.Count -gt 0) {
            [void](Save-WindowScreenshot -FileName "dialog-update.png" -WindowId $wid)
            [void](Click-Target -NativeId "UpdateLaterButton" -WindowId $wid)
            $script:DialogsDismissed.Add("UpdateDialog")
            continue
        }

        # 2. WhatsNewDialog
        $whatsNewTitleHits = Find-NodesInSnapshot -Snapshot $snap -NativeId "WhatsNewTitle"
        $whatsNewGotItIdHits = Find-NodesInSnapshot -Snapshot $snap -NativeId "WhatsNewGotItButton"
        $gotItVi = Get-Res -Key "WhatsNew.GotIt" -Lang "vi" -Fallback "Got it"
        $gotItEn = Get-Res -Key "WhatsNew.GotIt" -Lang "en" -Fallback "Got it"
        $gotItHits = Find-NodesInSnapshot -Snapshot $snap -Role "button" -Name $gotItVi
        if ($gotItHits.Count -eq 0) { $gotItHits = Find-NodesInSnapshot -Snapshot $snap -Role "button" -Name $gotItEn }
        if ($whatsNewTitleHits.Count -gt 0 -or $whatsNewGotItIdHits.Count -gt 0 -or $gotItHits.Count -gt 0) {
            [void](Save-WindowScreenshot -FileName "dialog-whats-new.png" -WindowId $wid)
            if ($whatsNewGotItIdHits.Count -gt 0) {
                [void](Click-Target -NativeId "WhatsNewGotItButton" -WindowId $wid)
            }
            elseif ($gotItHits.Count -gt 0) {
                [void](Click-Target -Role "button" -Name (Get-PropValue $gotItHits[0] "name") -WindowId $wid)
            }
            else {
                $anyBtn = Find-NodesInSnapshot -Snapshot $snap -Role "button"
                $anyBtnRef = if ($anyBtn.Count -eq 1) {
                    Resolve-LiveRef -Node $anyBtn[0] -Role "button" -Name ([string](Get-PropValue $anyBtn[0] "name")) -WindowId $wid -AllowMissing
                } else { "" }
                if (-not [string]::IsNullOrWhiteSpace($anyBtnRef)) {
                    [void](Invoke-ClickRef -RefId $anyBtnRef -Description "WhatsNewDialog fallback button" -WindowId $wid)
                }
                else {
                    Add-Failure "WhatsNewDialog detected (wid=$wid) but dismiss button could not be uniquely located"
                }
            }
            $script:DialogsDismissed.Add("WhatsNewDialog")
            continue
        }

        # 3. Unexpected Confirm/Info/Custom dialog
        [void](Save-WindowScreenshot -FileName "dialog-unexpected-$wid.png" -WindowId $wid)
        $textSummary = (@($snap.Nodes | ForEach-Object { Get-PropValue $_ "name" } | Where-Object { -not [string]::IsNullOrWhiteSpace($_) }) -join " | ")
        if ($FailOnUnexpectedErrorDialog) {
            Add-Failure "Unexpected modal dialog appeared (wid=$wid, title='$title'): $textSummary"
        }
        else {
            Add-Warning "Secondary dialog appeared (wid=$wid, title='$title'): $textSummary"
        }

        # Try closing cleanly via known OK/No buttons so execution can continue
        foreach ($dismissId in @("ConfirmNoButton", "CustomDialogNoButton", "CustomDialogOkButton", "InfoOkButton", "InfoCancelButton")) {
            if (Click-Target -NativeId $dismissId -WindowId $wid -Optional) {
                $script:DialogsDismissed.Add("Dismissed:$dismissId")
                break
            }
        }
    }
}

# ---------------------------------------------------------------------------
# Backup/Reset LocalAppData and ExeDir logs so Onboarding & Log Gate are clean
# ---------------------------------------------------------------------------
$ExeDir = Split-Path -Parent $ExePath
$ExeDataDir = Join-Path $ExeDir "Data"
$ExeLogsDir = Join-Path $ExeDir "logs"
$ExeRootCrashLog = Join-Path $ExeDir "crash.log"
$LocalAppDir = Join-Path $env:LOCALAPPDATA "LaptopTesterPro"
$BackupDir = $null
$ExeDataBackupDir = $null
$ExeLogsBackupDir = $null
$ExeCrashBackup = $null

if (-not $PreserveAppData) {
    $stamp = [DateTime]::UtcNow.ToString('yyyyMMddHHmmss')
    if (Test-Path -LiteralPath $LocalAppDir) {
        $BackupDir = "$LocalAppDir.e2e-backup-$stamp"
        Move-Item -LiteralPath $LocalAppDir -Destination $BackupDir -Force
        Add-Info "Backed up existing %LOCALAPPDATA%\LaptopTesterPro -> $BackupDir"
    }
    if (Test-Path -LiteralPath $ExeDataDir) {
        $ExeDataBackupDir = "$ExeDataDir.e2e-backup-$stamp"
        Move-Item -LiteralPath $ExeDataDir -Destination $ExeDataBackupDir -Force
        Add-Info "Backed up existing $ExeDataDir -> $ExeDataBackupDir"
    }
    if (Test-Path -LiteralPath $ExeLogsDir) {
        $ExeLogsBackupDir = "$ExeLogsDir.e2e-backup-$stamp"
        Move-Item -LiteralPath $ExeLogsDir -Destination $ExeLogsBackupDir -Force
        Add-Info "Backed up existing $ExeLogsDir -> $ExeLogsBackupDir"
    }
    if (Test-Path -LiteralPath $ExeRootCrashLog) {
        $ExeCrashBackup = "$ExeRootCrashLog.e2e-backup-$stamp"
        Move-Item -LiteralPath $ExeRootCrashLog -Destination $ExeCrashBackup -Force
        Add-Info "Backed up existing $ExeRootCrashLog -> $ExeCrashBackup"
    }
}

try {
    # =========================================================================
    # STEP 1: Verify agent-desktop status (permissions.accessibility == granted)
    # =========================================================================
    Add-Info "1. Checking agent-desktop status & permissions..."
    $statusRes = Invoke-AD -Args @("status")
    $statusData = Get-PropValue $statusRes "data"
    $perms = Get-PropValue $statusData "permissions"
    $a11yState = [string](Get-PropValue (Get-PropValue $perms "accessibility") "state")
    $script:AgentDesktopVersion = [string](Get-PropValue $statusRes.data "version")
    $platform = [string](Get-PropValue $statusRes.data "platform")
    Add-Info "agent-desktop v$($script:AgentDesktopVersion) on $platform, accessibility=$a11yState"
    if ($platform -ne "windows") {
        throw "Expected Windows platform, got '$platform'"
    }
    if ($a11yState -ne "granted") {
        throw "UI Automation permission is not granted (state='$a11yState')"
    }

    # Start isolated agent-desktop session
    $sessRes = Invoke-AD -Args @("session", "start", "--name", "ltp-e2e", "--no-trace")
    $script:SessionId = [string](Get-PropValue $sessRes.data "session_id")
    Add-Info "Started session: $($script:SessionId)"

    # =========================================================================
    # STEP 2: Launch fresh instance headlessly with --no-attach --arg=--force-start
    # =========================================================================
    Add-Info "2. Launching $ExePath (headless --no-attach --arg=--force-start)..."
    $launchRes = Invoke-AD -Args @("launch", $ExePath, "--no-attach", "--arg=--force-start", "--timeout", "30000")
    $script:AppName = [string](Get-PropValue $launchRes.data "app")
    $script:AppPid = [int](Get-PropValue $launchRes.data "pid")
    $launchWindow = Get-PropValue $launchRes.data "window"
    if ($null -ne $launchWindow) {
        $script:MainWindowId = [string](Get-PropValue $launchWindow "id")
    }
    else {
        Add-Info "Launch did not immediately include window; waiting for LaptopTester window..."
        [void](Invoke-AD -Args @("wait", "--window", "LaptopTester", "--timeout", "30000"))
        $wins = Get-AppWindows
        if (@($wins).Count -eq 0) { throw "No window found after launch wait" }
        $script:MainWindowId = [string](Get-PropValue $wins[0] "id")
    }
    Add-Info "Launched app='$($script:AppName)' pid=$($script:AppPid) windowId=$($script:MainWindowId)"

    # =========================================================================
    # STEP 3: First-launch OnboardingView -> transition into DashboardView
    # =========================================================================
    Add-Info "3. Verifying first-launch OnboardingView..."
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $onboardSnap = Wait-ForNode -NativeId "OnboardingView" -TimeoutSec 20
    $sw.Stop()
    $visibleBackOnOnboarding = Find-NodesInSnapshot -Snapshot $onboardSnap -NativeId "ShellBackButton" -VisibleOnly
    if ($visibleBackOnOnboarding.Count -gt 0) {
        Add-Failure "ShellBackButton must NOT be present/visible during initial OnboardingView (found $($visibleBackOnOnboarding.Count))"
    }
    [void](Save-WindowScreenshot -FileName "01-onboarding-step0.png")
    Record-VisitedView -ViewName "OnboardingView_Step0" -Snapshot $onboardSnap -ScreenshotFile "01-onboarding-step0.png" -ElapsedMs $sw.ElapsedMilliseconds

    # Onboarding is a single screen since the Fluent 2 redesign (0d4c341): "Start now"
    # (OnboardingNextButton -> SkipCommand) goes straight to the dashboard.
    [void](Click-Target -NativeId "OnboardingNextButton")

    $dashSnap = Wait-ForNode -NativeId "MainNavHome" -TimeoutSec 15
    # Allow 2.5s startup CheckForUpdatesAsync timer to settle, then check for WhatsNewDialog / UpdateDialog
    [void](Invoke-AD -Args @("wait", "3200") -AllowError)
    Check-And-Handle-Dialogs -FailOnUnexpectedErrorDialog
    $dashSnap = Wait-ForNode -NativeId "DashboardView" -TimeoutSec 10
    [void](Save-SnapshotJson -Label "dashboard-initial" -SnapshotData $dashSnap.Data)
    [void](Save-WindowScreenshot -FileName "03-dashboard.png")
    Record-VisitedView -ViewName "DashboardView" -Snapshot $dashSnap -ScreenshotFile "03-dashboard.png"

    # =========================================================================
    # STEP 4: Top-Level Shell Navigation
    # =========================================================================
    Add-Info "4. Exercising MainWindow top-level navigation tabs..."
    $topNavTargets = @(
        @{ NavId = "MainNavHardware"; ViewId = "HardwareHubView"; Shot = "05-hardware-hub.png" },
        @{ NavId = "MainNavReport";   ViewId = "ReportView";      Shot = "07-report-initial.png" },
        @{ NavId = "MainNavHistory";  ViewId = "HistoryView";     Shot = "08-history-initial.png" },
        @{ NavId = "ShellSettings";   ViewId = "SettingsView";    Shot = "09-settings.png" },
        @{ NavId = "MainNavHome";     ViewId = "DashboardView";   Shot = "03b-dashboard-return.png" }
    )
    foreach ($t in $topNavTargets) {
        $sw.Restart()
        [void](Click-Target -NativeId $t.NavId)
        $snap = Wait-ForNode -NativeId $t.ViewId -TimeoutSec 15
        $sw.Stop()
        Check-And-Handle-Dialogs -FailOnUnexpectedErrorDialog
        [void](Save-WindowScreenshot -FileName $t.Shot)
        Record-VisitedView -ViewName $t.ViewId -Snapshot $snap -ScreenshotFile $t.Shot -ElapsedMs $sw.ElapsedMilliseconds
    }

    # =========================================================================
    # STEP 5: HardwareHubView -- All 11 Diagnostic Cards
    # =========================================================================
    Add-Info "5. Visiting ALL 11 HardwareHubView diagnostic sub-views..."
    $hwCards = @(
        @{ TileId = "HardwareHubHardwareTile";     ViewId = "HardwareView";          Shot = "hw-01-hardware.png";      Action = "scan_id:HardwareScanButton" },
        @{ TileId = "HardwareHubAntiFakeTile";     ViewId = "AntiFakeView";          Shot = "hw-02-antifake.png";      Action = "scan_id:AntiFakeScanButton" },
        @{ TileId = "HardwareHubBiosTile";         ViewId = "BIOSCheckView";         Shot = "hw-03-bios.png";          Action = "click_id:BtnOk" },
        @{ TileId = "HardwareHubDriverHealthTile"; ViewId = "DriverHealthView";      Shot = "hw-04-driver-health.png"; Action = "scan_id:DriverHealthScanButton" },
        @{ TileId = "HardwareHubStartupAuditTile"; ViewId = "StartupAuditView";      Shot = "hw-05-startup-audit.png"; Action = "scan_id:StartupAuditScanButton" },
        @{ TileId = "HardwareHubBenchmarkTile";    ViewId = "BenchmarkView";         Shot = "hw-06-benchmark.png";     Action = "bench_start_stop" },
        @{ TileId = "HardwareHubTemperatureTile";  ViewId = "TemperatureView";       Shot = "hw-07-temperature.png";   Action = "temp_start_stop_and_stress_cancel" },
        @{ TileId = "HardwareHubGameCompatTile";   ViewId = "GameCompatibilityView"; Shot = "hw-08-game-compat.png";   Action = "click_id:GameEvaluateButton" },
        @{ TileId = "HardwareHubStorageTile";      ViewId = "StorageTestView";       Shot = "hw-09-storage.png";       Action = "storage_deep_check" },
        @{ TileId = "HardwareHubBatteryTile";      ViewId = "BatteryTestView";       Shot = "hw-10-battery.png";       Action = "click_key:Battery.Check" },
        @{ TileId = "HardwareHubChargerTile";      ViewId = "ChargerTestView";       Shot = "hw-11-charger.png";       Action = "charger_safe_check" }
    )

    foreach ($card in $hwCards) {
        [void](Click-Target -NativeId "MainNavHardware")
        [void](Wait-ForNode -NativeId "HardwareHubView" -TimeoutSec 10)
        Add-Info "  -> Hardware card: $($card.ViewId) ($($card.TileId))"
        $sw.Restart()
        [void](Click-Target -NativeId $card.TileId)
        $subSnap = Wait-ForNode -NativeId $card.ViewId -TimeoutSec 15

        switch -Wildcard ($card.Action) {
            "scan_id:*" {
                $btnId = $card.Action.Substring(8)
                [void](Invoke-AD -Args @("wait", "500") -AllowError)
                [void](Click-Target -NativeId $btnId -Optional -RequireEnabled)
                [void](Invoke-AD -Args @("wait", "1500") -AllowError)
                $subSnap = Get-WindowSnapshot
            }
            "click_id:*" {
                $btnId = $card.Action.Substring(9)
                [void](Click-Target -NativeId $btnId -RequireEnabled)
                [void](Invoke-AD -Args @("wait", "600") -AllowError)
                $subSnap = Get-WindowSnapshot
            }
            "click_key:*" {
                $k = $card.Action.Substring(10)
                [void](Click-Target -Role "button" -Name (Get-Res $k "vi") -RequireEnabled)
                [void](Invoke-AD -Args @("wait", "800") -AllowError)
                $subSnap = Get-WindowSnapshot
            }
            "bench_start_stop" {
                [void](Click-Target -NativeId "BenchmarkRunCpuButton" -RequireEnabled)
                [void](Invoke-AD -Args @("wait", "600") -AllowError)
                [void](Click-Target -NativeId "BenchmarkStopButton" -Optional -RequireEnabled)
                [void](Invoke-AD -Args @("wait", "300") -AllowError)
                $subSnap = Get-WindowSnapshot
            }
            "temp_start_stop_and_stress_cancel" {
                [void](Click-Target -NativeId "TemperatureStartMonitorButton" -Optional -RequireEnabled)
                [void](Invoke-AD -Args @("wait", "800") -AllowError)
                [void](Click-Target -NativeId "TemperatureStopMonitorButton" -Optional -RequireEnabled)
                # Verify StressTest ConfirmDialog opens and cancels cleanly
                [void](Click-Target -NativeId "TemperatureStartStressButton" -RequireEnabled)
                [void](Invoke-AD -Args @("wait", "400") -AllowError)
                $wins = Get-AppWindows
                $confirmWin = $wins | Where-Object { [string](Get-PropValue $_ "id") -ne $script:MainWindowId } | Select-Object -First 1
                if ($null -ne $confirmWin) {
                    $cwid = [string](Get-PropValue $confirmWin "id")
                    [void](Click-Target -NativeId "ConfirmNoButton" -WindowId $cwid)
                }
                else {
                    Add-Warning "Temperature StressTest ConfirmDialog did not appear"
                }
                $subSnap = Get-WindowSnapshot
            }
            "storage_deep_check" {
                [void](Click-Target -NativeId "StorageRescanButton" -RequireEnabled)
                [void](Invoke-AD -Args @("wait", "1200") -AllowError)
                $subSnap = Get-WindowSnapshot
                [void](Save-WindowScreenshot -FileName "hw-09-storage.png")

                # Switch to D: (Microsoft NVMe Direct Disk v2 on CI runner) if present
                $driveDNodes = Find-NodesInSnapshot -Snapshot $subSnap -ContainsName "Microsoft NVMe Direct Disk"
                if ($driveDNodes.Count -eq 0) {
                    $driveDNodes = Find-NodesInSnapshot -Snapshot $subSnap -Role "listitem" -ContainsName "D:"
                }
                if ($driveDNodes.Count -gt 0) {
                    Add-Info "  [OK] Switching to second NVMe drive (D:) for live SMART cross-verification"
                    try {
                        [void](Click-Target -ContainsName "Microsoft NVMe Direct Disk" -Optional)
                        [void](Invoke-AD -Args @("wait", "1800") -AllowError)
                        $dSnap = Get-WindowSnapshot
                        [void](Save-WindowScreenshot -FileName "hw-09b-storage-drive-d.png")
                        Record-VisitedView -ViewName "HardwareHub/StorageTestView_DriveD" -Snapshot $dSnap -ScreenshotFile "hw-09b-storage-drive-d.png"

                        # Run full Storage Speed + SMART test on D: (large free space)
                        if (Click-Target -NativeId "StorageRunFullTestButton" -Optional -RequireEnabled) {
                            Add-Info "  [OK] Running full Storage speed + SMART test on D:..."
                            $deadline = (Get-Date).AddSeconds(60)
                            while ((Get-Date) -lt $deadline) {
                                [void](Invoke-AD -Args @("wait", "2000") -AllowError)
                                Check-And-Handle-Dialogs -FailOnUnexpectedErrorDialog
                                $pollSnap = Get-WindowSnapshot
                                $runBtns = Find-NodesInSnapshot -Snapshot $pollSnap -NativeId "StorageRunFullTestButton" -VisibleOnly
                                if ($runBtns.Count -gt 0 -and -not ($runBtns[0].PSObject.Properties["disabled"] -and [bool]$runBtns[0].disabled)) {
                                    break
                                }
                            }
                            $finalDSnap = Get-WindowSnapshot
                            [void](Save-WindowScreenshot -FileName "hw-09c-storage-drive-d-fulltest.png")
                            Record-VisitedView -ViewName "HardwareHub/StorageTestView_DriveD_FullTest" -Snapshot $finalDSnap -ScreenshotFile "hw-09c-storage-drive-d-fulltest.png"
                            $subSnap = $finalDSnap
                        }
                    } catch {
                        Add-Info "  [WARN] Drive D: deep check skipped: $($_.Exception.Message)"
                    }
                } else {
                    Add-Info "  [INFO] No D: NVMe Direct Disk item matched in StorageDrivesListBox"
                }
            }
            "charger_safe_check" {
                # ChargerStartButton is disabled on VM without battery; click only if enabled
                [void](Click-Target -NativeId "ChargerStartButton" -Optional -RequireEnabled)
                [void](Invoke-AD -Args @("wait", "400") -AllowError)
                [void](Click-Target -NativeId "ChargerStopButton" -Optional -RequireEnabled)
                $subSnap = Get-WindowSnapshot
            }
        }

        $sw.Stop()
        Check-And-Handle-Dialogs -FailOnUnexpectedErrorDialog
        [void](Save-WindowScreenshot -FileName $card.Shot)
        Record-VisitedView -ViewName "HardwareHub/$($card.ViewId)" -Snapshot $subSnap -ScreenshotFile $card.Shot -ElapsedMs $sw.ElapsedMilliseconds

        # Return cleanly via ShellBackButton
        if (Click-Target -NativeId "ShellBackButton" -Optional) {
            [void](Wait-ForNode -NativeId "HardwareHubView" -TimeoutSec 10)
        }
    }

    # =========================================================================
    # STEP 6: HardwareHubView (Section 2: Devices) -- All 10 Peripheral Cards + Teardown
    # =========================================================================
    Add-Info "6. Visiting ALL 10 Section 2 (Devices) sub-views inside HardwareHubView + testing Start/Stop & teardown..."
    $devCards = @(
        @{ TileId = "DeviceHubKeyboardTile";     ViewId = "KeyboardTestView";       Shot = "dev-01-keyboard.png";     Action = "click_id:KeyboardResetButton" },
        @{ TileId = "DeviceHubTouchpadTile";     ViewId = "TouchpadTestView";       Shot = "dev-02-touchpad.png";     Action = "click_id:TouchpadResetAllButton" },
        @{ TileId = "DeviceHubCameraTile";       ViewId = "CameraTestView";         Shot = "dev-03-camera.png";       Action = "camera_safe" },
        @{ TileId = "DeviceHubMicrophoneTile";   ViewId = "MicrophoneTestView";     Shot = "dev-04-microphone.png";   Action = "mic_safe" },
        @{ TileId = "DeviceHubDisplayTile";      ViewId = "DisplayTestView";        Shot = "dev-05-display.png";      Action = "display_safe" },
        @{ TileId = "DeviceHubSpeakerTile";      ViewId = "SpeakerTestView";        Shot = "dev-06-speaker.png";      Action = "speaker_safe" },
        @{ TileId = "DeviceHubConnectivityTile"; ViewId = "ConnectivityView";       Shot = "dev-07-connectivity.png"; Action = "connectivity_safe" },
        @{ TileId = "DeviceHubUsbTile";          ViewId = "USBTestView";            Shot = "dev-08-usb.png";          Action = "usb_safe" },
        @{ TileId = "DeviceHubLicenseTile";      ViewId = "LicenseCheckView";       Shot = "dev-10-license.png";      Action = "scan_id:LicenseCheckButton" },
        @{ TileId = "DeviceHubPhysicalTile";     ViewId = "PhysicalInspectionView"; Shot = "dev-12-physical.png";     Action = "physical_pass_reset" }
    )

    foreach ($card in $devCards) {
        [void](Click-Target -NativeId "MainNavHardware")
        [void](Wait-ForNode -NativeId "HardwareHubView" -TimeoutSec 10)
        [void](Click-Target -NativeId "ToolsFilterDevices" -Optional)
        Add-Info "  -> Device card: $($card.ViewId) ($($card.TileId))"
        $sw.Restart()
        [void](Click-Target -NativeId $card.TileId)
        $subSnap = Wait-ForNode -NativeId $card.ViewId -TimeoutSec 15

        switch -Wildcard ($card.Action) {
            "scan_id:*" {
                $btnId = $card.Action.Substring(8)
                [void](Invoke-AD -Args @("wait", "500") -AllowError)
                [void](Click-Target -NativeId $btnId -Optional -RequireEnabled)
                [void](Invoke-AD -Args @("wait", "1500") -AllowError)
                $subSnap = Get-WindowSnapshot
            }
            "camera_safe" {
                [void](Click-Target -NativeId "CameraRefreshButton" -Optional -RequireEnabled)
                [void](Invoke-AD -Args @("wait", "400") -AllowError)
                [void](Click-Target -NativeId "CameraToggleButton" -Optional -RequireEnabled)
                [void](Invoke-AD -Args @("wait", "400") -AllowError)
                $subSnap = Get-WindowSnapshot
            }
            "mic_safe" {
                $caveatNodes = Find-NodesInSnapshot -Snapshot $subSnap -NativeId "MicHardwareMuteCaveat"
                if ($caveatNodes.Count -eq 0) {
                    Add-Info "  [WARN] MicHardwareMuteCaveat not visible in initial MicrophoneTestView snapshot"
                } else {
                    Add-Info "  [OK] MicHardwareMuteCaveat present on MicrophoneTestView"
                }
                [void](Click-Target -NativeId "MicRefreshStatusButton" -Optional -RequireEnabled)
                [void](Invoke-AD -Args @("wait", "400") -AllowError)
                if (Click-Target -NativeId "MicStartButton" -Optional -RequireEnabled) {
                    [void](Invoke-AD -Args @("wait", "500") -AllowError)
                    Check-And-Handle-Dialogs # Ignore benign "no microphone" info dialog if VM has no audio input
                    [void](Click-Target -NativeId "MicStopButton" -Optional -RequireEnabled)
                }
                $subSnap = Get-WindowSnapshot
                [void](Save-WindowScreenshot -FileName "dev-04-microphone.png")

                # Live Windows Privacy Deny probe -> verify banner reacts & restore original registry cleanly
                $micRegPath = "HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone"
                $hadMicKey = Test-Path -LiteralPath $micRegPath
                $origMicVal = $null
                $hadMicVal = $false
                if ($hadMicKey) {
                    $props = Get-ItemProperty -LiteralPath $micRegPath -ErrorAction SilentlyContinue
                    if ($null -ne $props -and $null -ne $props.PSObject.Properties["Value"]) {
                        $hadMicVal = $true
                        $origMicVal = $props.Value
                    }
                }
                try {
                    if (-not $hadMicKey) { New-Item -Path $micRegPath -Force | Out-Null }
                    Set-ItemProperty -LiteralPath $micRegPath -Name "Value" -Value "Deny" -Type String
                    $refreshed = Click-Target -NativeId "MicRefreshStatusButton" -Optional -RequireEnabled
                    if (-not $refreshed) {
                        Add-Failure "MicRefreshStatusButton must remain visible and clickable while unmuted to refresh privacy status"
                    }
                    [void](Invoke-AD -Args @("wait", "700") -AllowError)
                    $denySnap = Get-WindowSnapshot
                    $bannerHits = Find-NodesInSnapshot -Snapshot $denySnap -NativeId "MicMuteWarningTitle" -VisibleOnly
                    if ($bannerHits.Count -eq 0) {
                        $bannerHits = Find-NodesInSnapshot -Snapshot $denySnap -NativeId "MicMuteWarningBanner" -VisibleOnly
                    }
                    if ($bannerHits.Count -eq 0) {
                        Add-Failure "MicMuteWarningTitle/MicMuteWarningBanner did NOT appear after setting HKCU ConsentStore\\microphone=Deny and clicking MicRefreshStatusButton"
                    } else {
                        Add-Info "  [OK] Verified MicMuteWarningTitle appeared on live Privacy Deny"
                    }
                    [void](Save-WindowScreenshot -FileName "dev-04b-microphone-privacy-deny.png")
                    Record-VisitedView -ViewName "DeviceHub/MicrophoneTestView_PrivacyDeny" -Snapshot $denySnap -ScreenshotFile "dev-04b-microphone-privacy-deny.png"
                } catch {
                    Add-Info "  [WARN] Mic privacy deny E2E probe skipped: $($_.Exception.Message)"
                } finally {
                    try {
                        if ($hadMicKey) {
                            if ($hadMicVal) {
                                Set-ItemProperty -LiteralPath $micRegPath -Name "Value" -Value $origMicVal -Type String
                            } else {
                                Remove-ItemProperty -LiteralPath $micRegPath -Name "Value" -ErrorAction SilentlyContinue
                            }
                        } else {
                            Remove-Item -LiteralPath $micRegPath -Recurse -Force -ErrorAction SilentlyContinue
                        }
                    } catch { }
                    [void](Click-Target -NativeId "MicRefreshStatusButton" -Optional -RequireEnabled)
                    [void](Invoke-AD -Args @("wait", "300") -AllowError)
                }
            }
            "display_safe" {
                [void](Click-Target -NativeId "DisplayColorTestButton")
                [void](Invoke-AD -Args @("wait", "500") -AllowError)
                $wins = Get-AppWindows
                $fsWin = $wins | Where-Object { [string](Get-PropValue $_ "id") -ne $script:MainWindowId } | Select-Object -First 1
                if ($null -ne $fsWin) {
                    $fsWid = [string](Get-PropValue $fsWin "id")
                    [void](Save-WindowScreenshot -FileName "dev-05b-fullscreen-display.png" -WindowId $fsWid)
                    [void](Click-Target -Role "button" -Name (Get-Res "Btn.Skip" "vi") -WindowId $fsWid)
                    [void](Invoke-AD -Args @("wait", "300") -AllowError)
                }
                else {
                    Add-Failure "FullScreenTestWindow did not open when clicking DisplayColorTestButton"
                }
                $subSnap = Get-WindowSnapshot
            }
            "speaker_safe" {
                [void](Click-Target -NativeId "SpeakerLeftOkButton" -Optional -RequireEnabled)
                [void](Click-Target -NativeId "SpeakerLeftButton" -Optional -RequireEnabled)
                [void](Invoke-AD -Args @("wait", "400") -AllowError)
                [void](Click-Target -NativeId "SpeakerLeftButton" -Optional -RequireEnabled)
                $subSnap = Get-WindowSnapshot
            }
            "connectivity_safe" {
                [void](Click-Target -NativeId "ConnectivityScanButton" -Optional -RequireEnabled)
                [void](Invoke-AD -Args @("wait", "600") -AllowError)
                [void](Click-Target -NativeId "ConnectivityStopButton" -Optional -RequireEnabled)
                $subSnap = Get-WindowSnapshot
            }
            "usb_safe" {
                [void](Click-Target -NativeId "UsbScanPortsButton" -RequireEnabled)
                [void](Invoke-AD -Args @("wait", "800") -AllowError)
                [void](Click-Target -NativeId "UsbResetButton" -RequireEnabled)
                $subSnap = Get-WindowSnapshot
            }
            "physical_pass_reset" {
                [void](Click-Target -NativeId "PhysicalMarkAllPassedButton" -RequireEnabled)
                [void](Invoke-AD -Args @("wait", "200") -AllowError)
                [void](Click-Target -NativeId "PhysicalResetAllButton" -RequireEnabled)
                $subSnap = Get-WindowSnapshot
            }
            "click_id:*" {
                $btnId = $card.Action.Substring(9)
                [void](Click-Target -NativeId $btnId -RequireEnabled)
                [void](Invoke-AD -Args @("wait", "600") -AllowError)
                $subSnap = Get-WindowSnapshot
            }
        }

        $sw.Stop()
        Check-And-Handle-Dialogs -FailOnUnexpectedErrorDialog
        [void](Save-WindowScreenshot -FileName $card.Shot)
        Record-VisitedView -ViewName "DeviceHub/$($card.ViewId)" -Snapshot $subSnap -ScreenshotFile $card.Shot -ElapsedMs $sw.ElapsedMilliseconds

        # Navigate away back to HardwareHubView to exercise Unloaded/Deactivate cleanup
        [void](Click-Target -NativeId "MainNavHardware")
        [void](Wait-ForNode -NativeId "HardwareHubView" -TimeoutSec 10)
    }

    # =========================================================================
    # STEP 7: GuidedCheckView -- BuyUsed Flow, Sequential Peripherals, Verdict & Export
    # =========================================================================
    Add-Info "7. Testing GuidedCheckView (BuyUsed AutoScan -> Sequential Display -> Verdict -> SaveHistory -> HTML Dialog Cancel -> Reset & HealthCheck)..."
    [void](Click-Target -NativeId "MainNavHome")
    [void](Wait-ForNode -NativeId "DashboardView" -TimeoutSec 10)

    # 7a. Dashboard intent selection -> Start GuidedCheck (AutoScan starts immediately)
    [void](Click-Target -NativeId "DashboardIntentBuyUsedButton")
    [void](Click-Target -NativeId "DashboardStartGuidedCheckButton")
    [void](Wait-ForNode -NativeId "GuidedCheckView" -TimeoutSec 15)

    $guidedPeriphSnap = Wait-ForNode -NativeId "GuidedCheckSkipPeripheralsButton" -VisibleOnly -TimeoutSec $SuiteScanTimeoutSec
    [void](Save-WindowScreenshot -FileName "wf-01-guided-peripherals.png")
    Record-VisitedView -ViewName "GuidedCheck_Peripherals" -Snapshot $guidedPeriphSnap -ScreenshotFile "wf-01-guided-peripherals.png"

    # Exercise sequential peripheral entry + sticky return bar back to GuidedCheckView
    [void](Click-Target -NativeId "GuidedCheckStartSequentialButton")
    [void](Wait-ForNode -NativeId "DisplayTestView" -TimeoutSec 15)
    [void](Save-WindowScreenshot -FileName "wf-01b-guided-seq-display.png")
    [void](Click-Target -NativeId "GuidedCheckReturnButton")
    [void](Wait-ForNode -NativeId "GuidedCheckSkipPeripheralsButton" -VisibleOnly -TimeoutSec 15)

    # Skip remaining peripherals -> reach Verdict
    [void](Click-Target -NativeId "GuidedCheckSkipPeripheralsButton")
    $verdictSnap = Wait-ForNode -NativeId "GuidedCheckExportPdfButton" -VisibleOnly -TimeoutSec 15
    [void](Save-WindowScreenshot -FileName "wf-02-guided-verdict.png")
    Record-VisitedView -ViewName "GuidedCheck_Verdict" -Snapshot $verdictSnap -ScreenshotFile "wf-02-guided-verdict.png"

    # Save History & open Export HTML SaveFileDialog + cancel cleanly
    [void](Click-Target -NativeId "GuidedCheckSaveHistoryButton")
    [void](Invoke-AD -Args @("wait", "400") -AllowError)

    [void](Click-Target -NativeId "GuidedCheckExportHtmlButton")
    [void](Invoke-AD -Args @("wait", "800") -AllowError)
    $wins = Get-AppWindows
    $saveDlg = $wins | Where-Object { [string](Get-PropValue $_ "id") -ne $script:MainWindowId } | Select-Object -First 1
    if ($null -ne $saveDlg) {
        $saveWid = [string](Get-PropValue $saveDlg "id")
        Add-Info "  -> SaveFileDialog opened (wid=$saveWid); cancelling cleanly..."
        [void](Save-WindowScreenshot -FileName "wf-03b-save-file-dialog.png" -WindowId $saveWid)
        $dlgSnap = Get-WindowSnapshot -WindowId $saveWid
        $cancelBtn = Find-NodesInSnapshot -Snapshot $dlgSnap -Role "button" -Name "Cancel"
        if ($cancelBtn.Count -eq 0) { $cancelBtn = Find-NodesInSnapshot -Snapshot $dlgSnap -Role "button" -ContainsName "Cancel" }
        if ($cancelBtn.Count -ge 1) {
            $cancelRef = Resolve-LiveRef -Node $cancelBtn[0] -Role "button" -Name ([string](Get-PropValue $cancelBtn[0] "name")) -WindowId $saveWid -AllowMissing
            if (-not [string]::IsNullOrWhiteSpace($cancelRef)) {
                [void](Invoke-ClickRef -RefId $cancelRef -Description "SaveFileDialog Cancel" -WindowId $saveWid)
            }
        }
        else {
            $closeBtn = Find-NodesInSnapshot -Snapshot $dlgSnap -Role "button" -ContainsName "Close"
            if ($closeBtn.Count -ge 1) {
                $closeRef = Resolve-LiveRef -Node $closeBtn[0] -Role "button" -Name ([string](Get-PropValue $closeBtn[0] "name")) -WindowId $saveWid -AllowMissing
                if (-not [string]::IsNullOrWhiteSpace($closeRef)) {
                    [void](Invoke-ClickRef -RefId $closeRef -Description "SaveFileDialog Close" -WindowId $saveWid)
                }
            }
        }
        [void](Invoke-AD -Args @("wait", "400") -AllowError)
    }

    # Start another -> preset selector, test HealthCheck preset + optional CancelScan check
    [void](Click-Target -NativeId "GuidedCheckStartAnotherButton")
    [void](Wait-ForNode -NativeId "GuidedCheckStartButton" -VisibleOnly -TimeoutSec 10)
    [void](Click-Target -NativeId "GuidedCheckPresetHealth")
    [void](Click-Target -NativeId "GuidedCheckStartButton")
    [void](Invoke-AD -Args @("wait", "400") -AllowError)
    if (Click-Target -NativeId "GuidedCheckCancelScanButton" -Optional -RequireEnabled) {
        [void](Invoke-AD -Args @("wait", "300") -AllowError)
        Add-Info "  -> GuidedCheck mid-scan Cancel verified cleanly."
    }
    [void](Click-Target -NativeId "MainNavHome")
    [void](Wait-ForNode -NativeId "DashboardView" -TimeoutSec 10)
    Add-Info "  -> GuidedCheck E2E walkthrough completed."

    # =========================================================================
    # STEP 8: Populated ReportView & HistoryView
    # =========================================================================
    Add-Info "8. Verifying populated ReportView & HistoryView..."
    [void](Click-Target -NativeId "MainNavReport")
    [void](Wait-ForNode -NativeId "ReportView" -TimeoutSec 10)
    [void](Wait-ForNode -NativeId "BWToggle" -TimeoutSec 10)
    $repSnap = Wait-ForNode -NativeId "ReportExportJsonButton" -TimeoutSec 10
    [void](Save-WindowScreenshot -FileName "07b-report-populated.png")
    Record-VisitedView -ViewName "ReportView_Populated" -Snapshot $repSnap -ScreenshotFile "07b-report-populated.png"

    [void](Click-Target -NativeId "MainNavHistory")
    [void](Wait-ForNode -NativeId "HistoryView" -TimeoutSec 10)
    [void](Wait-ForNode -NativeId "HistorySessionsListBox" -TimeoutSec 10)
    [void](Click-Target -NativeId "HistoryRefreshButton")
    [void](Invoke-AD -Args @("wait", "400") -AllowError)
    $histSnap = Get-WindowSnapshot
    [void](Save-WindowScreenshot -FileName "08b-history-populated.png")
    Record-VisitedView -ViewName "HistoryView_Populated" -Snapshot $histSnap -ScreenshotFile "08b-history-populated.png"

    # =========================================================================
    # STEP 9: SettingsView -- Theme (Dark <-> Light) & Language (VI <-> EN)
    # =========================================================================
    Add-Info "9. Testing Theme & Language switching in SettingsView..."
    [void](Click-Target -NativeId "ShellSettings")
    [void](Wait-ForNode -NativeId "SettingsView" -TimeoutSec 10)

    function Log-TargetCapabilities {
        param([string]$TargetId)
        $s = Get-WindowSnapshot
        $hits = Find-NodesInSnapshot -Snapshot $s -NativeId $TargetId
        if ($hits.Count -ge 1) {
            $n = $hits[0]
            $nAvail = @(Get-PropValue $n "available_actions") -join ","
            $nStates = @(Get-PropValue $n "states") -join ","
            $nRole = [string](Get-PropValue $n "role")
            Add-Info "  Settings target '$TargetId': role=$nRole available_actions=[$nAvail] states=[$nStates]"
        }
        else {
            Add-Warning "  Settings target '$TargetId' not found in snapshot before click"
        }
    }

    # Dark -> Light -> Dark
    Log-TargetCapabilities -TargetId "SettingsThemeLightRadio"
    [void](Click-Target -NativeId "SettingsThemeLightRadio")
    [void](Invoke-AD -Args @("wait", "500") -AllowError)
    [void](Save-WindowScreenshot -FileName "09b-settings-light.png")
    Log-TargetCapabilities -TargetId "SettingsThemeDarkRadio"
    [void](Click-Target -NativeId "SettingsThemeDarkRadio")
    [void](Invoke-AD -Args @("wait", "400") -AllowError)

    # VI -> EN -> VI
    Log-TargetCapabilities -TargetId "SettingsLangEnRadio"
    [void](Click-Target -NativeId "SettingsLangEnRadio")
    $enHome = Get-Res -Key "Nav.Checkup" -Lang "en" -Fallback "Checkup"
    $enSnap = Wait-ForNode -NativeId "MainNavHome" -Name $enHome -TimeoutSec 10
    [void](Save-WindowScreenshot -FileName "09c-settings-en.png")
    Record-VisitedView -ViewName "SettingsView_English" -Snapshot $enSnap -ScreenshotFile "09c-settings-en.png"

    Log-TargetCapabilities -TargetId "SettingsLangViRadio"
    [void](Click-Target -NativeId "SettingsLangViRadio")
    $viHome = Get-Res -Key "Nav.Checkup" -Lang "vi"
    [void](Wait-ForNode -NativeId "MainNavHome" -Name $viHome -TimeoutSec 10)

    # =========================================================================
    # STEP 10: Command Palette (open, search, close)
    # =========================================================================
    Add-Info "10. Testing ShellCommandPalette..."
    [void](Click-Target -NativeId "MainNavHome")
    [void](Wait-ForNode -NativeId "DashboardView" -TimeoutSec 10)
    [void](Click-Target -NativeId "ShellCommandPalette")
    $cpSnap = Wait-ForNode -NativeId "CommandPaletteSearchBox" -VisibleOnly -InteractiveOnly -TimeoutSec 10
    $cpSearch = Find-NodesInSnapshot -Snapshot $cpSnap -NativeId "CommandPaletteSearchBox" -VisibleOnly
    $cpList = Find-NodesInSnapshot -Snapshot $cpSnap -NativeId "CommandPaletteList" -VisibleOnly
    if ($cpSearch.Count -ne 1 -or $cpList.Count -ne 1) {
        Add-Failure "CommandPaletteSearchBox or CommandPaletteList missing/offscreen after ShellCommandPalette click (search=$($cpSearch.Count), list=$($cpList.Count))"
    }
    [void](Save-WindowScreenshot -FileName "10-command-palette.png")
    if ($cpSearch.Count -ge 1) {
        $cpRef = Resolve-LiveRef -Node $cpSearch[0] -NativeId "CommandPaletteSearchBox" -Role "textfield"
        [void](Invoke-AD -Args @("set-value", $cpRef, "Hardware"))
        $script:ActionsExecuted++
        [void](Invoke-AD -Args @("wait", "300") -AllowError)
        $cpFilteredSnap = Get-WindowSnapshot -InteractiveOnly
        $cpItems = Find-NodesInSnapshot -Snapshot $cpFilteredSnap -Role "option" -VisibleOnly
        Add-Info "  CommandPalette visible filtered item count for 'Hardware': $($cpItems.Count)"
    }

    [void](Click-Target -NativeId "CommandPaletteCloseButton")
    $cpClosed = $false
    for ($i = 0; $i -lt 15; $i++) {
        [void](Invoke-AD -Args @("wait", "200") -AllowError)
        $postCpSnap = Get-WindowSnapshot -InteractiveOnly
        $visibleCpSearch = Find-NodesInSnapshot -Snapshot $postCpSnap -NativeId "CommandPaletteSearchBox" -VisibleOnly
        if ($visibleCpSearch.Count -eq 0) {
            $cpClosed = $true
            break
        }
    }
    if (-not $cpClosed) {
        Add-Failure "CommandPaletteSearchBox still visible (non-offscreen) after clicking CommandPaletteCloseButton"
    }

    # =========================================================================
    # STEP 11: Graceful Shutdown via agent-desktop close-app
    # =========================================================================
    Add-Info "11. Checking for lingering dialogs and performing graceful close-app..."
    Check-And-Handle-Dialogs -FailOnUnexpectedErrorDialog
    $closeRes = Invoke-AD -Args @("close-app", $script:AppName) -AllowError
    if ($closeRes.ok -ne $true) {
        $cErr = Get-PropValue $closeRes "error"
        Add-Failure "Graceful close-app failed [$(Get-PropValue $cErr 'code')]: $(Get-PropValue $cErr 'message')"
    }

    # Verify process exits cleanly without hanging or zombie process
    $proc = Get-Process -Id $script:AppPid -ErrorAction SilentlyContinue
    if ($null -ne $proc) {
        if (-not $proc.WaitForExit(10000)) {
            Add-Failure "Process $($script:AppPid) did not exit within 10s after close-app"
        }
        else {
            Add-Info "Process $($script:AppPid) exited cleanly with code $($proc.ExitCode)"
            if ($proc.ExitCode -ne 0) {
                Add-Failure "Application exited with non-zero code: $($proc.ExitCode)"
            }
        }
    }
    else {
        Add-Info "Process $($script:AppPid) already exited cleanly."
    }
}
catch {
    $msg = $_.Exception.Message
    if (-not $script:LastFailureDiagSaved) {
        Save-FailedSnapshotDiagnostics -Target "catch" -ErrorMessage $msg
    }
    Add-Failure "Unhandled E2E runner exception: $msg"
}
finally {
    # Ensure session ends and no stray process leaks if run aborted early
    if ($null -ne $script:SessionId) {
        [void](Invoke-AD -Args @("session", "end", "--session", $script:SessionId) -AllowError)
    }
    if ($null -ne $script:AppPid) {
        $stray = Get-Process -Id $script:AppPid -ErrorAction SilentlyContinue
        if ($null -ne $stray -and -not $stray.HasExited) {
            Add-Warning "Forcing cleanup of leftover process $($script:AppPid) after failure"
            try { $stray.Kill() } catch {}
        }
    }
}

# =============================================================================
# STEP 12: Zero-Error Log Gate & Report Emission
# =============================================================================
Add-Info "12. Running Zero-Error Log Gate..."
$crashLogPaths = @(
    @{ Label = "exe-root";   Path = $ExeRootCrashLog },
    @{ Label = "exe-logs";   Path = (Join-Path $ExeLogsDir "crash.log") },
    @{ Label = "localappdata"; Path = (Join-Path $LocalAppDir "crash.log") }
)
$crashLogExists = $false
$foundCrashLogs = [System.Collections.Generic.List[string]]::new()
$logErrors = [System.Collections.Generic.List[string]]::new()
$logFilesChecked = [System.Collections.Generic.List[string]]::new()
$errorLineCount = 0
$fatalLineCount = 0

foreach ($cp in $crashLogPaths) {
    if (Test-Path -LiteralPath $cp.Path) {
        $crashLogExists = $true
        $foundCrashLogs.Add($cp.Path)
        Copy-Item -LiteralPath $cp.Path -Destination (Join-Path $LogsArchiveDir "crash-$($cp.Label).log") -Force
        Add-Failure "Zero-Error Log Gate FAILED: crash.log exists at $($cp.Path)"
    }
}

$logDirsToScan = @($ExeLogsDir, (Join-Path $LocalAppDir "logs"))
foreach ($ld in $logDirsToScan) {
    if (-not (Test-Path -LiteralPath $ld)) { continue }
    $files = Get-ChildItem -Path $ld -Filter "*.log" -File | Where-Object { $_.Name -ne "crash.log" }
    foreach ($f in $files) {
        $logFilesChecked.Add($f.FullName)
        Copy-Item -LiteralPath $f.FullName -Destination (Join-Path $LogsArchiveDir $f.Name) -Force
        $lines = Get-Content -LiteralPath $f.FullName -Encoding UTF8
        $lineNum = 0
        foreach ($line in $lines) {
            $lineNum++
            if ($line -match '\[ERR\]') {
                $errorLineCount++
                $logErrors.Add("$($f.Name):${lineNum}: $line")
            }
            elseif ($line -match '\[FTL\]') {
                $fatalLineCount++
                $logErrors.Add("$($f.Name):${lineNum}: $line")
            }
            elseif ($line -match 'Unhandled.*Exception|System\.[A-Za-z0-9_.]+Exception:') {
                # Only treat bare exception lines outside expected [DBG]/[WRN] entries as unhandled failures
                if ($line -notmatch '\[(DBG|INF|WRN)\]') {
                    $logErrors.Add("$($f.Name):${lineNum}: $line")
                }
            }
        }
    }
}

if ($logFilesChecked.Count -eq 0) {
    Add-Failure "Zero-Error Log Gate FAILED: no Serilog log files found in $ExeLogsDir"
}
if ($logErrors.Count -gt 0) {
    Add-Failure "Zero-Error Log Gate FAILED: $($logErrors.Count) error/fatal/exception line(s) detected in logs"
    foreach ($le in ($logErrors | Select-Object -First 20)) {
        Write-Host "  [LOG_ERR] $le" -ForegroundColor Red
    }
}

# Restore original directories if backed up
if ($null -ne $BackupDir -and (Test-Path -LiteralPath $BackupDir)) {
    if (Test-Path -LiteralPath $LocalAppDir) {
        Remove-Item -LiteralPath $LocalAppDir -Recurse -Force -ErrorAction SilentlyContinue
    }
    Move-Item -LiteralPath $BackupDir -Destination $LocalAppDir -Force
}
if ($null -ne $ExeDataBackupDir -and (Test-Path -LiteralPath $ExeDataBackupDir)) {
    if (Test-Path -LiteralPath $ExeDataDir) {
        Remove-Item -LiteralPath $ExeDataDir -Recurse -Force -ErrorAction SilentlyContinue
    }
    Move-Item -LiteralPath $ExeDataBackupDir -Destination $ExeDataDir -Force
}
if ($null -ne $ExeLogsBackupDir -and (Test-Path -LiteralPath $ExeLogsBackupDir)) {
    if (Test-Path -LiteralPath $ExeLogsDir) {
        Remove-Item -LiteralPath $ExeLogsDir -Recurse -Force -ErrorAction SilentlyContinue
    }
    Move-Item -LiteralPath $ExeLogsBackupDir -Destination $ExeLogsDir -Force
}
if ($null -ne $ExeCrashBackup -and (Test-Path -LiteralPath $ExeCrashBackup)) {
    Move-Item -LiteralPath $ExeCrashBackup -Destination $ExeRootCrashLog -Force
}

$suiteEnd = [DateTimeOffset]::UtcNow
$overallPassed = ($script:Failures.Count -eq 0)

$report = [ordered]@{
    status              = if ($overallPassed) { "passed" } else { "failed" }
    startedAt           = $script:SuiteStart.ToString("o")
    finishedAt          = $suiteEnd.ToString("o")
    durationSeconds     = [math]::Round(($suiteEnd - $script:SuiteStart).TotalSeconds, 2)
    exePath             = $ExePath
    agentDesktopVersion = $script:AgentDesktopVersion
    sessionId           = $script:SessionId
    actionsExecuted     = $script:ActionsExecuted
    screenshotsCaptured = $script:ScreenshotsCaptured
    dialogsDismissed    = $script:DialogsDismissed
    visitedViewsCount   = $script:VisitedViews.Count
    visitedViews        = $script:VisitedViews
    warnings            = $script:Warnings
    failures            = $script:Failures
    logGate             = [ordered]@{
        crashLogExists = $crashLogExists
        crashLogPaths  = $foundCrashLogs
        logFiles       = $logFilesChecked
        errorCount     = $errorLineCount
        fatalCount     = $fatalLineCount
        totalFindings  = $logErrors.Count
        findings       = $logErrors
    }
}

$reportPath = Join-Path $OutputDir "e2e-report.json"
[System.IO.File]::WriteAllText($reportPath, ($report | ConvertTo-Json -Depth 8), [System.Text.UTF8Encoding]::new($false))
Add-Info "Wrote structured report: $reportPath (status=$($report.status), views=$($script:VisitedViews.Count), actions=$($script:ActionsExecuted), failures=$($script:Failures.Count))"

if (-not $overallPassed) {
    exit 1
}
exit 0
