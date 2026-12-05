using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Win32;

namespace LaptopTesterPro.Core.Services;

public partial class BatteryTestService
{
    /// <summary>
    /// Battery Stress Test - Simulates office workload to measure actual battery runtime
    /// Inspired by: https://github.com/duyluandethuong/laptop_battery_test
    /// </summary>
    public async Task StartStressTestAsync(BatteryStressTestConfig config, Action<BatteryStressTestProgress> onProgress, CancellationToken ct = default)
    {
        // Debug logging
        System.Diagnostics.Debug.WriteLine($"[BatteryTestService] StartStressTestAsync ENTERED");

        // Race condition guard
        if (!await _testLock.WaitAsync(0, ct))
        {
            throw new InvalidOperationException("A stress test is already running.");
        }

        try
        {
            var startTime = DateTime.Now;
            var log = new List<BatteryStressLogEntry>();
            var wattageHistory = new List<double>();
            var tempFiles = new List<string>();
            
            GetSystemPowerStatus(out var initialStatus);
            var startCharge = BatteryHealthMath.SanitizeChargePercent(initialStatus.BatteryLifePercent);
            System.Diagnostics.Debug.WriteLine($"[BatteryTestService] startCharge={startCharge}");

            // Pre-test guard: known charge % and at least 30% for meaningful results
            if (!BatteryHealthMath.IsKnownChargePercent(startCharge))
            {
                throw new InvalidOperationException("Battery charge level unknown. Cannot start stress test.");
            }
            if (startCharge < 30)
            {
                throw new InvalidOperationException($"Battery too low ({startCharge}%). Need at least 30% for accurate stress test results.");
            }

            // Save and configure system settings via SystemSettingsManager
            _settingsManager.SaveSystemSettings();
            _settingsManager.RunPowercfgQuery("/setactive 381b4222-f694-41f0-9685-ff5bb260df2e");
            _settingsManager.RunPowercfgQuery("/change standby-timeout-dc 0");
            _settingsManager.RunPowercfgQuery("/change monitor-timeout-dc 0");
            
            try
            {
                using var searcher = new ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods");
                foreach (ManagementObject queryObj in searcher.Get())
                {
                    queryObj.InvokeMethod("WmiSetBrightness", new object[] { uint.MaxValue, 75 });
                    break;
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[BatteryTestService] Set brightness 75% failed: {ex.Message}"); }

            _settingsManager.MuteSystemVolume();

            _isStressTestRunning = true;
            // Force fresh WMI samples at stress start
            _lastDischargeWmiUtc = DateTime.MinValue;
            _lastFullChargeWmiUtc = DateTime.MinValue;
            _cachedFullChargeMWh = 0;
            while (_workloadService.WorkloadMessages.TryDequeue(out _)) { }
            var currentTask = _localization.Get("battery.starting");
            
            // Start stress threads based on config
            if (config.EnableCpuLoad)
            {
                _stressHelper.StartCpuStress(config.CpuLoadPercent, ct);
                currentTask = "CPU Load";
            }
            if (config.EnableMemoryLoad)
            {
                _stressHelper.StartMemoryStress(ct);
                currentTask = "Memory Load";
            }

            // Start real app workloads — SEQUENTIAL, matching Duy Luân's original:
            //   while True:
            //     run_browser_test()
            //     run_office_test()
            //     run_youtube_test()
            var workloadTasks = new List<Task>();
            
            // Log which workloads are enabled
            _workloadService.WorkloadMessages.Enqueue($"[Config] Browser={config.EnableBrowserTest}, Office={config.EnableOfficeTest}, YouTube={config.EnableYouTubeTest}, CPU={config.EnableCpuLoad}, Memory={config.EnableMemoryLoad}");
            
            // Debug: log active workloads
            System.Diagnostics.Debug.WriteLine($"[BatteryTestService] Browser={config.EnableBrowserTest}, Office={config.EnableOfficeTest}, YouTube={config.EnableYouTubeTest}");
            
            // Run workloads sequentially in a single task (Browser → Office → YouTube → repeat)
            // This matches the original Python implementation's execution model
            workloadTasks.Add(_workloadService.RunSequentialWorkloadLoopAsync(config, () => _isStressTestRunning, ct));
            currentTask = "Workload";

            var taskNames = new List<string>();
            if (config.EnableCpuLoad) taskNames.Add("CPU");
            if (config.EnableMemoryLoad) taskNames.Add("RAM");
            if (config.EnableBrowserTest) taskNames.Add("Browser");
            if (config.EnableOfficeTest) taskNames.Add("Office");
            if (config.EnableYouTubeTest) taskNames.Add("YouTube");
            
            var taskIndex = 0;

            try
            {
                // Send initial progress immediately so UI updates from "Đang tính..." right away
                {
                    GetSystemPowerStatus(out var initStatus);
                    var initCharge = BatteryHealthMath.SanitizeChargePercent(initStatus.BatteryLifePercent);
                    if (initCharge < 0) initCharge = startCharge;
                    // Quick rough estimate while no measurement exists yet:
                    // real FullChargeCapacity when available, else assume 50Wh
                    // (flagged as rough so the UI never presents it as measured).
                    double quickCapMWh = 50000;
                    bool quickCapKnown = false;
                    try
                    {
                        using var qs = new ManagementObjectSearcher("SELECT FullChargeCapacity FROM Win32_Battery");
                        foreach (var d in qs.Get().Cast<ManagementObject>())
                        {
                            var v = Convert.ToDouble(d["FullChargeCapacity"] ?? 0);
                            if (v > 0) { quickCapMWh = v; quickCapKnown = true; }
                        }
                    }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[BatteryTestService] Quick FullChargeCapacity query failed: {ex.Message}"); }
                    var quickWh = quickCapMWh / 1000.0;
                    var quickTotal = TimeSpan.FromHours(quickWh / 17.5);
                    var quickRemaining = TimeSpan.FromHours(quickWh * initCharge / 100.0 / 17.5);

                    var initProgress = new BatteryStressTestProgress(
                        startTime, DateTime.Now, TimeSpan.Zero, startCharge, initCharge, 0,
                        0, 0, quickTotal, quickRemaining, currentTask, new List<BatteryStressLogEntry>(),
                        RuntimeIsRoughEstimate: !quickCapKnown);
                    onProgress(initProgress);
                }

                while (!ct.IsCancellationRequested)
                {
                    GetSystemPowerStatus(out var status);
                    var currentCharge = BatteryHealthMath.SanitizeChargePercent(status.BatteryLifePercent);
                    if (currentCharge < 0) currentCharge = startCharge; // skip unknown samples
                    var currentTime = DateTime.Now;
                    var elapsed = currentTime - startTime;
                    var drainedPercent = startCharge - currentCharge;

                    // WMI wattage throttled (~5s); capacity cache 30s — not every loop tick
                    double wattage = await GetDischargeWattageThrottledAsync(ct).ConfigureAwait(false);

                    // Fallback: estimate wattage from capacity drop over time
                    if (wattage < 0.1 && drainedPercent > 0 && elapsed.TotalHours > 0)
                    {
                        var capMWhFallback1 = await GetBatteryFullChargedCapacityMWhAsync(ct).ConfigureAwait(false);
                        if (capMWhFallback1 > 0)
                        {
                            var drainedWh = capMWhFallback1 * drainedPercent / 100.0 / 1000.0;
                            wattage = drainedWh / elapsed.TotalHours;
                        }
                    }

                    // Fallback: estimate from Windows BatteryLifeTime API
                    if (wattage < 0.1 && status.BatteryLifeTime != 0xFFFFFFFF && status.BatteryLifeTime > 0)
                    {
                        var capMWhFallback2 = await GetBatteryFullChargedCapacityMWhAsync(ct).ConfigureAwait(false);
                        if (capMWhFallback2 > 0)
                        {
                            var remainingWh = capMWhFallback2 * currentCharge / 100.0 / 1000.0;
                            var remainingHours = status.BatteryLifeTime / 3600.0;
                            if (remainingHours > 0)
                                wattage = remainingWh / remainingHours;
                        }
                    }

                    // Only add non-zero wattage to history for accurate averaging
                    if (wattage > 0.1)
                        wattageHistory.Add(wattage);
                    var avgWattage = wattageHistory.Count > 0 ? wattageHistory.Average() : wattage;

                    // Rotate task name for display
                    if (taskNames.Count > 0)
                    {
                        currentTask = taskNames[taskIndex % taskNames.Count];
                        taskIndex++;
                    }

                    // Drain workload messages into log entries so they appear in UI
                    while (_workloadService.WorkloadMessages.TryDequeue(out var msg))
                    {
                        log.Add(new BatteryStressLogEntry(DateTime.Now, currentCharge, wattage, msg));
                    }

                    // Log entry
                    var logEntry = new BatteryStressLogEntry(currentTime, currentCharge, wattage, currentTask);
                    log.Add(logEntry);

                    // Calculate estimated runtime — multiple strategies, best wins
                    // Strategy inspired by laptop_battery_test (Duy Luân): the original repo
                    // only logs battery % + timestamp, then calculates runtime from the log.
                    // We do the same but in real-time.
                    TimeSpan estimatedTotal = TimeSpan.Zero;
                    TimeSpan estimatedRemaining = TimeSpan.Zero;
                    
                    // Strategy 1 (most accurate): actual % drain rate over time
                    if (drainedPercent > 0 && elapsed.TotalMinutes > 1)
                    {
                        var drainRatePerMinute = drainedPercent / elapsed.TotalMinutes;
                        if (drainRatePerMinute > 0)
                        {
                            estimatedTotal = TimeSpan.FromMinutes(startCharge / drainRatePerMinute);
                            estimatedRemaining = TimeSpan.FromMinutes(currentCharge / drainRatePerMinute);
                        }
                    }
                    
                    // Strategy 2: wattage-based (if WMI returns real data)
                    if (estimatedTotal == TimeSpan.Zero && avgWattage > 0.5)
                    {
                        var capMWhStrategy2 = await GetBatteryFullChargedCapacityMWhAsync(ct).ConfigureAwait(false);
                        if (capMWhStrategy2 > 0)
                        {
                            var capacityWh = capMWhStrategy2 / 1000.0;
                            var runtimeHours = capacityWh / avgWattage;
                            if (runtimeHours > 0 && runtimeHours < 24)
                            {
                                estimatedTotal = TimeSpan.FromHours(runtimeHours);
                                estimatedRemaining = TimeSpan.FromHours(
                                    capacityWh * currentCharge / 100.0 / avgWattage);
                            }
                        }
                    }
                    
                    // Strategy 3: Windows API BatteryLifeTime
                    if (estimatedTotal == TimeSpan.Zero && 
                        status.BatteryLifeTime != 0xFFFFFFFF && status.BatteryLifeTime > 0)
                    {
                        estimatedRemaining = TimeSpan.FromSeconds(status.BatteryLifeTime);
                        if (currentCharge > 0)
                        {
                            estimatedTotal = TimeSpan.FromSeconds(status.BatteryLifeTime * 100.0 / currentCharge);
                        }
                    }
                    
                    // Strategy 4 (last resort): capacity-based rough estimate
                    // Many laptops don't report wattage via WMI and BatteryLifeTime may be
                    // unavailable early on. Use known capacity + typical power draw to give
                    // the user *something* instead of "Đang tính..." forever.
                    bool roughEstimate = false;
                    if (estimatedTotal == TimeSpan.Zero)
                    {
                        double capacityMWh = 0;

                        // Try root\wmi first (more accurate)
                        capacityMWh = await GetBatteryFullChargedCapacityMWhAsync(ct).ConfigureAwait(false);

                        // Fallback: try Win32_Battery (standard WMI, always available)
                        if (capacityMWh <= 0)
                        {
                            try
                            {
                                using var batSearcher = new ManagementObjectSearcher("SELECT FullChargeCapacity FROM Win32_Battery");
                                foreach (var data in batSearcher.Get().Cast<ManagementObject>())
                                {
                                    capacityMWh = Convert.ToDouble(data["FullChargeCapacity"] ?? 0);
                                }
                            }
                            catch (Exception ex) { Debug.WriteLine($"[BatteryTestService] Win32_Battery FullChargeCapacity query failed: {ex.Message}"); }
                        }

                        // Last resort: assume typical 50Wh laptop battery — flagged so
                        // the UI shows this as an assumption, not a measurement.
                        if (capacityMWh <= 0)
                        {
                            capacityMWh = 50000; // 50Wh in mWh
                            roughEstimate = true;
                        }
                        
                        // Typical laptop power draw under mixed workload: ~15-20W
                        const double typicalPowerW = 17.5;
                        var capacityWh = capacityMWh / 1000.0;
                        var runtimeHours = capacityWh / typicalPowerW;
                        if (runtimeHours > 0 && runtimeHours < 24)
                        {
                            estimatedTotal = TimeSpan.FromHours(runtimeHours);
                            estimatedRemaining = TimeSpan.FromHours(
                                capacityWh * currentCharge / 100.0 / typicalPowerW);
                        }
                    }

                    // SAFETY NET: if all strategies failed, force a rough estimate
                    // This should never happen after Strategy 4, but just in case
                    if (estimatedTotal == TimeSpan.Zero && currentCharge > 0)
                    {
                        // Assume 50Wh battery, 17.5W typical draw → ~2.86h total
                        roughEstimate = true;
                        estimatedTotal = TimeSpan.FromHours(2.86);
                        estimatedRemaining = TimeSpan.FromHours(2.86 * currentCharge / 100.0);
                    }

                    var progress = new BatteryStressTestProgress(
                        startTime,
                        currentTime,
                        elapsed,
                        startCharge,
                        currentCharge,
                        drainedPercent,
                        wattage,
                        avgWattage,
                        estimatedTotal,
                        estimatedRemaining,
                        currentTask,
                        log.TakeLast(500).ToList(),
                        RuntimeIsRoughEstimate: roughEstimate
                    );

                    onProgress(progress);

                    // Auto-save progress to file every tick so results survive battery death
                    try
                    {
                        SaveStressTestProgress(progress);
                    }
                    catch (Exception ex) { Debug.WriteLine($"[BatteryTestService] Failed to save stress test progress: {ex.Message}"); }

                    // Check if battery is too low
                    if (currentCharge <= 5)
                    {
                        break;
                    }

                    await Task.Delay(config.IntervalSeconds * 1000, ct);
                }
            }
            finally
            {
                _isStressTestRunning = false;
                StopStressThreads();

                // Final save with completed status
                GetSystemPowerStatus(out var finalStatus);
                var finalCharge = BatteryHealthMath.SanitizeChargePercent(finalStatus.BatteryLifePercent);
                if (finalCharge < 0) finalCharge = startCharge;
                var finalElapsed = DateTime.Now - startTime;
                var finalDrained = startCharge - finalCharge;
                var finalAvg = wattageHistory.Count > 0 ? wattageHistory.Average() : 0;
                TimeSpan finalEstTotal = TimeSpan.Zero;
                if (finalDrained > 0 && finalElapsed.TotalMinutes > 1)
                {
                    var rate = finalDrained / finalElapsed.TotalMinutes;
                    if (rate > 0) finalEstTotal = TimeSpan.FromMinutes(100 / rate);
                }
                try
                {
                    var finalProgress = new BatteryStressTestProgress(
                        startTime, DateTime.Now, finalElapsed, startCharge, finalCharge,
                        finalDrained, 0, finalAvg, finalEstTotal, TimeSpan.Zero,
                        "Completed", log.TakeLast(500).ToList());
                    SaveStressTestProgress(finalProgress, isCompleted: true);
                }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[BatteryTestService] Final progress save failed: {ex.Message}"); }

                if (workloadTasks.Count > 0)
                {
                    try { await Task.WhenAll(workloadTasks); }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"Workload tasks cleanup: {ex.Message}"); }
                }

                _workloadService.CloseAllLaunchedApps();

                _settingsManager.RestoreSystemSettings();
                
                // Cleanup any remaining temp files
                foreach (var f in tempFiles)
                {
                    try { File.Delete(f); }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[BatteryTestService] Temp file delete failed: {ex.Message}"); }
                }
            }
        }
        finally
        {
            // Release lock
            _testLock.Release();
        }
    }

