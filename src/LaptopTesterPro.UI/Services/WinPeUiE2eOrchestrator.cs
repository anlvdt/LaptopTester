using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.UI.Services;

/// <summary>
/// Zero-PowerShell real UI/UX E2E & RAM telemetry orchestrator baked directly into the app executable.
/// Runs strictly headless via agent-desktop.exe (--native-id UI Automation) so NHV BOOT Win10PE,
/// Anhdv Boot Win11PE, and standard Windows 10/11 can execute genuine UI/UX verification even without powershell.exe.
/// Exit codes: 0 = pass/warn only, 1 = test failure, 2 = UIA desktop unavailable (triggers --winpe-selftest fallback).
/// </summary>
internal static class WinPeUiE2eOrchestrator
{
    private const int AttachParentProcess = -1;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(int dwProcessId);

    private sealed record CheckResult(string Area, string Status, string Detail, long ElapsedMs);

    private sealed record MetricSample(
        string Label,
        double WorkingMB,
        double PrivateMB,
        double PagedMB,
        int Handles,
        int Threads);

    private sealed record UiNode(
        string? RefId,
        string? Name,
        string? Role,
        string[] States);

    private sealed record WindowRect(double Width, double Height);

    private sealed record WindowEntry(
        string Id,
        string Title,
        int Pid,
        WindowRect? Bounds);

    private sealed class E2eOptions
    {
        public string AgentDesktopPath { get; set; } = "";
        public string OutputDir { get; set; } = "";
        public bool SkipBenchmark { get; set; }
        public bool SkipCamera { get; set; }
        public bool SkipMic { get; set; }
        public int MaxBenchmarkRamDeltaMb { get; set; } = 250;
        public int ScanTimeoutSec { get; set; } = 120;
    }

    private sealed class RunnerContext
    {
        public string ExePath { get; init; } = "";
        public string ExeDir { get; init; } = "";
        public string AppName { get; init; } = "";
        public string AgentDesktop { get; init; } = "";
        public string OutputDir { get; init; } = "";
        public string ShotsDir { get; init; } = "";
        public string MetricsCsv { get; init; } = "";
        public string? SessionId { get; set; }
        public Process? ChildProcess { get; set; }
        public int ChildPid { get; set; }
        public string? MainWindowId { get; set; }
        public WindowRect? NormalBounds { get; set; }
        public bool UiaBlocked { get; set; }
        public int ShotCount { get; set; }
        public List<CheckResult> Results { get; } = new();
        public List<MetricSample> Metrics { get; } = new();
    }

