using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using LibreHardwareMonitor.Hardware;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Advanced CPU throttle detection using LibreHardwareMonitor + WMI + Performance Counters.
/// 4-phase approach: Idle Check → Mini Stress → Recovery → OS/Software Check.
/// Detects all major throttle types including BD PROCHOT permanent lock.
/// </summary>
public class CpuThrottleCheckService : ICpuThrottleCheckService
{
    private readonly Computer _computer;
    private readonly ILocalizationService? _loc;
    private readonly UserModeCpuFrequencyReader _freqReader = new();
    private bool _isInitialized;

    // Thresholds (based on ThrottleStop/HWiNFO best practices)
    private const float IDLE_CLOCK_ABNORMAL_PERCENT = 40f;   // <40% of effective max at idle = abnormal
    private const float CLOCK_DROP_MINOR = 10f;               // >10% drop = minor throttle
    private const float CLOCK_DROP_MODERATE = 20f;             // >20% drop = moderate
    private const float CLOCK_DROP_SEVERE = 35f;               // >35% drop = severe
    private const float CLOCK_DROP_CRITICAL = 50f;             // >50% drop = critical / locked
    private const float THERMAL_THROTTLE_TEMP = 90f;           // >90°C likely thermal throttle
    private const float BD_PROCHOT_CLOCK_THRESHOLD = 800f;     // <800 MHz under stress = BD PROCHOT suspect
    private const float BD_PROCHOT_IDLE_THRESHOLD = 600f;      // <600 MHz at idle with low temp = suspicious
    private const float RECOVERY_TIMEOUT_SECONDS = 5f;
    private const int RECOVERY_COOLDOWN_SAMPLES = 3;          // 1.5s cooldown before re-boost probe
    private const int STRESS_DURATION_SECONDS = 10;
    private const int IDLE_SAMPLE_COUNT = 4;
    private const int SAMPLE_INTERVAL_MS = 500;
    private const int WARMUP_SAMPLES_TO_SKIP = 4;             // Skip first 4 samples (2s) for turbo warmup
    private const int TRAILING_WINDOW_SAMPLES = 4;            // Trailing mean window for ClockDropPercent

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);

    private string L(string key) => _loc?.Get(key) ?? key;
    private string Lf(string key, params object[] args)
    {
        var fmt = L(key);
        try { return string.Format(fmt, args); }
        catch { return fmt; }
    }

    /// <summary>
    /// Single source of truth for quick clock-vs-temperature throttle verdicts
    /// inside running tests (stress loop, temperature monitor). Temperature-
    /// gated severity tiers; the full 4-phase analysis stays in
    /// <see cref="RunFullCheckAsync"/>. Replaces the per-service naive
    /// "clock dropped >15% from peak" copies.
    /// </summary>
    public static (bool IsThrottling, string Severity, string? Warning) EvaluateQuickThrottle(
        float referenceClockMhz, float currentClockMhz, float cpuTempC)
    {
        if (referenceClockMhz <= 0 || currentClockMhz <= 0)
            return (false, "Unknown", null);

        var ratio = currentClockMhz / referenceClockMhz;

        // Case 1: Severe throttling — clock dropped >40% AND temp >85°C
        if (ratio < 0.6 && cpuTempC > 85)
            return (true, "Severe",
                $"⚠️ SEVERE thermal throttling: CPU at {currentClockMhz:F0}MHz ({ratio:P0} of {referenceClockMhz:F0}MHz base) while temp is {cpuTempC:F0}°C — cooling system likely failing");

        // Case 2: Moderate throttling — clock dropped >20% AND temp >90°C
        if (ratio < 0.8 && cpuTempC > 90)
            return (true, "Moderate",
                $"⚠️ Thermal throttling: CPU at {currentClockMhz:F0}MHz ({ratio:P0} of base) at {cpuTempC:F0}°C — thermal paste may need replacement");

        // Case 3: Light throttling — clock dropped >15% AND temp >95°C
        if (ratio < 0.85 && cpuTempC > 95)
            return (true, "Light",
                $"ℹ️ CPU slightly throttling at {cpuTempC:F0}°C — consider cleaning vents and fans");

        // Case 4: Very high temp but no significant clock drop yet
        if (cpuTempC > 95 && ratio >= 0.85)
            return (false, "Warning",
                $"ℹ️ CPU temperature critical ({cpuTempC:F0}°C) but not throttling yet — monitor closely");

        return (false, "Normal", null);
    }

    public CpuThrottleCheckService(ILocalizationService? localization = null)
    {
        _loc = localization;
        _computer = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = false,
            IsMotherboardEnabled = true
        };
    }

    private void EnsureInitialized()
    {
        if (!HardwareSensorPolicy.LegacyKernelSensorsEnabled)
            return;

        if (!_isInitialized)
        {
            try
            {
                _computer.Open();
                _isInitialized = true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[CpuThrottleCheck] Failed to open hardware monitor: {ex.Message}");
            }
        }
    }

    public async Task<CpuThrottleReport> RunFullCheckAsync(
        IProgress<ThrottleCheckProgress>? progress = null,
        CancellationToken ct = default)
    {
        EnsureInitialized();
        var report = new CpuThrottleReport();
        var sw = Stopwatch.StartNew();
        var timeline = new List<ClockSample>();

        // === Detect battery vs AC (kernel32 GetSystemPowerStatus — no System.Windows.Forms) ===
        try
        {
            if (OperatingSystem.IsWindows() && GetSystemPowerStatus(out var powerStatus))
            {
                report.IsOnBattery = powerStatus.ACLineStatus == 0;
            }
            else
            {
                report.IsOnBattery = false;
            }
        }
        catch { report.IsOnBattery = false; }

        // === Get CPU Identity from WMI ===
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name, MaxClockSpeed, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor");
            using var cpuResults = searcher.Get();
            foreach (ManagementObject obj in cpuResults)
            {
                using (obj)
                {
                    report.CpuName = obj["Name"]?.ToString()?.Trim() ?? "Unknown";
                    report.SpecMaxClockMHz = Convert.ToUInt32(obj["MaxClockSpeed"] ?? 0);
                    report.CoreCount = Convert.ToInt32(obj["NumberOfCores"] ?? 0);
                    report.LogicalProcessors = Convert.ToInt32(obj["NumberOfLogicalProcessors"] ?? 0);
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[CpuThrottleCheck] WMI CPU info error: {ex.Message}");
            report.CoreCount = Environment.ProcessorCount;
            report.LogicalProcessors = Environment.ProcessorCount;
        }

        // === Sensor / Counter Availability Pre-Check ===
        // Check before running the 25s stress test so unsupported hardware (VMs / ARM / missing counters)
        // fails fast without burning 25 seconds of CPU.
        _freqReader.Prime(report.SpecMaxClockMHz);
        bool hasUserModeFreq = false;
        if (!_isInitialized && _freqReader.IsAvailable)
        {
            await Task.Delay(150, ct);
            var probeClock = _freqReader.ReadClockMHz(report.SpecMaxClockMHz);
            hasUserModeFreq = probeClock > 0;
        }

        if (!_isInitialized && !hasUserModeFreq)
        {
            report.SensorDataAvailable = false;
            await CheckOsThrottlingAsync(report, ct);
            report.TestDurationSeconds = sw.Elapsed.TotalSeconds;
            AnalyzeAndVerdict(report);
            progress?.Report(new ThrottleCheckProgress
            {
                Phase = "Complete",
                Percent = 100,
                Message = report.Verdict
            });
            return report;
        }

        // ============================================================
        // PHASE 1: IDLE ANALYSIS (3 seconds)
        // ============================================================
        progress?.Report(new ThrottleCheckProgress
        {
            Phase = "Idle Analysis",
            Percent = 5,
            Message = "Đang phân tích xung nhịp ở trạng thái nghỉ..."
        });

        var idleClocks = new List<float>();
        var idleTemps = new List<float>();

        for (int i = 0; i < IDLE_SAMPLE_COUNT; i++)
        {
            ct.ThrowIfCancellationRequested();
            await Task.Delay(SAMPLE_INTERVAL_MS, ct);

            var (clock, temp) = GetCpuSnapshot(report.SpecMaxClockMHz);
            if (clock > 0) idleClocks.Add(clock);
            if (temp > 0) idleTemps.Add(temp);

            timeline.Add(new ClockSample
            {
                TimestampSeconds = sw.Elapsed.TotalSeconds,
                ClockMHz = clock,
                TempC = temp,
                Phase = "Idle"
            });

            progress?.Report(new ThrottleCheckProgress
            {
                Phase = "Idle Analysis",
                Percent = 5 + (i * 3),
                Message = $"Idle: {clock:F0} MHz | {temp:F0}°C",
                CurrentClockMHz = clock,
                CurrentTempC = temp
            });
        }

        report.IdleClockMHz = idleClocks.Count > 0 ? idleClocks.Average() : 0;
        report.IdleTempC = idleTemps.Count > 0 ? idleTemps.Average() : 0;

        // ============================================================
        // PHASE 2: MINI STRESS TEST (12 seconds)
        // ============================================================
        progress?.Report(new ThrottleCheckProgress
        {
            Phase = "Stress Test",
            Percent = 25,
            Message = "Đang chạy stress test ngắn để phát hiện throttle..."
        });

        float peakClock = 0, peakTemp = 0;
        float endClock = 0, endTemp = 0;
        var stressEnd = DateTime.Now.AddSeconds(STRESS_DURATION_SECONDS);
        var stressCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        long iterations = 0;
        var stressClocks = new List<float>();

        var stressTasks = new List<Task>();
        try
        {
            // Stress all cores
            for (int core = 0; core < Environment.ProcessorCount; core++)
            {
                stressTasks.Add(Task.Run(() =>
                {
                    while (!stressCts.Token.IsCancellationRequested && DateTime.Now < stressEnd)
                    {
                        // Heavy math to load CPU
                        double x = 1.0;
                        for (int j = 0; j < 100_000; j++)
                            x = Math.Sin(x) * Math.Cos(x) + Math.Sqrt(Math.Abs(x) + 1.0);
                        Interlocked.Increment(ref iterations);
                    }
                }, stressCts.Token));
            }

            // Monitor during stress
            int stressSamples = 0;
            while (!ct.IsCancellationRequested && DateTime.Now < stressEnd)
            {
                await Task.Delay(SAMPLE_INTERVAL_MS, ct);
                var (clock, temp) = GetCpuSnapshot(report.SpecMaxClockMHz);

                if (clock > peakClock) peakClock = clock;
                if (temp > peakTemp) peakTemp = temp;
                endClock = clock;
                endTemp = temp;
                stressSamples++;

                // Collect clocks for sustained average (skip warmup samples)
                if (clock > 0) stressClocks.Add(clock);

                timeline.Add(new ClockSample
                {
                    TimestampSeconds = sw.Elapsed.TotalSeconds,
                    ClockMHz = clock,
                    TempC = temp,
                    Phase = "Stress"
                });

                var pct = 25 + (int)((DateTime.Now - stressEnd.AddSeconds(-STRESS_DURATION_SECONDS)).TotalSeconds
                                      / STRESS_DURATION_SECONDS * 40);
                progress?.Report(new ThrottleCheckProgress
                {
                    Phase = "Stress Test",
                    Percent = Math.Clamp(pct, 25, 65),
                    Message = $"Stress: {clock:F0} MHz | {temp:F0}°C | Peak: {peakClock:F0} MHz",
                    CurrentClockMHz = clock,
                    CurrentTempC = temp
                });
            }
        }
        finally
        {
            stressCts.Cancel();
            try { await Task.WhenAll(stressTasks); }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Debug.WriteLine($"[CpuThrottleCheck] Stress error: {ex.Message}"); }
            finally { stressCts.Dispose(); }
        }
        ct.ThrowIfCancellationRequested();

        // FIX C3: Calculate sustained clock by skipping warmup turbo samples,
        // and use trailing window mean for endClock to avoid single-sample noise.
        var (sustainedClock, trailingEndClock, clockDropPercent) =
            ComputeClockMetrics(stressClocks, WARMUP_SAMPLES_TO_SKIP, TRAILING_WINDOW_SAMPLES);
        if (sustainedClock <= 0) sustainedClock = peakClock;
        if (trailingEndClock <= 0) trailingEndClock = endClock;

        report.StressPeakClockMHz = peakClock;
        report.StressSustainedClockMHz = sustainedClock;
        report.StressEndClockMHz = trailingEndClock;
        report.StressPeakTempC = peakTemp;
        report.StressEndTempC = endTemp;
        report.ClockDropPercent = clockDropPercent;

        // FIX C1: Use effective max = max(WMI spec, observed peak) for correct % calculations
        // WMI MaxClockSpeed returns BASE clock, not turbo. Peak observed is closer to real max.
        report.EffectiveMaxClockMHz = Math.Max(report.SpecMaxClockMHz, peakClock);
        report.ClockVsSpecPercent = report.EffectiveMaxClockMHz > 0
            ? (peakClock / report.EffectiveMaxClockMHz) * 100f : 0;

        // FIX C1: Recalculate idle percent using effective max
        report.IdleClockPercent = report.EffectiveMaxClockMHz > 0
            ? (report.IdleClockMHz / report.EffectiveMaxClockMHz) * 100f
            : 0;
        report.IdleClockAbnormal = report.IdleClockPercent < IDLE_CLOCK_ABNORMAL_PERCENT
                                   && report.IdleClockMHz > 0;

        // Detect sensor unavailability: if ALL phase readings are 0, sensors didn't work
        bool hasAnyClockReading = idleClocks.Any(c => c > 0) || stressClocks.Any(c => c > 0);
        report.SensorDataAvailable = hasAnyClockReading;

        // ============================================================
        // PHASE 3: RECOVERY ANALYSIS (cooldown + brief re-boost probe)
        // ============================================================
        progress?.Report(new ThrottleCheckProgress
        {
            Phase = "Recovery",
            Percent = 70,
            Message = "Đang kiểm tra khả năng phục hồi xung nhịp..."
        });

        var recoveryStart = DateTime.Now;
        float recoveryClock = 0;
        float recoveryTemp = 0;
        bool recovered = false;
        float normalThreshold = ComputeRecoveryThreshold(
            report.EffectiveMaxClockMHz, report.SpecMaxClockMHz, sustainedClock);

        // Step 3a: Brief cooldown so thermals begin settling before testing re-boost
        for (int c = 0; c < RECOVERY_COOLDOWN_SAMPLES && !ct.IsCancellationRequested; c++)
        {
            await Task.Delay(SAMPLE_INTERVAL_MS, ct);
            (recoveryClock, recoveryTemp) = GetCpuSnapshot(report.SpecMaxClockMHz);
            timeline.Add(new ClockSample
            {
                TimestampSeconds = sw.Elapsed.TotalSeconds,
                ClockMHz = recoveryClock,
                TempC = recoveryTemp,
                Phase = "Recovery"
            });

            if (recoveryClock >= normalThreshold)
            {
                recovered = true;
                break;
            }
        }

        // Step 3b: If CPU naturally dropped to idle C-states during cooldown, run a brief
        // 1-thread re-boost verification probe to confirm P-states recover on demand.
        if (!recovered && !ct.IsCancellationRequested)
        {
            using var probeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            var probeTask = Task.Run(() =>
            {
                double x = 1.0;
                while (!probeCts.Token.IsCancellationRequested)
                {
                    for (int j = 0; j < 50_000; j++)
                        x = Math.Sin(x) * Math.Cos(x) + Math.Sqrt(Math.Abs(x) + 1.0);
                }
            }, probeCts.Token);

            try
            {
                while (!ct.IsCancellationRequested
                       && (DateTime.Now - recoveryStart).TotalSeconds < RECOVERY_TIMEOUT_SECONDS)
                {
                    await Task.Delay(SAMPLE_INTERVAL_MS, ct);
                    (recoveryClock, recoveryTemp) = GetCpuSnapshot(report.SpecMaxClockMHz);

                    timeline.Add(new ClockSample
                    {
                        TimestampSeconds = sw.Elapsed.TotalSeconds,
                        ClockMHz = recoveryClock,
                        TempC = recoveryTemp,
                        Phase = "Recovery"
                    });

                    if (recoveryClock >= normalThreshold)
                    {
                        recovered = true;
                        break;
                    }

                    var rpct = 70 + (int)(((DateTime.Now - recoveryStart).TotalSeconds / RECOVERY_TIMEOUT_SECONDS) * 15);
                    progress?.Report(new ThrottleCheckProgress
                    {
                        Phase = "Recovery",
                        Percent = Math.Clamp(rpct, 70, 85),
                        Message = $"Recovery: {recoveryClock:F0} MHz | {recoveryTemp:F0}°C",
                        CurrentClockMHz = recoveryClock,
                        CurrentTempC = recoveryTemp
                    });
                }
            }
            finally
            {
                probeCts.Cancel();
                try { await probeTask; }
                catch (OperationCanceledException) { }
            }
        }

        report.RecoveryClockMHz = recoveryClock;
        report.RecoveryTempC = recoveryTemp;
        report.RecoveryTimeSeconds = (float)(DateTime.Now - recoveryStart).TotalSeconds;
        report.RecoveredToNormal = recovered;

        // ============================================================
        // PHASE 4: OS / SOFTWARE CHECK
        // ============================================================
        progress?.Report(new ThrottleCheckProgress
        {
            Phase = "OS Check",
            Percent = 88,
            Message = "Đang kiểm tra cài đặt nguồn Windows..."
        });

        await CheckOsThrottlingAsync(report, ct);

        // ============================================================
        // ANALYSIS & VERDICT
        // ============================================================
        progress?.Report(new ThrottleCheckProgress
        {
            Phase = "Analysis",
            Percent = 95,
            Message = "Đang phân tích kết quả..."
        });

        report.ClockTimeline = timeline;
        report.TestDurationSeconds = sw.Elapsed.TotalSeconds;
        AnalyzeAndVerdict(report);

        progress?.Report(new ThrottleCheckProgress
        {
            Phase = "Complete",
            Percent = 100,
            Message = report.Verdict,
            CurrentClockMHz = recoveryClock,
            CurrentTempC = recoveryTemp
        });

        return report;
    }

    #region Hardware Monitoring Helpers

    /// <summary>
    /// FIX W3: Single hw.Update() per sample to ensure clock &amp; temp are synchronized.
    /// Falls back to user-mode PerformanceCounter + WMI thermal zone when kernel drivers are disabled.
    /// </summary>
    private (float maxCoreClock, float packageTemp) GetCpuSnapshot(uint specMaxClockMHz = 0)
    {
        try
        {
            float maxClock = 0;
            float packageTemp = 0, coreTemp = 0;

            if (_isInitialized)
            {
                foreach (var hw in _computer.Hardware)
                {
                    if (hw.HardwareType == HardwareType.Cpu)
                    {
                        hw.Update(); // Single update for both clock & temp

                        foreach (var sensor in hw.Sensors)
                        {
                            if (!sensor.Value.HasValue) continue;

                            if (sensor.SensorType == SensorType.Clock
                                && sensor.Name.Contains("Core")
                                && !sensor.Name.Contains("Bus"))
                            {
                                if (sensor.Value.Value > maxClock)
                                    maxClock = sensor.Value.Value;
                            }
                            else if (sensor.SensorType == SensorType.Temperature)
                            {
                                if (sensor.Name.Contains("Package"))
                                    packageTemp = sensor.Value.Value;
                                else if (sensor.Name.Contains("Core") && sensor.Value.Value > coreTemp)
                                    coreTemp = sensor.Value.Value;
                            }
                        }
                        break; // Only process first CPU
                    }
                }
            }

            if (maxClock <= 0)
                maxClock = _freqReader.ReadClockMHz(specMaxClockMHz);

            float temp = packageTemp > 0 ? packageTemp : coreTemp;
            if (temp <= 0)
                temp = TemperatureService.TryReadCpuTempFromWmi();

            return (maxClock, temp);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[CpuThrottleCheck] GetCpuSnapshot error: {ex.Message}");
            return (0, 0);
        }
    }

    #endregion

    #region OS Throttling Check

    private async Task CheckOsThrottlingAsync(CpuThrottleReport report, CancellationToken ct)
    {
        await Task.Run(() =>
        {
            try
            {
                // Check Windows Power Plan
                using var planSearcher = new ManagementObjectSearcher(
                    "root\\cimv2\\power", "SELECT ElementName, IsActive FROM Win32_PowerPlan WHERE IsActive = TRUE");
                using var planResults = planSearcher.Get();
                foreach (ManagementObject obj in planResults)
                {
                    using (obj)
                    {
                        report.PowerPlan = obj["ElementName"]?.ToString() ?? "Unknown";
                        break;
                    }
                }
            }
            catch
            {
                report.PowerPlan = "Unable to detect";
            }

            // Prefer actual Power Plan Maximum Processor State (PROCTHROTTLEMAX) over
            // PerformanceCounter "% of Maximum Frequency" which reports dynamic P-state ceiling.
            int? maxStatePercent = QueryPowerPlanMaxProcessorStatePercent(report.IsOnBattery);
            if (maxStatePercent is int pct)
            {
                report.MaxProcessorStatePercent = pct;
                report.OsThrottlingDetected = pct < 95;
                return;
            }

            try
            {
                using var perfCounter = new PerformanceCounter(
                    "Processor Information", "% of Maximum Frequency", "_Total");
                _ = perfCounter.NextValue();
                System.Threading.Thread.Sleep(100);
                var maxFreqPercent = perfCounter.NextValue();
                if (maxFreqPercent > 0)
                {
                    report.MaxProcessorStatePercent = (int)maxFreqPercent;
                    report.OsThrottlingDetected = maxFreqPercent < 95;
                    return;
                }
            }
            catch
            {
                // Counter unavailable
            }

            report.MaxProcessorStatePercent = 100;
            report.OsThrottlingDetected = false;
        }, ct);
    }

    private static int? QueryPowerPlanMaxProcessorStatePercent(bool isOnBattery)
    {
        if (!OperatingSystem.IsWindows())
            return null;

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powercfg",
                // SUB_PROCESSOR PROCTHROTTLEMAX
                Arguments = "/query SCHEME_CURRENT 54533251-82be-4824-96c1-47b60b740d00 bc5038f7-23e0-4960-96da-33abaf5935ec",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var proc = Process.Start(psi);
            if (proc == null) return null;
            var output = proc.StandardOutput.ReadToEnd();
            if (!proc.WaitForExit(3000))
            {
                try { proc.Kill(entireProcessTree: true); } catch { /* ignore */ }
                return null;
            }
            return ParsePowerPlanProcessorMaxPercent(output, isOnBattery);
        }
        catch
        {
            return null;
        }
    }

    internal static int? ParsePowerPlanProcessorMaxPercent(string powercfgOutput, bool isOnBattery)
    {
        if (string.IsNullOrWhiteSpace(powercfgOutput))
            return null;

        // Language-agnostic: powercfg prints AC Power Setting Index first, then DC Power Setting Index.
        var matches = Regex.Matches(powercfgOutput, @":\s*0x([0-9a-fA-F]+)");
        if (matches.Count < 2)
            return null;

        var targetMatch = isOnBattery ? matches[^1] : matches[^2];
        if (int.TryParse(targetMatch.Groups[1].Value, System.Globalization.NumberStyles.HexNumber, null, out var pct))
            return Math.Clamp(pct, 0, 100);

        return null;
    }

    #endregion

    #region Analysis Engine

    private void AnalyzeAndVerdict(CpuThrottleReport report)
    {
        var issues = new List<ThrottleIssue>();

        // === Sensor Validation ===
        // If LibreHardwareMonitor couldn't read any data (e.g. Apple Silicon VM, ARM, unsupported CPU),
        // all clock readings will be 0. We MUST NOT say "normal" — report sensor failure instead.
        if (!report.SensorDataAvailable)
        {
            report.Issues = issues;
            report.IsThrottled = false;
            report.OverallSeverity = ThrottleSeverity.Normal;
            report.Verdict = L("cpuThrottle.issue.noSensor.verdict");
            return;
        }

        // FIX C2: BD PROCHOT / Permanent Clock Lock — tightened detection
        // Only flag if BOTH idle AND stress are locked at very low clocks.
        // Modern CPUs with SpeedStep/SpeedShift normally idle at 400-800 MHz.
        if (report.IdleClockMHz > 0 && report.IdleClockMHz < BD_PROCHOT_IDLE_THRESHOLD
            && report.IdleTempC < 70)
        {
            // Low clock + low temp at idle — check stress behavior to confirm
            if (report.StressPeakClockMHz < BD_PROCHOT_CLOCK_THRESHOLD
                && report.StressPeakClockMHz > 0)
            {
                // Cannot boost even under load = permanent lock
                issues.Add(new ThrottleIssue
                {
                    Type = ThrottleType.PermanentClockLock,
                    Severity = ThrottleSeverity.Critical,
                    Title = L("cpuThrottle.issue.lock.title"),
                    Description = Lf("cpuThrottle.issue.lock.desc",
                        report.StressPeakClockMHz, report.SpecMaxClockMHz, report.IdleTempC),
                    Recommendation = L("cpuThrottle.issue.lock.fix"),
                    Data = new Dictionary<string, object>
                    {
                        ["StressPeakClockMHz"] = report.StressPeakClockMHz,
                        ["SpecMaxMHz"] = report.SpecMaxClockMHz,
                        ["IdleTempC"] = report.IdleTempC
                    }
                });
            }
            // FIX C2: Only flag intermittent BD PROCHOT if idle is extremely low AND
            // there were sudden drops during stress (check timeline for dips below threshold)
            else if (HasSuddenClockDips(report.ClockTimeline, BD_PROCHOT_CLOCK_THRESHOLD))
            {
                issues.Add(new ThrottleIssue
                {
                    Type = ThrottleType.BdProchot,
                    Severity = ThrottleSeverity.Severe,
                    Title = L("cpuThrottle.issue.bdProchot.title"),
                    Description = Lf("cpuThrottle.issue.bdProchot.desc",
                        report.IdleClockMHz, BD_PROCHOT_CLOCK_THRESHOLD),
                    Recommendation = L("cpuThrottle.issue.bdProchot.fix"),
                    Data = new Dictionary<string, object>
                    {
                        ["IdleClockMHz"] = report.IdleClockMHz,
                        ["PeakClockMHz"] = report.StressPeakClockMHz
                    }
                });
            }
        }

        // === Check 2: Thermal Throttling ===
        // FIX W6: Only check thermal if temp >= threshold (exclusive with power limit)
        if (report.ClockDropPercent > CLOCK_DROP_MINOR && report.StressPeakTempC >= THERMAL_THROTTLE_TEMP)
        {
            var severity = report.ClockDropPercent switch
            {
                >= CLOCK_DROP_CRITICAL => ThrottleSeverity.Critical,
                >= CLOCK_DROP_SEVERE => ThrottleSeverity.Severe,
                >= CLOCK_DROP_MODERATE => ThrottleSeverity.Moderate,
                _ => ThrottleSeverity.Minor
            };

            issues.Add(new ThrottleIssue
            {
                Type = ThrottleType.ThermalThrottle,
                Severity = severity,
                Title = L("cpuThrottle.issue.thermal.title"),
                Description = Lf("cpuThrottle.issue.thermal.desc",
                    report.ClockDropPercent, report.StressSustainedClockMHz, report.StressEndClockMHz, report.StressPeakTempC),
                Recommendation = L("cpuThrottle.issue.thermal.fix"),
                Data = new Dictionary<string, object>
                {
                    ["SustainedClockMHz"] = report.StressSustainedClockMHz,
                    ["EndClockMHz"] = report.StressEndClockMHz,
                    ["DropPercent"] = report.ClockDropPercent,
                    ["PeakTempC"] = report.StressPeakTempC
                }
            });
        }

        // === Check 3: Power Limit Throttling ===
        // FIX W6: Only check power limit if temp is BELOW thermal threshold (mutually exclusive)
        if (report.ClockDropPercent > CLOCK_DROP_MINOR
            && report.StressPeakTempC < THERMAL_THROTTLE_TEMP
            && report.IdleClockMHz >= BD_PROCHOT_IDLE_THRESHOLD)
        {
            var severity = report.ClockDropPercent switch
            {
                >= CLOCK_DROP_SEVERE => ThrottleSeverity.Severe,
                >= CLOCK_DROP_MODERATE => ThrottleSeverity.Moderate,
                _ => ThrottleSeverity.Minor
            };

            var desc = Lf("cpuThrottle.issue.power.desc", report.ClockDropPercent, report.StressPeakTempC);

            // FIX W5: Annotate if on battery
            if (report.IsOnBattery)
            {
                desc += " " + L("cpuThrottle.issue.power.batteryNote");
                // Downgrade severity on battery — this is expected behavior
                if (severity > ThrottleSeverity.Minor)
                    severity = ThrottleSeverity.Minor;
            }

            issues.Add(new ThrottleIssue
            {
                Type = ThrottleType.PowerLimitThrottle,
                Severity = severity,
                Title = report.IsOnBattery
                    ? L("cpuThrottle.issue.power.titleBattery")
                    : L("cpuThrottle.issue.power.title"),
                Description = desc,
                Recommendation = report.IsOnBattery
                    ? L("cpuThrottle.issue.power.fixBattery")
                    : L("cpuThrottle.issue.power.fix"),
                Data = new Dictionary<string, object>
                {
                    ["DropPercent"] = report.ClockDropPercent,
                    ["TempAtDrop"] = report.StressPeakTempC,
                    ["IsOnBattery"] = report.IsOnBattery
                }
            });
        }

        // === Check 4: Clock never reaches spec ===
        // FIX C1: Use EffectiveMaxClockMHz (max of WMI base + observed peak) as reference
        // Only meaningful if WMI spec > observed peak (CPU can't reach its own base clock)
        if (report.SpecMaxClockMHz > 0
            && report.StressPeakClockMHz > 0
            && report.StressPeakClockMHz < report.SpecMaxClockMHz * 0.80f
            && !issues.Any(i => i.Type == ThrottleType.PermanentClockLock))
        {
            var achievedPercent = (report.StressPeakClockMHz / report.SpecMaxClockMHz) * 100f;
            issues.Add(new ThrottleIssue
            {
                Type = ThrottleType.CurrentEdpLimit,
                Severity = achievedPercent < 60 ? ThrottleSeverity.Severe : ThrottleSeverity.Moderate,
                Title = L("cpuThrottle.issue.clockSpec.title"),
                Description = Lf("cpuThrottle.issue.clockSpec.desc",
                    report.StressPeakClockMHz, achievedPercent, report.SpecMaxClockMHz),
                Recommendation = L("cpuThrottle.issue.clockSpec.fix"),
                Data = new Dictionary<string, object>
                {
                    ["PeakClockMHz"] = report.StressPeakClockMHz,
                    ["SpecMaxMHz"] = report.SpecMaxClockMHz,
                    ["AchievedPercent"] = achievedPercent
                }
            });
        }

        // === Check 5: OS/Software Throttling ===
        if (report.OsThrottlingDetected)
        {
            issues.Add(new ThrottleIssue
            {
                Type = ThrottleType.SoftwareOsThrottle,
                Severity = report.MaxProcessorStatePercent < 50
                    ? ThrottleSeverity.Severe : ThrottleSeverity.Minor,
                Title = L("cpuThrottle.issue.os.title"),
                Description = Lf("cpuThrottle.issue.os.desc",
                    report.MaxProcessorStatePercent, report.PowerPlan),
                Recommendation = L("cpuThrottle.issue.os.fix"),
                Data = new Dictionary<string, object>
                {
                    ["MaxProcessorPercent"] = report.MaxProcessorStatePercent,
                    ["PowerPlan"] = report.PowerPlan
                }
            });
        }

        // === Check 6: Slow Recovery ===
        // FIX W7: Use ThrottleType.SlowRecovery instead of ThermalThrottle
        if (!report.RecoveredToNormal && report.RecoveryTimeSeconds >= RECOVERY_TIMEOUT_SECONDS
            && report.ClockDropPercent > CLOCK_DROP_MINOR)
        {
            // Don't add if already have permanent lock
            if (!issues.Any(i => i.Type == ThrottleType.PermanentClockLock))
            {
                issues.Add(new ThrottleIssue
                {
                    Type = ThrottleType.SlowRecovery,
                    Severity = ThrottleSeverity.Moderate,
                    Title = L("cpuThrottle.issue.recovery.title"),
                    Description = Lf("cpuThrottle.issue.recovery.desc",
                        report.RecoveryTimeSeconds, report.RecoveryClockMHz),
                    Recommendation = L("cpuThrottle.issue.recovery.fix"),
                    Data = new Dictionary<string, object>
                    {
                        ["RecoveryClockMHz"] = report.RecoveryClockMHz,
                        ["RecoveryTimeS"] = report.RecoveryTimeSeconds
                    }
                });
            }
        }

        // === Build Verdict ===
        report.Issues = issues;
        report.IsThrottled = issues.Count > 0;
        report.OverallSeverity = issues.Count > 0
            ? issues.Max(i => i.Severity)
            : ThrottleSeverity.Normal;

        // FIX W5: Annotate verdict if on battery
        var batteryNote = report.IsOnBattery ? " " + L("cpuThrottle.verdict.batteryNote") : "";

        report.Verdict = report.OverallSeverity switch
        {
            ThrottleSeverity.Critical => L("cpuThrottle.verdict.critical") + batteryNote,
            ThrottleSeverity.Severe => Lf("cpuThrottle.verdict.severe", report.ClockDropPercent) + batteryNote,
            ThrottleSeverity.Moderate => Lf("cpuThrottle.verdict.moderate", report.ClockDropPercent) + batteryNote,
            ThrottleSeverity.Minor => Lf("cpuThrottle.verdict.minor", report.ClockDropPercent) + batteryNote,
            _ => L("cpuThrottle.verdict.normal") + batteryNote
        };
    }

    internal static (float SustainedClockMHz, float TrailingEndClockMHz, float ClockDropPercent) ComputeClockMetrics(
        IReadOnlyList<float> stressClocks,
        int warmupSkip = WARMUP_SAMPLES_TO_SKIP,
        int trailingWindow = TRAILING_WINDOW_SAMPLES)
    {
        if (stressClocks == null || stressClocks.Count == 0)
            return (0, 0, 0);

        var sustainedSamples = stressClocks.Count > warmupSkip
            ? stressClocks.Skip(warmupSkip).ToList()
            : stressClocks.ToList();

        float sustainedClock = sustainedSamples.Count > 0 ? sustainedSamples.Average() : 0;
        int takeCount = Math.Min(Math.Max(1, trailingWindow), sustainedSamples.Count);
        float trailingEndClock = takeCount > 0
            ? sustainedSamples.Skip(sustainedSamples.Count - takeCount).Average()
            : 0;

        float dropPercent = sustainedClock > 0
            ? Math.Max(0f, ((sustainedClock - trailingEndClock) / sustainedClock) * 100f)
            : 0f;

        return (sustainedClock, trailingEndClock, dropPercent);
    }

    internal static float ComputeRecoveryThreshold(
        float effectiveMaxClockMHz, uint specMaxClockMHz, float sustainedClockMHz)
    {
        if (specMaxClockMHz > 0 && sustainedClockMHz > 0)
        {
            return Math.Min(specMaxClockMHz * 0.85f, Math.Max(sustainedClockMHz * 0.85f, effectiveMaxClockMHz * 0.65f));
        }

        if (effectiveMaxClockMHz > 0)
            return effectiveMaxClockMHz * 0.70f;

        return sustainedClockMHz * 0.85f;
    }

    /// <summary>
    /// Detect sudden clock dips in timeline (BD PROCHOT intermittent pattern).
    /// Returns true if there are stress-phase samples that dipped below threshold.
    /// </summary>
    private static bool HasSuddenClockDips(List<ClockSample> timeline, float threshold)
    {
        var stressSamples = timeline.Where(s => s.Phase == "Stress" && s.ClockMHz > 0).ToList();
        if (stressSamples.Count < 3) return false;

        // Check if any stress sample dipped below threshold while others were above
        var aboveCount = stressSamples.Count(s => s.ClockMHz >= threshold);
        var belowCount = stressSamples.Count(s => s.ClockMHz < threshold);

        // Intermittent = some above, some below (not all below = permanent lock, handled separately)
        return belowCount > 0 && aboveCount > 0;
    }

    #endregion

    public void Dispose()
    {
        _freqReader.Dispose();
        if (_isInitialized)
        {
            try { _computer.Close(); }
            catch (Exception ex) { Debug.WriteLine($"[CpuThrottleCheck] Computer.Close failed: {ex.Message}"); }
        }
    }
}