    // Workload simulation delegated to WorkloadSimulationService
    // System settings delegated to SystemSettingsManager


    private void StopStressThreads()
    {
        _isStressTestRunning = false;
        _stressHelper.StopAll();
        _workloadService.CloseAllLaunchedApps();
    }

    // ============================================================
    // Public Workload API - delegates to WorkloadSimulationService
    // ============================================================

    public async Task RunBrowserWorkloadAsync(CancellationToken ct = default)
    {
        var apps = DetectInstalledApps();
        await _workloadService.RunBrowserWorkloadAsync(apps, ct);
    }

    public async Task RunOfficeWorkloadAsync(CancellationToken ct = default)
    {
        var apps = DetectInstalledApps();
        await _workloadService.RunOfficeWorkloadAsync(apps, ct);
    }

    public async Task RunYouTubeWorkloadAsync(int durationMinutes, CancellationToken ct = default)
    {
        await _workloadService.RunYouTubeWorkloadAsync(durationMinutes, ct);
    }

    /// <summary>
    /// Auto configure system settings for battery test
    /// </summary>
    public async Task<AutoConfigureResult> AutoConfigureForTestAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _settingsManager.SaveSystemSettings();

        return await Task.Run(() =>
        {
            var brightnessSet = false;
            var volumeSet = false;
            var wifiConnected = false;
            var bluetoothEnabled = false;
            var powerPlan = "Unknown";
            var isOnBattery = false;
            var currentPercent = 0;

            try
            {
                GetSystemPowerStatus(out var status);
                currentPercent = BatteryHealthMath.SanitizeChargePercent(status.BatteryLifePercent);
                if (currentPercent < 0) currentPercent = 0;
                isOnBattery = status.ACLineStatus == 0;

                _settingsManager.RunPowercfgQuery("/setactive 381b4222-f694-41f0-9685-ff5bb260df2e");
                powerPlan = "Balanced";
                _settingsManager.RunPowercfgQuery("/change standby-timeout-dc 0");
                _settingsManager.RunPowercfgQuery("/change monitor-timeout-dc 0");

                try
                {
                    var brightnessPsi = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "powershell",
                        Arguments = "-Command \"(Get-WmiObject -Namespace root/WMI -Class WmiMonitorBrightnessMethods).WmiSetBrightness(1,75)\"",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    var proc = System.Diagnostics.Process.Start(brightnessPsi);
                    proc?.WaitForExit(5000);
                    brightnessSet = proc?.ExitCode == 0;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[BatteryTestService] AutoConfigure brightness failed: {ex.Message}");
                    brightnessSet = false;
                }

                try
                {
                    var volumePsi = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "powershell",
                        Arguments = "-Command \"$obj = New-Object -ComObject WScript.Shell; $obj.SendKeys([char]173)\"",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    var proc = System.Diagnostics.Process.Start(volumePsi);
                    // Only report success when the mute keystroke actually ran.
                    volumeSet = proc != null && proc.WaitForExit(3000) && proc.ExitCode == 0;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[BatteryTestService] AutoConfigure volume failed: {ex.Message}");
                    volumeSet = false;
                }

                try
                {
                    using var searcher = new ManagementObjectSearcher("SELECT * FROM Win32_NetworkAdapter WHERE NetConnectionStatus = 2");
                    foreach (var adapter in searcher.Get().Cast<ManagementObject>())
                    {
                        var name = adapter["Name"]?.ToString() ?? "";
                        if (name.Contains("Wi-Fi", StringComparison.OrdinalIgnoreCase) || 
                            name.Contains("Wireless", StringComparison.OrdinalIgnoreCase))
                        {
                            wifiConnected = true;
                            break;
                        }
                    }
                }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[BatteryTestService] AutoConfigure Wi-Fi check failed: {ex.Message}"); }

                try
                {
                    using var btSearcher = new ManagementObjectSearcher(
                        "SELECT * FROM Win32_PnPEntity WHERE Name LIKE '%Bluetooth%' OR Service = 'BTHUSB' OR Service = 'BthEnum'");
                    foreach (var device in btSearcher.Get().Cast<ManagementObject>())
                    {
                        var deviceStatus = device["Status"]?.ToString() ?? "";
                        var configManagerErrorCode = Convert.ToInt32(device["ConfigManagerErrorCode"] ?? 0);
                        if (deviceStatus.Equals("OK", StringComparison.OrdinalIgnoreCase) && configManagerErrorCode == 0)
                        {
                            bluetoothEnabled = true;
                            break;
                        }
                    }

                    if (!bluetoothEnabled)
                    {
                        using var btRadioSearcher = new ManagementObjectSearcher(
                            "SELECT * FROM Win32_PnPEntity WHERE PNPClass = 'Bluetooth'");
                        foreach (var device in btRadioSearcher.Get().Cast<ManagementObject>())
                        {
                            var configManagerErrorCode = Convert.ToInt32(device["ConfigManagerErrorCode"] ?? 0);
                            if (configManagerErrorCode == 0)
                            {
                                bluetoothEnabled = true;
                                break;
                            }
                        }
                    }
                }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[BatteryTestService] AutoConfigure Bluetooth check failed: {ex.Message}"); }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[BatteryTestService] AutoConfigure outer failed: {ex.Message}"); }

            return new AutoConfigureResult(
                brightnessSet, volumeSet, wifiConnected, bluetoothEnabled,
                currentPercent, powerPlan, isOnBattery);
        });
    }


    /// <summary>
    /// Calculate battery lifespan estimation based on wear level and cycle count
    /// Delegates to BatteryLifePredictionService for prediction model
    /// </summary>
    public (double wearLevel, int estimatedCyclesRemaining, string estimatedLifespan) CalculateBatteryLifespan(
        int designCapacityMWh, int fullChargeCapacityMWh, int cycleCount, string chemistry)
    {
        // Wear level calculation
        double wearLevel = 0;
        if (designCapacityMWh > 0)
        {
            wearLevel = Math.Round((1.0 - (double)fullChargeCapacityMWh / designCapacityMWh) * 100, 1);
            wearLevel = Math.Max(0, Math.Min(100, wearLevel));
        }

        // Use BatteryLifePredictionService for prediction logic
        var batteryInfo = new LaptopTesterPro.Core.Models.BatteryInfo(
            DesignCapacity: designCapacityMWh,
            FullChargeCapacity: fullChargeCapacityMWh,
            CurrentCharge: 0,
            CycleCount: cycleCount,
            HealthPercent: BatteryHealthMath.ComputePercent(designCapacityMWh, fullChargeCapacityMWh),
            Status: "OK");
        var prediction = _predictionService.PredictLifespan(batteryInfo);

        // Determine typical cycle life based on chemistry
        int typicalCycles = chemistry?.ToUpperInvariant() switch
        {
            var c when c?.Contains("POLYMER") == true || c?.Contains("LIPO") == true => TYPICAL_LIPO_CYCLES,
            var c when c?.Contains("NIMH") == true || c?.Contains("NICKEL METAL") == true => TYPICAL_NIMH_CYCLES,
            var c when c?.Contains("NICD") == true || c?.Contains("NICKEL CAD") == true => TYPICAL_NICD_CYCLES,
            _ => TYPICAL_LION_CYCLES
        };

        int cyclesRemainingFromCount = Math.Max(0, typicalCycles - cycleCount);
        int cyclesRemainingFromWear = (int)((20.0 - wearLevel) / 20.0 * typicalCycles);
        cyclesRemainingFromWear = Math.Max(0, cyclesRemainingFromWear);
        int estimatedCyclesRemaining = cycleCount > 0 
            ? Math.Min(cyclesRemainingFromCount, cyclesRemainingFromWear)
            : cyclesRemainingFromWear;

        double healthPercent = designCapacityMWh > 0 
            ? Math.Min(100.0, (double)fullChargeCapacityMWh / designCapacityMWh * 100)
            : 100;

        string estimatedLifespan;
        if (healthPercent >= 95)
            estimatedLifespan = _localization.Get("battery.lifespan.excellent");
        else if (healthPercent >= 85)
            estimatedLifespan = _localization.Get("battery.lifespan.good");
        else if (healthPercent >= 70)
            estimatedLifespan = _localization.Get("battery.lifespan.fair");
        else if (healthPercent >= 50)
            estimatedLifespan = _localization.Get("battery.lifespan.poor");
        else
            estimatedLifespan = _localization.Get("battery.lifespan.critical");

        if (cycleCount > 0 && (double)cycleCount / typicalCycles > 0.8)
            estimatedLifespan = _localization.Get("battery.lifespan.highCycles");

        return (wearLevel, estimatedCyclesRemaining, estimatedLifespan);
    }


    // ==================== STRESS TEST AUTO-SAVE ====================

    private static string GetStressTestLogPath()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "LaptopTesterPro");
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, "stress_test_result.json");
    }

    private void SaveStressTestProgress(BatteryStressTestProgress progress, bool isCompleted = false)
    {
        var dto = new StressTestResultDto
        {
            StartTime = progress.StartTime,
            LastUpdateTime = progress.CurrentTime,
            ElapsedSeconds = progress.ElapsedTime.TotalSeconds,
            StartChargePercent = progress.StartChargePercent,
            CurrentChargePercent = progress.CurrentChargePercent,
            DrainedPercent = progress.DrainedPercent,
            AverageWattage = progress.AverageWattage,
            CurrentWattage = progress.CurrentWattage,
            EstimatedTotalRuntimeMinutes = progress.EstimatedTotalRuntime.TotalMinutes,
            EstimatedRemainingMinutes = progress.EstimatedRemainingTime.TotalMinutes,
            CurrentTask = progress.CurrentTask,
            IsCompleted = isCompleted,
            LogEntries = progress.Log.Select(e => new StressTestLogDto
            {
                Time = e.Time,
                ChargePercent = e.ChargePercent,
                Wattage = e.Wattage,
                Task = e.Task
            }).ToList()
        };

        var json = System.Text.Json.JsonSerializer.Serialize(dto, new System.Text.Json.JsonSerializerOptions 
        { 
            WriteIndented = true 
        });
        File.WriteAllText(GetStressTestLogPath(), json);
    }

    public static StressTestResultDto? LoadLastStressTestResult()
    {
        var path = GetStressTestLogPath();
        if (!File.Exists(path)) return null;

        try
        {
            var json = File.ReadAllText(path);
            return System.Text.Json.JsonSerializer.Deserialize<StressTestResultDto>(json);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[BatteryTestService] Load saved stress result failed: {ex.Message}");
            return null;
        }
    }

    public static void ClearSavedStressTestResult()
    {
        var path = GetStressTestLogPath();
        if (File.Exists(path))
        {
            try { File.Delete(path); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[BatteryTestService] Clear stress result delete failed: {ex.Message}"); }
        }
    }

}