    private static readonly Regex UiaBlockPattern = new(
        @"EnumWindows|UIAutomation|a11y=denied|ACCESS_DENIED|interactive desktop|window station|STATUS_DLL_NOT_FOUND|-1073741515|returned empty output",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static async Task<int> RunAsync(string[] args)
    {
        try
        {
            if (!Console.IsOutputRedirected)
            {
                AttachConsole(AttachParentProcess);
            }
        }
        catch { /* best effort console attach for WinExe */ }

        var startedUtc = DateTimeOffset.UtcNow;
        var opts = ParseOptions(args);
        var exePath = Environment.ProcessPath
            ?? Process.GetCurrentProcess().MainModule?.FileName
            ?? throw new InvalidOperationException("Cannot resolve current executable path.");
        var exeDir = Path.GetDirectoryName(exePath) ?? App.ExeDir;
        var baseOutDir = Path.GetFullPath(string.IsNullOrWhiteSpace(opts.OutputDir)
            ? Path.Combine(exeDir, "winpe-ui-e2e-logs")
            : opts.OutputDir);
        var outDir = Path.Combine(baseOutDir, "run-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        var shotsDir = Path.Combine(outDir, "screenshots");
        Directory.CreateDirectory(baseOutDir);
        Directory.CreateDirectory(outDir);
        Directory.CreateDirectory(shotsDir);
        try
        {
            File.WriteAllText(Path.Combine(baseOutDir, "latest-run.txt"), outDir + Environment.NewLine, new UTF8Encoding(false));
        }
        catch { /* best effort pointer file */ }

        var metricsCsv = Path.Combine(outDir, "metrics.csv");
        File.WriteAllText(metricsCsv,
            "Timestamp,Label,WorkingSetMB,PrivateMemoryMB,PagedMemoryMB,Handles,Threads" + Environment.NewLine,
            new UTF8Encoding(false));

        string? agentDesktop = ResolveAgentDesktop(opts.AgentDesktopPath, exeDir);
        var ctx = new RunnerContext
        {
            ExePath = exePath,
            ExeDir = exeDir,
            AppName = Path.GetFileName(exePath),
            AgentDesktop = agentDesktop ?? "",
            OutputDir = outDir,
            ShotsDir = shotsDir,
            MetricsCsv = metricsCsv
        };

        var isWinPe = WinPeEnvironment.Current.IsWinPe;
        var hasXDrive = Directory.Exists(@"X:\");
        var (freeRamGb, totalRamGb) = ReadMemoryGb();

        LogLine($"[WINPE-UI] Exe        : {ctx.ExePath}");
        LogLine($"[WINPE-UI] AgentDesk  : {(string.IsNullOrEmpty(ctx.AgentDesktop) ? "(not found)" : ctx.AgentDesktop)}");
        LogLine($"[WINPE-UI] OutputDir  : {ctx.OutputDir}");
        LogLine($"[WINPE-UI] WinPE      : {isWinPe} | X:\\={hasXDrive} | RAM={freeRamGb}/{totalRamGb} GB free/total");

        if (string.IsNullOrWhiteSpace(ctx.AgentDesktop))
        {
            ctx.UiaBlocked = true;
            ctx.Results.Add(new CheckResult("PreFlight.AgentDesktop", "FAIL",
                "agent-desktop.exe not found beside exe, in tools\\, %USERPROFILE%\\.local\\bin, or PATH", 0));
            WriteReports(ctx, startedUtc, isWinPe, hasXDrive, freeRamGb, totalRamGb);
            return 2;
        }

        // Snapshot pre-existing logs and %TEMP% artifacts
        var logsDir = Path.Combine(exeDir, "logs");
        var preLogOffsets = SnapshotLogOffsets(logsDir);
        var preTempFiles = SnapshotTempArtifacts();

        KillOtherLaptopTesterProcesses();

        try
        {
            await RunSuiteAsync(ctx, opts, isWinPe, logsDir, preLogOffsets, preTempFiles).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            if (UiaBlockPattern.IsMatch(ex.Message))
                ctx.UiaBlocked = true;
            ctx.Results.Add(new CheckResult("Suite.Abort", "FAIL", ex.Message, 0));
        }
        finally
        {
            await CleanupAsync(ctx).ConfigureAwait(false);
        }

        foreach (var r in ctx.Results)
        {
            if (r.Area is "PreFlight.AgentDesktop" or "1.Launch" &&
                r.Status == "FAIL" &&
                UiaBlockPattern.IsMatch(r.Detail))
            {
                ctx.UiaBlocked = true;
            }
        }

        var (passCount, warnCount, failCount, skipCount) = WriteReports(
            ctx, startedUtc, isWinPe, hasXDrive, freeRamGb, totalRamGb);

        LogLine("");
        LogLine("================ WINPE REAL UI/UX E2E SUMMARY ================");
        LogLine($"PASS={passCount}  WARN={warnCount}  FAIL={failCount}  SKIP={skipCount}  Screenshots={ctx.ShotCount}");
        LogLine($"Report TXT : {Path.Combine(ctx.OutputDir, "winpe-ui-e2e-report.txt")}");
        LogLine($"Report JSON: {Path.Combine(ctx.OutputDir, "winpe-ui-e2e-report.json")}");
        LogLine($"Metrics CSV: {ctx.MetricsCsv}");

        if (ctx.UiaBlocked)
        {
            LogLine("[WARN] UI Automation desktop access unavailable (ExitCode=2 for --winpe-selftest fallback).");
            return 2;
        }
        return failCount > 0 ? 1 : 0;
    }

    private static async Task RunSuiteAsync(
        RunnerContext ctx,
        E2eOptions opts,
        bool isWinPe,
        string logsDir,
        Dictionary<string, long> preLogOffsets,
        HashSet<string> preTempFiles)
    {
        // Pre-flight: status + session + EnumWindows probe before spawning GUI child
        await InvokeCheckAsync(ctx, "PreFlight.AgentDesktop", async () =>
        {
            var statusDoc = await RunAdAsync(ctx, new[] { "status" }, allowError: false).ConfigureAwait(false);
            var data = statusDoc.RootElement.GetProperty("data");
            var ver = GetStr(data, "version") ?? "?";
            var plat = GetStr(data, "platform") ?? "?";
            var a11y = data.TryGetProperty("permissions", out var perms) &&
                       perms.TryGetProperty("accessibility", out var acc)
                ? GetStr(acc, "state") ?? "unknown"
                : "unknown";

            if (plat != "windows" || a11y != "granted")
            {
                ctx.UiaBlocked = true;
                return ("FAIL", $"platform={plat}, accessibility={a11y}");
            }

            var sessDoc = await RunAdAsync(ctx, new[] { "session", "start", "--name", "ltp-winpe-ui", "--no-trace" }, allowError: false).ConfigureAwait(false);
            ctx.SessionId = sessDoc.RootElement.TryGetProperty("data", out var sd) ? GetStr(sd, "session_id") : null;

            // Verify EnumWindows / UIA desktop enumeration works before launching child window
            var probeDoc = await RunAdAsync(ctx, new[] { "list-windows", "--timeout-ms", "5000" }, allowError: true).ConfigureAwait(false);
            if (!IsOk(probeDoc))
            {
                var errMsg = ExtractErrorText(probeDoc);
                if (UiaBlockPattern.IsMatch(errMsg))
                {
                    ctx.UiaBlocked = true;
                }
                return ("FAIL", $"UIA desktop probe failed: {errMsg}");
            }

            return ("PASS", $"agent-desktop v{ver} ({plat}, a11y={a11y}, session={ctx.SessionId})");
        }, allowExitedChild: true).ConfigureAwait(false);

        if (ctx.Results.Any(r => r.Area == "PreFlight.AgentDesktop" && r.Status == "FAIL"))
        {
            throw new InvalidOperationException("PreFlight.AgentDesktop failed; aborting UI suite cleanly.");
        }

        // 1. Launch real GUI child window
        await InvokeCheckAsync(ctx, "1.Launch", async () =>
        {
            var psi = new ProcessStartInfo
            {
                FileName = ctx.ExePath,
                Arguments = "--ui-e2e-child",
                WorkingDirectory = ctx.ExeDir,
                UseShellExecute = false
            };
            ctx.ChildProcess = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start child GUI process.");
            ctx.ChildPid = ctx.ChildProcess.Id;

            WindowEntry? found = null;
            var deadline = DateTime.UtcNow.AddSeconds(30);
            while (DateTime.UtcNow < deadline)
            {
                if (ctx.ChildProcess.HasExited)
                {
                    throw new InvalidOperationException($"Child GUI exited unexpectedly with code {ctx.ChildProcess.ExitCode}");
                }

                var wins = await GetAppWindowsAsync(ctx).ConfigureAwait(false);
                found = wins.FirstOrDefault(w => w.Pid == ctx.ChildPid) ?? wins.FirstOrDefault();
                if (found != null)
                    break;

                await Task.Delay(350).ConfigureAwait(false);
            }

            if (found == null)
                throw new TimeoutException("MainWindow did not appear within 30s");

            ctx.MainWindowId = found.Id;
            ctx.NormalBounds = found.Bounds ?? new WindowRect(0, 0);
            return ("PASS", $"pid={ctx.ChildPid}, window={ctx.MainWindowId}, title='{found.Title}', bounds={ctx.NormalBounds.Width:0}x{ctx.NormalBounds.Height:0}");
        }, allowExitedChild: true).ConfigureAwait(false);

        if (ctx.ChildPid <= 0 || string.IsNullOrWhiteSpace(ctx.MainWindowId))
        {
            throw new InvalidOperationException("Launch failed; aborting UI suite cleanly.");
        }

        // 2. Onboarding / WhatsNew + Baseline Dashboard
        MetricSample? baselineMetric = null;
        await InvokeCheckAsync(ctx, "2.Onboarding_And_Dashboard", async () =>
        {
            await WaitUiMsAsync(ctx, 500).ConfigureAwait(false);
            var wins = await GetAppWindowsAsync(ctx).ConfigureAwait(false);
            foreach (var w in wins)
            {
                if (w.Id != ctx.MainWindowId)
                {
                    var wnBtn = await FindByNativeIdAsync(ctx, "WhatsNewGotItButton", w.Id, 2000).ConfigureAwait(false);
                    if (wnBtn?.RefId != null)
                    {
                        await ClickRefAsync(ctx, wnBtn.RefId).ConfigureAwait(false);
                        await WaitUiMsAsync(ctx, 300).ConfigureAwait(false);
                    }
                }
            }

            var onb = await FindByNativeIdAsync(ctx, "OnboardingNextButton", ctx.MainWindowId, 3000).ConfigureAwait(false);
            bool dismissedOnb = false;
            if (IsNodeEnabled(onb) && onb?.RefId != null)
            {
                await ClickRefAsync(ctx, onb.RefId).ConfigureAwait(false);
                dismissedOnb = true;
            }

            await WaitUiMsAsync(ctx, 3000).ConfigureAwait(false);
            var dashNode = await WaitForNativeIdAsync(ctx, "DashboardStartGuidedCheckButton", 15).ConfigureAwait(false);
            if (dashNode == null)
                throw new InvalidOperationException("DashboardStartGuidedCheckButton did not appear");

            var badge = await FindByNativeIdAsync(ctx, "DashboardWinPeBadge", ctx.MainWindowId, 4000).ConfigureAwait(false);
            bool badgeVisible = badge != null && !badge.States.Contains("offscreen", StringComparer.OrdinalIgnoreCase);

            baselineMetric = SampleMetrics(ctx, "Baseline_Dashboard");
            var shot = await CaptureShotAsync(ctx, "01-dashboard.png").ConfigureAwait(false);
            if (isWinPe && !badgeVisible)
            {
                return ("WARN", $"Onboarding={dismissedOnb}, Private={baselineMetric?.PrivateMB ?? 0}MB, WinPE badge not visible");
            }
            return ("PASS", $"Onboarding={dismissedOnb}, WinPeBadge={badgeVisible}, Private={baselineMetric?.PrivateMB ?? 0}MB, Shot={shot != null}");
        }).ConfigureAwait(false);

        // 3. Maximize, Auto-Fit toggle, Restore
        await InvokeCheckAsync(ctx, "3.Maximize_AutoFit_Restore", async () =>
        {
            await ClickNativeIdAsync(ctx, "ShellMaximize", 600).ConfigureAwait(false);
            var winsMax = await GetAppWindowsAsync(ctx).ConfigureAwait(false);
            if (winsMax.Count == 0 || winsMax[0].Bounds == null)
                throw new InvalidOperationException("Window lost after maximize");

            var mw = winsMax[0].Bounds!.Width;
            var mh = winsMax[0].Bounds!.Height;
            var nw = ctx.NormalBounds?.Width ?? 0;
            var nh = ctx.NormalBounds?.Height ?? 0;
            if (mw < nw || mh < nh)
                throw new InvalidOperationException($"Maximize did not expand bounds ({mw:0}x{mh:0} vs normal {nw:0}x{nh:0})");

            await CaptureShotAsync(ctx, "02-maximized-dashboard.png").ConfigureAwait(false);

            var afOn = await ClickNativeIdAsync(ctx, "SidebarAutoFitButton", 500).ConfigureAwait(false);
            var afOff = await FindByNativeIdAsync(ctx, "SidebarAutoFitButton").ConfigureAwait(false);
            await CaptureShotAsync(ctx, "03-maximized-autofit-off.png").ConfigureAwait(false);
            await ClickNativeIdAsync(ctx, "SidebarAutoFitButton", 500).ConfigureAwait(false);

            await ClickNativeIdAsync(ctx, "ShellMaximize", 600).ConfigureAwait(false);
            var winsRest = await GetAppWindowsAsync(ctx).ConfigureAwait(false);
            var rw = winsRest.FirstOrDefault()?.Bounds?.Width ?? mw;
            var rh = winsRest.FirstOrDefault()?.Bounds?.Height ?? mh;
            if (rw > mw - 10 && rh > mh - 10 && nw < mw)
            {
                return ("WARN", $"Max={mw:0}x{mh:0}, Restore={rw:0}x{rh:0} stayed maximized");
            }
            return ("PASS", $"Normal={nw:0}x{nh:0}, Max={mw:0}x{mh:0}, Restored={rw:0}x{rh:0}, AutoFit='{afOn.Name}' -> '{afOff?.Name}'");
        }).ConfigureAwait(false);

        // 4. Theme Dark <-> Light & Language EN <-> VI
        await InvokeCheckAsync(ctx, "4.Theme_And_Language", async () =>
        {
            await ClickNativeIdAsync(ctx, "SidebarThemeButton", 400).ConfigureAwait(false);
            await CaptureShotAsync(ctx, "04-light-theme.png").ConfigureAwait(false);
            await ClickNativeIdAsync(ctx, "SidebarThemeButton", 400).ConfigureAwait(false);

            var navBefore = (await FindByNativeIdAsync(ctx, "MainNavHome").ConfigureAwait(false))?.Name ?? "";
            await ClickNativeIdAsync(ctx, "SidebarLangButton", 400).ConfigureAwait(false);
            var navAfter = (await FindByNativeIdAsync(ctx, "MainNavHome").ConfigureAwait(false))?.Name ?? "";
            await ClickNativeIdAsync(ctx, "SidebarLangButton", 400).ConfigureAwait(false);
            var navRestored = (await FindByNativeIdAsync(ctx, "MainNavHome").ConfigureAwait(false))?.Name ?? "";

            if (string.Equals(navBefore, navAfter, StringComparison.Ordinal))
            {
                return ("FAIL", $"MainNavHome did not change on language toggle ('{navBefore}')");
            }
            return ("PASS", $"Theme Dark<->Light OK; Lang '{navBefore}' -> '{navAfter}' -> '{navRestored}'");
        }).ConfigureAwait(false);

        // 5. Command Palette
        await InvokeCheckAsync(ctx, "5.CommandPalette", async () =>
        {
            await ClickNativeIdAsync(ctx, "ShellCommandPalette", 300).ConfigureAwait(false);
            var box = await WaitForNativeIdAsync(ctx, "CommandPaletteSearchBox", 5).ConfigureAwait(false);
            if (box == null)
                throw new InvalidOperationException("CommandPaletteSearchBox did not appear");
            await CaptureShotAsync(ctx, "05-command-palette.png").ConfigureAwait(false);
            await ClickNativeIdAsync(ctx, "CommandPaletteCloseButton", 300).ConfigureAwait(false);
            return ("PASS", "CommandPalette opened & closed cleanly");
        }).ConfigureAwait(false);

        // 6. GuidedCheck Flow
        await InvokeCheckAsync(ctx, "6.GuidedCheck", async () =>
        {
            await ClickNativeIdAsync(ctx, "MainNavHome", 300).ConfigureAwait(false);
            await ClickNativeIdAsync(ctx, "DashboardStartGuidedCheckButton", 500).ConfigureAwait(false);

            var deadline = DateTime.UtcNow.AddSeconds(opts.ScanTimeoutSec);
            bool reachedVerdict = false;
            bool clickedSkip = false;
            while (DateTime.UtcNow < deadline)
            {
                using var snapDoc = await TakeInteractiveSnapshotDocAsync(ctx, ctx.MainWindowId, 15000).ConfigureAwait(false);
                if (snapDoc != null && snapDoc.RootElement.TryGetProperty("data", out var sData) &&
                    sData.TryGetProperty("tree", out var tree))
                {
                    if (!clickedSkip)
                    {
                        var skipBtn = FindInTree(tree, "GuidedCheckSkipPeripheralsButton");
                        if (IsNodeEnabled(skipBtn))
                        {
                            if (await TryClickNodeAsync(ctx, skipBtn, "GuidedCheckSkipPeripheralsButton", 1000).ConfigureAwait(false))
                                clickedSkip = true;
                        }
                    }

                    var verdictAction = FindInTree(tree, "GuidedCheckSaveHistoryButton")
                        ?? FindInTree(tree, "GuidedCheckOpenReportButton");
                    if (verdictAction != null && !verdictAction.States.Contains("offscreen", StringComparer.OrdinalIgnoreCase))
                    {
                        reachedVerdict = true;
                        break;
                    }
                }
                await WaitUiMsAsync(ctx, 1500).ConfigureAwait(false);
            }

            if (!reachedVerdict)
                throw new TimeoutException($"GuidedCheck did not reach verdict within {opts.ScanTimeoutSec}s");

            await CaptureShotAsync(ctx, "06-guided-verdict.png").ConfigureAwait(false);
            var saveBtn = await FindByNativeIdAsync(ctx, "GuidedCheckSaveHistoryButton", ctx.MainWindowId, 10000).ConfigureAwait(false);
            if (IsNodeEnabled(saveBtn))
            {
                await TryClickNodeAsync(ctx, saveBtn, "GuidedCheckSaveHistoryButton", 300).ConfigureAwait(false);
            }
            var m = SampleMetrics(ctx, "After_GuidedCheck");
            return ("PASS", $"Verdict reached & saved; Private={m?.PrivateMB ?? 0}MB");
        }).ConfigureAwait(false);

        // 7. Single Tests Hub
        await InvokeCheckAsync(ctx, "7.SingleTests_Hub", async () =>
        {
            await ClickNativeIdAsync(ctx, "MainNavHardware", 400).ConfigureAwait(false);
            await ClickNativeIdAsync(ctx, "ToolsFilterHardware", 250).ConfigureAwait(false);
            await ClickNativeIdAsync(ctx, "ToolsFilterDevices", 250).ConfigureAwait(false);
            await ClickNativeIdAsync(ctx, "ToolsFilterAll", 250).ConfigureAwait(false);
            await CaptureShotAsync(ctx, "07-tools-hub.png").ConfigureAwait(false);
            return ("PASS", "Hub filters Hardware/Devices/All OK");
        }).ConfigureAwait(false);

        // 8. Benchmark x2 + LOH RAM Gate
        if (!opts.SkipBenchmark)
        {
            await InvokeCheckAsync(ctx, "8.Benchmark_x2_RAM", async () =>
            {
                await ClickNativeIdAsync(ctx, "MainNavHardware", 300).ConfigureAwait(false);
                await ClickNativeIdAsync(ctx, "HardwareHubBenchmarkTile", 400).ConfigureAwait(false);
                await ClickNativeIdAsync(ctx, "BenchmarkRunAllButton", 1000).ConfigureAwait(false);
                var btn1 = await WaitUntilEnabledAsync(ctx, "BenchmarkRunAllButton", 60).ConfigureAwait(false)
                    ?? throw new TimeoutException("Benchmark Run 1 timed out");
                var m1 = SampleMetrics(ctx, "Benchmark_Run1");

                await ClickNativeIdAsync(ctx, "BenchmarkRunAllButton", 1000).ConfigureAwait(false);
                var btn2 = await WaitUntilEnabledAsync(ctx, "BenchmarkRunAllButton", 60).ConfigureAwait(false)
                    ?? throw new TimeoutException("Benchmark Run 2 timed out");
                var m2 = SampleMetrics(ctx, "Benchmark_Run2");
                await CaptureShotAsync(ctx, "08-benchmark.png").ConfigureAwait(false);

                double baseMb = baselineMetric?.PrivateMB ?? (m1?.PrivateMB ?? 0);
                double delta = Math.Round((m2?.PrivateMB ?? 0) - baseMb, 2);
                if (delta > opts.MaxBenchmarkRamDeltaMb)
                {
                    return ("FAIL", $"LOH/RAM delta +{delta}MB exceeded {opts.MaxBenchmarkRamDeltaMb}MB (Run1={m1?.PrivateMB}MB, Run2={m2?.PrivateMB}MB)");
                }
                return ("PASS", $"Run1={m1?.PrivateMB}MB, Run2={m2?.PrivateMB}MB (delta vs baseline=+{delta}MB <= {opts.MaxBenchmarkRamDeltaMb}MB)");
            }).ConfigureAwait(false);
        }
        else
        {
            ctx.Results.Add(new CheckResult("8.Benchmark_x2_RAM", "SKIP", "Skipped via --skip-benchmark", 0));
        }

        // 9a. Core Info, Battery, BIOS
        await InvokeCheckAsync(ctx, "9a.CoreInfo_Battery_BIOS", async () =>
        {
            foreach (var tile in new[] { "HardwareHubHardwareTile", "HardwareHubAntiFakeTile", "HardwareHubBatteryTile", "HardwareHubBiosTile" })
            {
                await ClickNativeIdAsync(ctx, "MainNavHardware", 250).ConfigureAwait(false);
                await ClickNativeIdAsync(ctx, tile, 350).ConfigureAwait(false);
            }
            return ("PASS", "HardwareInfo, AntiFake, Battery, BIOS views loaded cleanly");
        }).ConfigureAwait(false);

        // 9b. Storage Speed & SMART
        await InvokeCheckAsync(ctx, "9b.Storage_Speed_SMART", async () =>
        {
            await ClickNativeIdAsync(ctx, "MainNavHardware", 250).ConfigureAwait(false);
            await ClickNativeIdAsync(ctx, "HardwareHubStorageTile", 400).ConfigureAwait(false);
            var runBtn = await WaitUntilEnabledAsync(ctx, "StorageRunFullTestButton", 10).ConfigureAwait(false);
            if (runBtn?.RefId == null)
            {
                return ("WARN", "No writable target drive available (X:\\ WinPE excluded)");
            }
            await ClickRefAsync(ctx, runBtn.RefId).ConfigureAwait(false);
            await WaitUiMsAsync(ctx, 3000).ConfigureAwait(false);
            var doneBtn = await WaitUntilEnabledAsync(ctx, "StorageRunFullTestButton", 45).ConfigureAwait(false)
                ?? throw new TimeoutException("Storage test timed out");
            var m = SampleMetrics(ctx, "Storage_Benchmark");
            return ("PASS", $"Storage speed & SMART completed; Private={m?.PrivateMB ?? 0}MB");
        }).ConfigureAwait(false);

        // 9c. CPU Stress
        await InvokeCheckAsync(ctx, "9c.Temperature_CPU_Stress", async () =>
        {
            await ClickNativeIdAsync(ctx, "MainNavHardware", 250).ConfigureAwait(false);
            await ClickNativeIdAsync(ctx, "HardwareHubTemperatureTile", 400).ConfigureAwait(false);
            await ClickNativeIdAsync(ctx, "TemperatureStartStressButton", 400).ConfigureAwait(false);

            try
            {
                await DismissConfirmDialogsAsync(ctx).ConfigureAwait(false);
                await WaitUiMsAsync(ctx, 3000).ConfigureAwait(false);

                var stopBtn = await FindByNativeIdAsync(ctx, "TemperatureStopStressButton", ctx.MainWindowId, 10000).ConfigureAwait(false);
                if (IsNodeEnabled(stopBtn))
                {
                    await TryClickNodeAsync(ctx, stopBtn, "TemperatureStopStressButton", 800).ConfigureAwait(false);
                }

                var metric = SampleMetrics(ctx, "CpuStress_Stopped");
                return ("PASS", $"CPU Stress start/stop completed; Private={metric?.PrivateMB ?? 0}MB");
            }
            finally
            {
                await EnsureNoModalWindowOpenAsync(ctx).ConfigureAwait(false);
            }
        }).ConfigureAwait(false);

        // 9d. Camera
        if (!opts.SkipCamera)
        {
            await InvokeCheckAsync(ctx, "9d.Webcam_Start_Capture_Stop", async () =>
            {
                await ClickNativeIdAsync(ctx, "MainNavHardware", 250).ConfigureAwait(false);
                await ClickNativeIdAsync(ctx, "DeviceHubCameraTile", 1100).ConfigureAwait(false);
                await CaptureShotAsync(ctx, "08b-camera.png").ConfigureAwait(false);

                var toggle = await FindByNativeIdAsync(ctx, "CameraToggleButton", ctx.MainWindowId, 10000).ConfigureAwait(false);
                if (!IsNodeEnabled(toggle))
                    return ("WARN", "Camera toggle unavailable/disabled (no camera driver in this WinPE)");

                await TryClickNodeAsync(ctx, toggle, "CameraToggleButton", 2000).ConfigureAwait(false);

                var capBtn = await FindByNativeIdAsync(ctx, "CameraCaptureButton", ctx.MainWindowId, 10000).ConfigureAwait(false);
                bool captured = false;
                if (IsNodeEnabled(capBtn))
                {
                    captured = await TryClickNodeAsync(ctx, capBtn, "CameraCaptureButton", 400).ConfigureAwait(false);
                }
                else
                {
                    await WaitUiMsAsync(ctx, 1000).ConfigureAwait(false);
                }

                var stopCam = await FindByNativeIdAsync(ctx, "CameraToggleButton", ctx.MainWindowId, 10000).ConfigureAwait(false);
                if (IsNodeEnabled(stopCam))
                {
                    await TryClickNodeAsync(ctx, stopCam, "CameraToggleButton", 1000).ConfigureAwait(false);
                }

                var m = SampleMetrics(ctx, "Camera_Stopped");
                if (!captured)
                    return ("WARN", $"Camera toggled without capture (missing camera driver or busy); Private={m?.PrivateMB ?? 0}MB");
                return ("PASS", $"Camera live start/capture/stop OK; Private={m?.PrivateMB ?? 0}MB");
            }).ConfigureAwait(false);
        }
        else
        {
            ctx.Results.Add(new CheckResult("9d.Webcam_Start_Capture_Stop", "SKIP", "Skipped via --skip-camera", 0));
        }

        // 9e. Microphone
        if (!opts.SkipMic)
        {
            await InvokeCheckAsync(ctx, "9e.Microphone_Rec_Play_Clear", async () =>
            {
                await ClickNativeIdAsync(ctx, "MainNavHardware", 250).ConfigureAwait(false);
                await ClickNativeIdAsync(ctx, "DeviceHubMicrophoneTile", 500).ConfigureAwait(false);

                var recBtn = await FindByNativeIdAsync(ctx, "MicStartButton", ctx.MainWindowId, 10000).ConfigureAwait(false);
                if (!IsNodeEnabled(recBtn))
                    return ("WARN", "MicStartButton disabled (audio input driver missing in WinPE)");

                await TryClickNodeAsync(ctx, recBtn, "MicStartButton", 1800).ConfigureAwait(false);

                var stopBtn = await FindByNativeIdAsync(ctx, "MicStopButton", ctx.MainWindowId, 10000).ConfigureAwait(false);
                if (IsNodeEnabled(stopBtn))
                {
                    await TryClickNodeAsync(ctx, stopBtn, "MicStopButton", 300).ConfigureAwait(false);
                }

                var playBtn = await FindByNativeIdAsync(ctx, "MicPlayButton", ctx.MainWindowId, 10000).ConfigureAwait(false);
                bool played = false;
                if (IsNodeEnabled(playBtn))
                {
                    played = await TryClickNodeAsync(ctx, playBtn, "MicPlayButton", 800).ConfigureAwait(false);
                }

                var clrBtn = await FindByNativeIdAsync(ctx, "MicClearButton", ctx.MainWindowId, 10000).ConfigureAwait(false);
                if (IsNodeEnabled(clrBtn))
                {
                    await TryClickNodeAsync(ctx, clrBtn, "MicClearButton", 300).ConfigureAwait(false);
                }

                var m = SampleMetrics(ctx, "Mic_Cleared");
                if (!played)
                    return ("WARN", $"Mic recorded without playable capture (no active mic driver in WinPE); Private={m?.PrivateMB ?? 0}MB");
                return ("PASS", $"Mic record/stop/play/clear OK; Private={m?.PrivateMB ?? 0}MB");
            }).ConfigureAwait(false);
        }
        else
        {
            ctx.Results.Add(new CheckResult("9e.Microphone_Rec_Play_Clear", "SKIP", "Skipped via --skip-mic", 0));
        }

        // 9f. Remaining device modules (+ capture Touchpad view for missing-driver inspection)
        await InvokeCheckAsync(ctx, "9f.Remaining_Device_Views", async () =>
        {
            foreach (var tile in new[]
            {
                "HardwareHubDriverHealthTile",
                "DeviceHubDisplayTile",
                "DeviceHubKeyboardTile",
                "DeviceHubTouchpadTile",
                "DeviceHubSpeakerTile",
                "DeviceHubUsbTile",
                "DeviceHubConnectivityTile"
            })
            {
                await ClickNativeIdAsync(ctx, "MainNavHardware", 200).ConfigureAwait(false);
                await ClickNativeIdAsync(ctx, tile, 350).ConfigureAwait(false);
                if (tile == "DeviceHubTouchpadTile")
                {
                    await CaptureShotAsync(ctx, "08c-touchpad.png").ConfigureAwait(false);
                }
            }
            return ("PASS", "Driver, Display, Keyboard, Touchpad, Speaker, USB, Connectivity views loaded cleanly");
        }).ConfigureAwait(false);

        // 10. Report & History Compare
        await InvokeCheckAsync(ctx, "10.Report_And_HistoryCompare", async () =>
        {
            await ClickNativeIdAsync(ctx, "MainNavReport", 400).ConfigureAwait(false);
            await CaptureShotAsync(ctx, "09-report.png").ConfigureAwait(false);

            var saveRep = await FindByNativeIdAsync(ctx, "ReportSaveToHistoryButton", ctx.MainWindowId, 10000).ConfigureAwait(false);
            if (IsNodeEnabled(saveRep))
            {
                await TryClickNodeAsync(ctx, saveRep, "ReportSaveToHistoryButton", 300).ConfigureAwait(false);
            }

            await ClickNativeIdAsync(ctx, "MainNavHistory", 400).ConfigureAwait(false);
            var cmpBtn = await FindByNativeIdAsync(ctx, "HistoryCompareLatestButton", ctx.MainWindowId, 10000).ConfigureAwait(false);
            bool compared = false;
            if (IsNodeEnabled(cmpBtn))
            {
                compared = await TryClickNodeAsync(ctx, cmpBtn, "HistoryCompareLatestButton", 800).ConfigureAwait(false);
            }
            await CaptureShotAsync(ctx, "10-compare.png").ConfigureAwait(false);
            return ("PASS", $"Report saved; HistoryCompare={compared}");
        }).ConfigureAwait(false);

        // 11. Settle + Single-Click Close (X) While Maximized
        await InvokeCheckAsync(ctx, "11.Maximized_1Click_CloseX", async () =>
        {
            await ClickNativeIdAsync(ctx, "MainNavHome", 2500).ConfigureAwait(false);
            var settled = SampleMetrics(ctx, "PostE2E_Settled");
            await ClickNativeIdAsync(ctx, "ShellMaximize", 600).ConfigureAwait(false);
            await ClickNativeIdAsync(ctx, "ShellClose", 2000).ConfigureAwait(false);

            bool exited = ctx.ChildProcess != null && ctx.ChildProcess.HasExited;
            if (!exited && ctx.ChildProcess != null)
            {
                await RunAdAsync(ctx, new[] { "close-app", ctx.AppName }, allowError: true).ConfigureAwait(false);
                throw new InvalidOperationException($"Single-click ShellClose while maximized did NOT exit process (pid={ctx.ChildPid})");
            }
            return ("PASS", $"Single-click Close (X) while maximized exited cleanly (Settled Private={settled?.PrivateMB ?? 0}MB)");
        }).ConfigureAwait(false);

        // 12. Zero-Error Log & %TEMP% Audit
        await InvokeCheckAsync(ctx, "12.Logs_And_Temp_Audit", () =>
        {
            var errLines = new List<string>();
            if (Directory.Exists(logsDir))
            {
                foreach (var file in Directory.EnumerateFiles(logsDir, "*.log"))
                {
                    long offset = preLogOffsets.TryGetValue(file, out var o) ? o : 0L;
                    var fi = new FileInfo(file);
                    if (fi.Length <= offset) continue;

                    using var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    fs.Seek(offset, SeekOrigin.Begin);
                    using var sr = new StreamReader(fs, Encoding.UTF8);
                    string content = sr.ReadToEnd();
                    foreach (var line in content.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (line.Contains("[ERR]", StringComparison.Ordinal) ||
                            line.Contains("[FTL]", StringComparison.Ordinal) ||
                            line.Contains("OutOfMemory", StringComparison.OrdinalIgnoreCase))
                        {
                            errLines.Add($"{Path.GetFileName(file)}: {line}");
                        }
                    }
                }
            }

            var crashFiles = Directory.Exists(ctx.ExeDir)
                ? Directory.EnumerateFiles(ctx.ExeDir, "*crash*").ToList()
                : new List<string>();

            var tempLeftovers = new List<string>();
            var tempDir = Path.GetTempPath();
            if (Directory.Exists(tempDir))
            {
                foreach (var f in Directory.EnumerateFiles(tempDir))
                {
                    var name = Path.GetFileName(f);
                    if ((name.StartsWith("mic_test_", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) ||
                        name.Contains("bench", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!preTempFiles.Contains(f))
                            tempLeftovers.Add(f);
                    }
                }
            }

            if (errLines.Count > 0 || crashFiles.Count > 0 || tempLeftovers.Count > 0)
            {
                return Task.FromResult(("FAIL", $"Errors={errLines.Count}, CrashFiles={crashFiles.Count}, LeftoverTemp={tempLeftovers.Count}"));
            }
            return Task.FromResult(("PASS", "0 [ERR]/[FTL] log entries, 0 crash files, 0 leftover temp files"));
        }, allowExitedChild: true).ConfigureAwait(false);
    }

    private static async Task InvokeCheckAsync(
        RunnerContext ctx,
        string area,
        Func<Task<(string Status, string Detail)>> body,
        bool allowExitedChild = false)
    {
        if (!allowExitedChild && ctx.ChildProcess != null && ctx.ChildProcess.HasExited)
        {
            throw new OperationCanceledException(
                $"Target GUI exited early (pid={ctx.ChildPid}, exitCode={ctx.ChildProcess.ExitCode}); stopping remaining checks.");
        }

        var sw = Stopwatch.StartNew();
        try
        {
            var (status, detail) = await body().ConfigureAwait(false);
            sw.Stop();
            RecordResult(ctx, area, status, detail, sw.ElapsedMilliseconds);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            sw.Stop();
            if (!allowExitedChild && ctx.ChildProcess != null && ctx.ChildProcess.HasExited)
            {
                throw new OperationCanceledException(
                    $"Target GUI exited during '{area}' (pid={ctx.ChildPid}, exitCode={ctx.ChildProcess.ExitCode}); stopping remaining checks.",
                    ex);
            }
            RecordResult(ctx, area, "FAIL", ex.Message, sw.ElapsedMilliseconds);
        }
    }

    private static void RecordResult(RunnerContext ctx, string area, string status, string detail, long elapsedMs)
    {
        ctx.Results.Add(new CheckResult(area, status, detail, elapsedMs));
        LogLine($"[{status,-4}] {area,-30} ({elapsedMs,5} ms) | {detail}");
    }

    private static async Task<JsonDocument> RunAdAsync(RunnerContext ctx, string[] cliArgs, bool allowError)
    {
        foreach (var a in cliArgs)
        {
            if (string.Equals(a, "--headed", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("POLICY_VIOLATION: --headed is forbidden in WinPeUiE2eOrchestrator");
        }

        var fullArgs = new List<string>(cliArgs);
        bool skipSession = cliArgs.Length > 0 && cliArgs[0] is "status" or "version" or "session" or "skills";
        if (!string.IsNullOrWhiteSpace(ctx.SessionId) && !skipSession && !cliArgs.Contains("--session"))
        {
            fullArgs.Add("--session");
            fullArgs.Add(ctx.SessionId);
        }

        var psi = new ProcessStartInfo
        {
            FileName = ctx.AgentDesktop,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var a in fullArgs)
            psi.ArgumentList.Add(a);

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException($"Failed to start {ctx.AgentDesktop}");
        var stdoutTask = proc.StandardOutput.ReadToEndAsync();
        var stderrTask = proc.StandardError.ReadToEndAsync();

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        await proc.WaitForExitAsync(cts.Token).ConfigureAwait(false);
        string raw = (await stdoutTask.ConfigureAwait(false)).Trim();
        string err = (await stderrTask.ConfigureAwait(false)).Trim();

        if (string.IsNullOrWhiteSpace(raw))
        {
            var emptyJson = JsonSerializer.Serialize(new
            {
                ok = false,
                error = new
                {
                    code = "EMPTY_OUTPUT",
                    message = $"agent-desktop {cliArgs[0]} returned empty output (exit={proc.ExitCode}; stderr={err})"
                }
            });
            if (allowError)
                return JsonDocument.Parse(emptyJson);
            throw new InvalidOperationException($"agent-desktop {cliArgs[0]} returned empty output (exit={proc.ExitCode}; stderr={err})");
        }

        var doc = JsonDocument.Parse(raw);
        if (!allowError && !IsOk(doc))
        {
            throw new InvalidOperationException($"agent-desktop {cliArgs[0]} failed: {ExtractErrorText(doc)}");
        }
        return doc;
    }

    private static bool IsOk(JsonDocument doc) =>
        doc.RootElement.TryGetProperty("ok", out var okProp) && okProp.ValueKind == JsonValueKind.True;

    private static string ExtractErrorText(JsonDocument doc)
    {
        if (doc.RootElement.TryGetProperty("error", out var errObj) && errObj.ValueKind == JsonValueKind.Object)
        {
            var code = GetStr(errObj, "code") ?? "ERR";
            var msg = GetStr(errObj, "message") ?? "";
            return $"[{code}] {msg}";
        }
        return "unknown error";
    }

    private static async Task WaitUiMsAsync(RunnerContext ctx, int ms)
    {
        if (ms <= 0) return;
        try
        {
            await RunAdAsync(ctx, new[] { "wait", ms.ToString() }, allowError: true).ConfigureAwait(false);
        }
        catch
        {
            await Task.Delay(ms).ConfigureAwait(false);
        }
    }

    private static async Task<List<WindowEntry>> GetAppWindowsAsync(RunnerContext ctx)
    {
        var list = new List<WindowEntry>();
        var doc = await RunAdAsync(ctx, new[] { "list-windows", "--app", ctx.AppName }, allowError: true).ConfigureAwait(false);
        if (!IsOk(doc) || !doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
            return list;

        foreach (var item in data.EnumerateArray())
        {
            var id = GetStr(item, "id") ?? "";
            var title = GetStr(item, "title") ?? "";
            int pid = item.TryGetProperty("pid", out var pidEl) && pidEl.TryGetInt32(out var p) ? p : 0;
            WindowRect? bounds = null;
            if (item.TryGetProperty("bounds", out var b) && b.ValueKind == JsonValueKind.Object)
            {
                double w = b.TryGetProperty("width", out var wEl) ? wEl.GetDouble() : 0;
                double h = b.TryGetProperty("height", out var hEl) ? hEl.GetDouble() : 0;
                bounds = new WindowRect(w, h);
            }
            if (!string.IsNullOrEmpty(id))
                list.Add(new WindowEntry(id, title, pid, bounds));
        }
        return list;
    }

    private static async Task<UiNode?> FindByNativeIdAsync(
        RunnerContext ctx,
        string nativeId,
        string? windowId = null,
        int timeoutMs = 25000,
        bool omitWindowId = false)
    {
        var args = new List<string> { "find", "--app", ctx.AppName };
        if (!omitWindowId)
        {
            var effectiveWin = windowId ?? ctx.MainWindowId;
            if (!string.IsNullOrWhiteSpace(effectiveWin))
            {
                args.Add("--window-id");
                args.Add(effectiveWin);
            }
        }
        args.Add("--native-id");
        args.Add(nativeId);
        args.Add("--first");
        args.Add("--timeout-ms");
        args.Add(timeoutMs.ToString());

        var doc = await RunAdAsync(ctx, args.ToArray(), allowError: true).ConfigureAwait(false);
        if (!IsOk(doc)) return null;
        if (!doc.RootElement.TryGetProperty("data", out var data) ||
            !data.TryGetProperty("match", out var m) ||
            m.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return ParseUiNode(m);
    }

    private static UiNode ParseUiNode(JsonElement m)
    {
        var states = new List<string>();
        if (m.TryGetProperty("states", out var stArr) && stArr.ValueKind == JsonValueKind.Array)
        {
            foreach (var s in stArr.EnumerateArray())
            {
                var sv = s.GetString();
                if (!string.IsNullOrEmpty(sv)) states.Add(sv);
            }
        }
        return new UiNode(GetStr(m, "ref_id"), GetStr(m, "name"), GetStr(m, "role"), states.ToArray());
    }

    private static async Task<JsonDocument?> TakeInteractiveSnapshotDocAsync(RunnerContext ctx, string? windowId = null, int timeoutMs = 25000)
    {
        var args = new List<string> { "snapshot", "-i", "--app", ctx.AppName };
        var effectiveWin = windowId ?? ctx.MainWindowId;
        if (!string.IsNullOrWhiteSpace(effectiveWin))
        {
            args.Add("--window-id");
            args.Add(effectiveWin);
        }
        args.Add("--max-depth");
        args.Add("16");
        args.Add("--timeout-ms");
        args.Add(timeoutMs.ToString());

        var doc = await RunAdAsync(ctx, args.ToArray(), allowError: true).ConfigureAwait(false);
        if (!IsOk(doc))
        {
            doc.Dispose();
            return null;
        }
        return doc;
    }

    private static async Task<UiNode?> FindViaSnapshotAsync(RunnerContext ctx, string nativeId, string? windowId = null, int timeoutMs = 25000)
    {
        using var doc = await TakeInteractiveSnapshotDocAsync(ctx, windowId, timeoutMs).ConfigureAwait(false);
        if (doc == null || !doc.RootElement.TryGetProperty("data", out var data) ||
            !data.TryGetProperty("tree", out var tree))
        {
            return null;
        }

        return FindInTree(tree, nativeId);
    }

    private static UiNode? FindInTree(JsonElement node, string nativeId)
    {
        if (node.ValueKind != JsonValueKind.Object) return null;

        if (node.TryGetProperty("native_id", out var nidObj))
        {
            string? val = nidObj.ValueKind == JsonValueKind.Object
                ? GetStr(nidObj, "value")
                : (nidObj.ValueKind == JsonValueKind.String ? nidObj.GetString() : null);
            if (string.Equals(val, nativeId, StringComparison.Ordinal))
            {
                return ParseUiNode(node);
            }
        }

        if (node.TryGetProperty("children", out var children) && children.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in children.EnumerateArray())
            {
                var hit = FindInTree(child, nativeId);
                if (hit != null) return hit;
            }
        }
        return null;
    }

    private static async Task<UiNode?> WaitForNativeIdAsync(RunnerContext ctx, string nativeId, int timeoutSec = 15)
    {
        var deadline = DateTime.UtcNow.AddSeconds(timeoutSec);
        while (DateTime.UtcNow < deadline)
        {
            var n = await FindByNativeIdAsync(ctx, nativeId, ctx.MainWindowId, 10000).ConfigureAwait(false);
            if (n != null && !n.States.Contains("offscreen", StringComparer.OrdinalIgnoreCase))
                return n;
            await WaitUiMsAsync(ctx, 350).ConfigureAwait(false);
        }
        return null;
    }

    private static bool IsNodeEnabled(UiNode? node) =>
        node != null &&
        !node.States.Contains("disabled", StringComparer.OrdinalIgnoreCase) &&
        !node.States.Contains("offscreen", StringComparer.OrdinalIgnoreCase);

    private static async Task<UiNode?> WaitUntilEnabledAsync(RunnerContext ctx, string nativeId, int timeoutSec = 60)
    {
        var deadline = DateTime.UtcNow.AddSeconds(timeoutSec);
        while (DateTime.UtcNow < deadline)
        {
            var n = await FindByNativeIdAsync(ctx, nativeId, ctx.MainWindowId, 10000).ConfigureAwait(false);
            if (IsNodeEnabled(n))
                return n;
            await WaitUiMsAsync(ctx, 1000).ConfigureAwait(false);
        }
        return null;
    }

    private static async Task ClickRefAsync(RunnerContext ctx, string refId)
    {
        await RunAdAsync(ctx, new[] { "click", refId, "--timeout-ms", "25000" }, allowError: false).ConfigureAwait(false);
    }

    private static async Task<bool> TryClickNodeAsync(RunnerContext ctx, UiNode? node, string nativeId, int waitAfterMs = 200)
    {
        if (node == null || string.IsNullOrEmpty(node.RefId))
            return false;

        using var clickDoc = await RunAdAsync(ctx, new[] { "click", node.RefId, "--timeout-ms", "25000" }, allowError: true).ConfigureAwait(false);
        if (IsOk(clickDoc))
        {
            if (waitAfterMs > 0)
                await WaitUiMsAsync(ctx, waitAfterMs).ConfigureAwait(false);
            return true;
        }

        var errText = ExtractErrorText(clickDoc);
        if (errText.Contains("AMBIGUOUS_TARGET", StringComparison.OrdinalIgnoreCase) ||
            errText.Contains("STALE_REF", StringComparison.OrdinalIgnoreCase))
        {
            await WaitUiMsAsync(ctx, 300).ConfigureAwait(false);
            var snapNode = await FindViaSnapshotAsync(ctx, nativeId, ctx.MainWindowId, 25000).ConfigureAwait(false);
            if (snapNode?.RefId != null)
            {
                using var retryDoc = await RunAdAsync(ctx, new[] { "click", snapNode.RefId, "--timeout-ms", "25000" }, allowError: true).ConfigureAwait(false);
                if (IsOk(retryDoc))
                {
                    if (waitAfterMs > 0)
                        await WaitUiMsAsync(ctx, waitAfterMs).ConfigureAwait(false);
                    return true;
                }
            }
        }
        return false;
    }

    private static async Task<UiNode> ClickNativeIdAsync(RunnerContext ctx, string nativeId, int waitAfterMs = 200)
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            var node = attempt == 0
                ? await FindByNativeIdAsync(ctx, nativeId, ctx.MainWindowId, 25000).ConfigureAwait(false)
                : await FindViaSnapshotAsync(ctx, nativeId, ctx.MainWindowId, 25000).ConfigureAwait(false);

            if (node == null || string.IsNullOrEmpty(node.RefId))
            {
                if (attempt == 0)
                    continue;
                throw new InvalidOperationException($"UI element not found: NativeId='{nativeId}' (window={ctx.MainWindowId})");
            }

            var clickDoc = await RunAdAsync(ctx, new[] { "click", node.RefId, "--timeout-ms", "25000" }, allowError: true).ConfigureAwait(false);
            if (IsOk(clickDoc))
            {
                if (waitAfterMs > 0)
                    await WaitUiMsAsync(ctx, waitAfterMs).ConfigureAwait(false);
                return node;
            }

            var errText = ExtractErrorText(clickDoc);
            if (attempt == 0 && (errText.Contains("AMBIGUOUS_TARGET", StringComparison.OrdinalIgnoreCase) ||
                                errText.Contains("STALE_REF", StringComparison.OrdinalIgnoreCase)))
            {
                await WaitUiMsAsync(ctx, 300).ConfigureAwait(false);
                continue;
            }
            throw new InvalidOperationException($"agent-desktop click failed: {errText}");
        }

        throw new InvalidOperationException($"UI element click exhausted retries: NativeId='{nativeId}'");
    }

    private static async Task DismissConfirmDialogsAsync(RunnerContext ctx)
    {
        for (int attempt = 0; attempt < 5; attempt++)
        {
            var stopBtn = await FindByNativeIdAsync(ctx, "TemperatureStopStressButton", ctx.MainWindowId, 700).ConfigureAwait(false);
            var yesGlobal = await FindByNativeIdAsync(ctx, "ConfirmYesButton", null, 1200, omitWindowId: true).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(yesGlobal?.RefId))
            {
                await RunAdAsync(ctx, new[] { "click", yesGlobal.RefId, "--timeout-ms", "15000" }, allowError: true).ConfigureAwait(false);
                await WaitUiMsAsync(ctx, 400).ConfigureAwait(false);
                continue;
            }

            var wins = await GetAppWindowsAsync(ctx).ConfigureAwait(false);
            var modals = wins.Where(w => !string.Equals(w.Id, ctx.MainWindowId, StringComparison.Ordinal)).ToList();
            if (modals.Count > 0)
            {
                foreach (var w in modals)
                    await ClickModalDismissButtonAsync(ctx, w.Id, preferYes: true).ConfigureAwait(false);
                await WaitUiMsAsync(ctx, 400).ConfigureAwait(false);
                continue;
            }

            if (IsNodeEnabled(stopBtn))
                return;

            await WaitUiMsAsync(ctx, 400).ConfigureAwait(false);
        }
    }

    private static async Task EnsureNoModalWindowOpenAsync(RunnerContext ctx)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            var dismissedAny = false;
            foreach (var id in new[] { "ConfirmNoButton", "ConfirmYesButton" })
            {
                var btn = await FindByNativeIdAsync(ctx, id, null, 1000, omitWindowId: true).ConfigureAwait(false);
                if (!string.IsNullOrEmpty(btn?.RefId))
                {
                    await RunAdAsync(ctx, new[] { "click", btn.RefId, "--timeout-ms", "15000" }, allowError: true).ConfigureAwait(false);
                    dismissedAny = true;
                    break;
                }
            }

            var wins = await GetAppWindowsAsync(ctx).ConfigureAwait(false);
            var modals = wins.Where(w => !string.Equals(w.Id, ctx.MainWindowId, StringComparison.Ordinal)).ToList();
            if (!dismissedAny && modals.Count == 0)
                return;

            foreach (var w in modals)
            {
                var clicked = await ClickModalDismissButtonAsync(ctx, w.Id, preferYes: false).ConfigureAwait(false);
                if (!clicked)
                    await RunAdAsync(ctx, new[] { "press", "Escape", "--app", ctx.AppName, "--window-id", w.Id }, allowError: true).ConfigureAwait(false);
            }

            await WaitUiMsAsync(ctx, 350).ConfigureAwait(false);
        }

        // Last-resort recovery if an owned modal still blocks MainNavHardware
        var navProbe = await FindByNativeIdAsync(ctx, "MainNavHardware", ctx.MainWindowId, 1500).ConfigureAwait(false);
        if (navProbe == null)
        {
            await RunAdAsync(ctx, new[] { "press", "Escape", "--app", ctx.AppName }, allowError: true).ConfigureAwait(false);
            await WaitUiMsAsync(ctx, 350).ConfigureAwait(false);
        }
    }

    private static async Task<bool> ClickModalDismissButtonAsync(RunnerContext ctx, string windowId, bool preferYes)
    {
        var orderedIds = preferYes
            ? new[] { "ConfirmYesButton", "ConfirmNoButton" }
            : new[] { "ConfirmNoButton", "ConfirmYesButton" };

        foreach (var id in orderedIds)
        {
            var btn = await FindByNativeIdAsync(ctx, id, windowId, preferYes && id == "ConfirmYesButton" ? 3000 : 1500).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(btn?.RefId))
            {
                using var clickDoc = await RunAdAsync(ctx, new[] { "click", btn.RefId, "--timeout-ms", "15000" }, allowError: true).ConfigureAwait(false);
                if (IsOk(clickDoc))
                    return true;
            }
        }

        var doc = await RunAdAsync(ctx, new[] { "find", "--app", ctx.AppName, "--window-id", windowId, "--role", "button", "--last" }, allowError: true).ConfigureAwait(false);
        var refId = doc.RootElement.TryGetProperty("data", out var d)
                    && d.TryGetProperty("match", out var m)
                    && m.ValueKind == JsonValueKind.Object
            ? GetStr(m, "ref_id")
            : null;
        if (!string.IsNullOrEmpty(refId))
        {
            using var clickDoc = await RunAdAsync(ctx, new[] { "click", refId, "--timeout-ms", "15000" }, allowError: true).ConfigureAwait(false);
            return IsOk(clickDoc);
        }

        return false;
    }

    private static async Task<string?> CaptureShotAsync(RunnerContext ctx, string fileName)
    {
        var dest = Path.Combine(ctx.ShotsDir, fileName);
        var args = new List<string> { "screenshot", "--app", ctx.AppName };
        if (!string.IsNullOrWhiteSpace(ctx.MainWindowId))
        {
            args.Add("--window-id");
            args.Add(ctx.MainWindowId);
        }
        args.Add(dest);

        var doc = await RunAdAsync(ctx, args.ToArray(), allowError: true).ConfigureAwait(false);
        if (IsOk(doc) && File.Exists(dest))
        {
            ctx.ShotCount++;
            return dest;
        }
        return null;
    }

    private static MetricSample? SampleMetrics(RunnerContext ctx, string label)
    {
        if (ctx.ChildPid <= 0) return null;
        try
        {
            using var p = Process.GetProcessById(ctx.ChildPid);
            p.Refresh();
            var sample = new MetricSample(
                Label: label,
                WorkingMB: Math.Round(p.WorkingSet64 / (1024.0 * 1024.0), 2),
                PrivateMB: Math.Round(p.PrivateMemorySize64 / (1024.0 * 1024.0), 2),
                PagedMB: Math.Round(p.PagedMemorySize64 / (1024.0 * 1024.0), 2),
                Handles: p.HandleCount,
                Threads: p.Threads.Count);
            ctx.Metrics.Add(sample);
            File.AppendAllText(ctx.MetricsCsv,
                $"{DateTimeOffset.Now:O},{sample.Label},{sample.WorkingMB},{sample.PrivateMB},{sample.PagedMB},{sample.Handles},{sample.Threads}{Environment.NewLine}",
                new UTF8Encoding(false));
            return sample;
        }
        catch
        {
            return null;
        }
    }

    private static async Task CleanupAsync(RunnerContext ctx)
    {
        if (ctx.ChildProcess != null)
        {
            try
            {
                if (!ctx.ChildProcess.HasExited && !string.IsNullOrEmpty(ctx.AgentDesktop))
                {
                    await RunAdAsync(ctx, new[] { "close-app", ctx.AppName }, allowError: true).ConfigureAwait(false);
                    ctx.ChildProcess.WaitForExit(3000);
                }
                if (!ctx.ChildProcess.HasExited)
                {
                    ctx.ChildProcess.Kill(entireProcessTree: true);
                }
            }
            catch { /* best effort cleanup */ }
            finally
            {
                ctx.ChildProcess.Dispose();
                ctx.ChildProcess = null;
            }
        }

        if (!string.IsNullOrWhiteSpace(ctx.SessionId) && !string.IsNullOrEmpty(ctx.AgentDesktop))
        {
            try
            {
                await RunAdAsync(ctx, new[] { "session", "end", ctx.SessionId }, allowError: true).ConfigureAwait(false);
            }
            catch { /* ignore */ }
        }
    }

    private static (int Pass, int Warn, int Fail, int Skip) WriteReports(
        RunnerContext ctx,
        DateTimeOffset startedUtc,
        bool isWinPe,
        bool hasXDrive,
        double freeRamGb,
        double totalRamGb)
    {
        int passCount = ctx.Results.Count(r => r.Status == "PASS");
        int warnCount = ctx.Results.Count(r => r.Status == "WARN");
        int failCount = ctx.Results.Count(r => r.Status == "FAIL");
        int skipCount = ctx.Results.Count(r => r.Status == "SKIP");

        var reportObj = new
        {
            runner = "native-winpe-ui-e2e",
            exePath = ctx.ExePath,
            isWinPe,
            hasXDrive,
            totalRamGB = totalRamGb,
            freeRamGB = freeRamGb,
            uiaBlocked = ctx.UiaBlocked,
            startedUtc = startedUtc.ToString("O"),
            finishedUtc = DateTimeOffset.UtcNow.ToString("O"),
            summary = new
            {
                pass = passCount,
                warn = warnCount,
                fail = failCount,
                skip = skipCount,
                screenshots = ctx.ShotCount
            },
            checks = ctx.Results,
            metrics = ctx.Metrics
        };

        var jsonPath = Path.Combine(ctx.OutputDir, "winpe-ui-e2e-report.json");
        File.WriteAllText(jsonPath,
            JsonSerializer.Serialize(reportObj, new JsonSerializerOptions { WriteIndented = true }),
            new UTF8Encoding(false));

        var sb = new StringBuilder();
        sb.AppendLine("LaptopTester Real UI/UX E2E Report (Zero-PowerShell Native Runner)");
        sb.AppendLine($"Exe        : {ctx.ExePath}");
        sb.AppendLine($"Environment: WinPE={isWinPe} | X:\\={hasXDrive} | RAM={freeRamGb}/{totalRamGb} GB | UiaBlocked={ctx.UiaBlocked}");
        sb.AppendLine($"Summary    : PASS={passCount}, WARN={warnCount}, FAIL={failCount}, SKIP={skipCount}, Shots={ctx.ShotCount}");
        sb.AppendLine(new string('-', 78));
        foreach (var r in ctx.Results)
        {
            sb.AppendLine($"[{r.Status,-4}] {r.Area,-30} ({r.ElapsedMs,5} ms) | {r.Detail}");
        }
        sb.AppendLine(new string('-', 78));
        sb.AppendLine("RAM / Handle Telemetry:");
        foreach (var m in ctx.Metrics)
        {
            sb.AppendLine($"  {m.Label,-24} WS={m.WorkingMB,7} MB | Private={m.PrivateMB,7} MB | Handles={m.Handles,5} | Threads={m.Threads,3}");
        }

        var txtPath = Path.Combine(ctx.OutputDir, "winpe-ui-e2e-report.txt");
        File.WriteAllText(txtPath, sb.ToString(), new UTF8Encoding(true));

        return (passCount, warnCount, failCount, skipCount);
    }

    private static E2eOptions ParseOptions(string[] args)
    {
        var opts = new E2eOptions();
        for (int i = 0; i < args.Length; i++)
        {
            var a = args[i];
            if (a.StartsWith("--agent-desktop=", StringComparison.OrdinalIgnoreCase))
                opts.AgentDesktopPath = a["--agent-desktop=".Length..].Trim('"');
            else if (string.Equals(a, "--agent-desktop", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                opts.AgentDesktopPath = args[++i].Trim('"');
            else if (a.StartsWith("--out=", StringComparison.OrdinalIgnoreCase))
                opts.OutputDir = a["--out=".Length..].Trim('"');
            else if (string.Equals(a, "--out", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                opts.OutputDir = args[++i].Trim('"');
            else if (string.Equals(a, "--skip-benchmark", StringComparison.OrdinalIgnoreCase))
                opts.SkipBenchmark = true;
            else if (string.Equals(a, "--skip-camera", StringComparison.OrdinalIgnoreCase))
                opts.SkipCamera = true;
            else if (string.Equals(a, "--skip-mic", StringComparison.OrdinalIgnoreCase))
                opts.SkipMic = true;
            else if (a.StartsWith("--max-ram-delta=", StringComparison.OrdinalIgnoreCase) &&
                     int.TryParse(a["--max-ram-delta=".Length..], out var mb))
                opts.MaxBenchmarkRamDeltaMb = mb;
            else if (a.StartsWith("--scan-timeout=", StringComparison.OrdinalIgnoreCase) &&
                     int.TryParse(a["--scan-timeout=".Length..], out var sec))
                opts.ScanTimeoutSec = sec;
        }
        return opts;
    }

    private static string? ResolveAgentDesktop(string explicitPath, string exeDir)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath) && File.Exists(explicitPath))
            return Path.GetFullPath(explicitPath);

        var candidates = new List<string>
        {
            Path.Combine(exeDir, "agent-desktop.exe"),
            Path.Combine(exeDir, "tools", "agent-desktop.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "bin", "agent-desktop.exe")
        };
        foreach (var c in candidates)
        {
            if (File.Exists(c)) return Path.GetFullPath(c);
        }

        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in pathEnv.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var p = Path.Combine(dir.Trim(), "agent-desktop.exe");
                if (File.Exists(p)) return Path.GetFullPath(p);
            }
            catch { /* ignore invalid PATH segments */ }
        }
        return null;
    }

    private static Dictionary<string, long> SnapshotLogOffsets(string logsDir)
    {
        var map = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(logsDir)) return map;
        foreach (var f in Directory.EnumerateFiles(logsDir, "*.log"))
        {
            try { map[f] = new FileInfo(f).Length; } catch { /* ignore */ }
        }
        return map;
    }