/// <summary>
/// JSON-serializable DTO for stress test results persistence.
/// </summary>
public class StressTestResultDto
{
    public DateTime StartTime { get; set; }
    public DateTime LastUpdateTime { get; set; }
    public double ElapsedSeconds { get; set; }
    public int StartChargePercent { get; set; }
    public int CurrentChargePercent { get; set; }
    public int DrainedPercent { get; set; }
    public double AverageWattage { get; set; }
    public double CurrentWattage { get; set; }
    public double EstimatedTotalRuntimeMinutes { get; set; }
    public double EstimatedRemainingMinutes { get; set; }
    public string CurrentTask { get; set; } = "";
    public bool IsCompleted { get; set; }
    public List<StressTestLogDto> LogEntries { get; set; } = new();

    public string FormatElapsed()
    {
        var ts = TimeSpan.FromSeconds(ElapsedSeconds);
        return ts.ToString(@"hh\:mm\:ss");
    }

    public string FormatEstimatedRuntime()
    {
        if (EstimatedTotalRuntimeMinutes <= 0) return "--";
        var ts = TimeSpan.FromMinutes(EstimatedTotalRuntimeMinutes);
        return ts.TotalHours >= 1 
            ? $"{(int)ts.TotalHours}h {ts.Minutes:D2}m" 
            : $"{ts.Minutes}m";
    }
}

public class StressTestLogDto
{
    public DateTime Time { get; set; }
    public int ChargePercent { get; set; }
    public double Wattage { get; set; }
    public string Task { get; set; } = "";
}