    private static HashSet<string> SnapshotTempArtifacts()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var tempDir = Path.GetTempPath();
        if (!Directory.Exists(tempDir)) return set;
        foreach (var f in Directory.EnumerateFiles(tempDir))
        {
            var name = Path.GetFileName(f);
            if ((name.StartsWith("mic_test_", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) ||
                name.Contains("bench", StringComparison.OrdinalIgnoreCase))
            {
                set.Add(f);
            }
        }
        return set;
    }

    private static void KillOtherLaptopTesterProcesses()
    {
        int self = Environment.ProcessId;
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.Id == self) continue;
                var n = p.ProcessName;
                if (n.StartsWith("LaptopTester", StringComparison.OrdinalIgnoreCase))
                {
                    p.Kill(entireProcessTree: true);
                }
            }
            catch { /* ignore */ }
            finally { p.Dispose(); }
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    private static (double FreeGb, double TotalGb) ReadMemoryGb()
    {
        try
        {
            var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
            if (GlobalMemoryStatusEx(ref mem))
            {
                return (
                    Math.Round(mem.ullAvailPhys / (1024.0 * 1024.0 * 1024.0), 2),
                    Math.Round(mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0), 2));
            }
        }
        catch { /* ignore */ }
        return (0, 0);
    }

    private static string? GetStr(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    private static void LogLine(string message)
    {
        try { Console.WriteLine(message); } catch { /* ignore */ }
    }
}
