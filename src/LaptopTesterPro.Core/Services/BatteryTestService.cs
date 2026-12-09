using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Win32;

namespace LaptopTesterPro.Core.Services;

public partial class BatteryTestService : IBatteryTestService, IDisposable
{
    private readonly ILocalizationService _localization;
    private readonly WorkloadSimulationService _workloadService;
    private readonly SystemSettingsManager _settingsManager;
    private readonly IBatteryLifePredictionService _predictionService;
    private readonly IWmiService _wmi;
    
    // Typical Li-ion battery cycle life (based on research)
    private const int TYPICAL_LION_CYCLES = 500;
    private const int TYPICAL_LIPO_CYCLES = 600;
    private const int TYPICAL_NIMH_CYCLES = 1000;
    private const int TYPICAL_NICD_CYCLES = 1500;

    // Default power/capacity estimates for runtime calculations
    private const double DEFAULT_AVG_POWER_W = 15.0;
    private const double DEFAULT_BATTERY_WH = 50.0;
    private const double DEFAULT_CHARGE_RATE_W = 35.0;

    public BatteryTestService(
        ILocalizationService localization,
        WorkloadSimulationService? workloadService = null,
        SystemSettingsManager? settingsManager = null,
        IBatteryLifePredictionService? predictionService = null,
        IWmiService? wmiService = null)
    {
        _localization = localization;
        _workloadService = workloadService ?? new WorkloadSimulationService();
        _settingsManager = settingsManager ?? new SystemSettingsManager();
        _predictionService = predictionService ?? new BatteryLifePredictionService();
        _wmi = wmiService ?? new WindowsWmiService();
    }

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
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);

    private volatile bool _isStressTestRunning;
    private readonly BatteryStressHelper _stressHelper = new();
    private readonly SemaphoreSlim _testLock = new(1, 1);

    // Throttle expensive WMI during drain/stress loops (was every 1s)
    private double _cachedDischargeW;
    private DateTime _lastDischargeWmiUtc = DateTime.MinValue;
    private double _cachedFullChargeMWh;
    private DateTime _lastFullChargeWmiUtc = DateTime.MinValue;
    private static readonly TimeSpan WattagePollInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan CapacityPollInterval = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Helper to read BatteryFullChargedCapacity from WMI (root\wmi), cached 30s during stress.
    /// Returns capacity in mWh, or 0 if unavailable.
    /// </summary>
    private async Task<double> GetBatteryFullChargedCapacityMWhAsync(CancellationToken ct = default)
    {
        if (_cachedFullChargeMWh > 0 && DateTime.UtcNow - _lastFullChargeWmiUtc < CapacityPollInterval)
            return _cachedFullChargeMWh;

        if (ct.IsCancellationRequested)
            return _cachedFullChargeMWh;

        try
        {
            var rows = await _wmi.QueryAsync(
                "SELECT FullChargedCapacity FROM BatteryFullChargedCapacity", @"root\WMI")
                .ConfigureAwait(false);
            var row = rows?.FirstOrDefault();
            if (row != null)
            {
                _cachedFullChargeMWh = Convert.ToDouble(row.GetValueOrDefault("FullChargedCapacity") ?? 0);
                _lastFullChargeWmiUtc = DateTime.UtcNow;
                return _cachedFullChargeMWh;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[BatteryTestService] WMI BatteryFullChargedCapacity unavailable: {ex.Message}");
        }
        return _cachedFullChargeMWh;
    }

    /// <summary>Discharge rate in watts; WMI polled at most every <see cref="WattagePollInterval"/>.</summary>
    private async Task<double> GetDischargeWattageThrottledAsync(CancellationToken ct = default)
    {
        if (DateTime.UtcNow - _lastDischargeWmiUtc < WattagePollInterval && _cachedDischargeW >= 0)
            return _cachedDischargeW;

        if (ct.IsCancellationRequested)
            return _cachedDischargeW;

        try
        {
            var rows = await _wmi.QueryAsync(
                "SELECT DischargeRate FROM BatteryStatus", @"root\WMI")
                .ConfigureAwait(false);
            var row = rows?.FirstOrDefault();
            if (row != null)
            {
                _cachedDischargeW = Math.Abs(Convert.ToDouble(row.GetValueOrDefault("DischargeRate") ?? 0)) / 1000.0;
                _lastDischargeWmiUtc = DateTime.UtcNow;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[BatteryTestService] DischargeRate WMI failed: {ex.Message}");
        }
        return _cachedDischargeW;
    }


    public bool IsOnAcPower()
    {
        GetSystemPowerStatus(out var status);
        return status.ACLineStatus == 1;
    }

    public async Task<BatteryDetailInfo> GetBatteryInfoAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            // Get basic power status (kernel32 — fast)
            GetSystemPowerStatus(out var powerStatus);
            // BatteryFlag 128 = no system battery, 255 = unknown status
            if (powerStatus.BatteryFlag is 128 or 255)
            {
                return new BatteryDetailInfo(
                    "Unknown", "Unknown", 0, 0, 0, 0, 0, -1, 0, 0,
                    _localization.Get("battery.notFound"), null,
                    0, 0, _localization.Get("battery.healthUnavailable"), null, 0, null,
                    _localization.Get("battery.healthUnavailable"));
            }

            // 255 = unknown per Win32; never use as 255% charge
            var chargePercent = BatteryHealthMath.SanitizeChargePercent(powerStatus.BatteryLifePercent);
            var isCharging = powerStatus.ACLineStatus == 1;
            var status = isCharging ? _localization.Get("battery.charging") : _localization.Get("battery.discharging");

            string manufacturer = "Unknown", chemistry = "Unknown";
            int designCapacity = 0, fullChargeCapacity = 0, currentCharge = 0, cycleCount = 0;
            double voltage = 0, currentRate = 0;
            TimeSpan? runtime = null;

            // Parallel projected WMI (was 5–6 sequential SELECT *)
            var win32Task = _wmi.QueryAsync(
                "SELECT DesignCapacity, FullChargeCapacity, Chemistry, EstimatedRunTime, DeviceID, Name FROM Win32_Battery");
            var staticTask = _wmi.QueryAsync(
                "SELECT DesignedCapacity, ManufactureName, Chemistry FROM BatteryStaticData", @"root\WMI");
            var fullTask = _wmi.QueryAsync(
                "SELECT FullChargedCapacity FROM BatteryFullChargedCapacity", @"root\WMI");
            var statusTask = _wmi.QueryAsync(
                "SELECT Voltage, DischargeRate, RemainingCapacity, ChargeRate FROM BatteryStatus", @"root\WMI");
            var cycleTask = _wmi.QueryAsync(
                "SELECT CycleCount FROM BatteryCycleCount", @"root\WMI");
            await Task.WhenAll(win32Task, staticTask, fullTask, statusTask, cycleTask).ConfigureAwait(false);

            var win32 = (await win32Task.ConfigureAwait(false))?.FirstOrDefault();
            if (win32 != null)
            {
                designCapacity = Convert.ToInt32(win32.GetValueOrDefault("DesignCapacity") ?? 0);
                // Never invent fullCharge = design (that fabricates 100% health)
                fullChargeCapacity = Convert.ToInt32(win32.GetValueOrDefault("FullChargeCapacity") ?? 0);

                var chemistryCode = Convert.ToInt32(win32.GetValueOrDefault("Chemistry") ?? 0);
                chemistry = chemistryCode switch
                {
                    1 => "Other",
                    2 => "Unknown",
                    3 => "Lead Acid",
                    4 => "Nickel Cadmium",
                    5 => "Nickel Metal Hydride",
                    6 => "Lithium-ion",
                    7 => "Zinc air",
                    8 => "Lithium Polymer",
                    _ => "Unknown"
                };

                var estimatedRuntime = Convert.ToInt32(win32.GetValueOrDefault("EstimatedRunTime") ?? 0);
                if (estimatedRuntime > 0 && estimatedRuntime < 71582788)
                    runtime = TimeSpan.FromMinutes(estimatedRuntime);

                if (chemistry is "Unknown" or "Other")
                {
                    var deviceId = (win32.GetValueOrDefault("DeviceID")?.ToString() ?? "").ToUpperInvariant();
                    var name = (win32.GetValueOrDefault("Name")?.ToString() ?? "").ToUpperInvariant();
                    if (deviceId.Contains("LION") || name.Contains("LION") ||
                        deviceId.Contains("LI-ION") || name.Contains("LI-ION"))
                        chemistry = "Lithium-ion";
                    else if (deviceId.Contains("LIPO") || name.Contains("LIPO") ||
                             deviceId.Contains("LI-PO") || name.Contains("LI-PO") ||
                             deviceId.Contains("POLYMER") || name.Contains("POLYMER"))
                        chemistry = "Lithium Polymer";
                    else if (designCapacity > 0)
                        chemistry = "Lithium-ion";
                }
            }

            var staticRow = (await staticTask.ConfigureAwait(false))?.FirstOrDefault();
            if (staticRow != null)
            {
                var staticDesign = Convert.ToInt32(staticRow.GetValueOrDefault("DesignedCapacity") ?? 0);
                if (staticDesign > 0)
                    designCapacity = staticDesign;
                var staticMfg = staticRow.GetValueOrDefault("ManufactureName")?.ToString()?.Trim();
                if (!string.IsNullOrEmpty(staticMfg))
                    manufacturer = staticMfg;
                var staticChem = ParseBatteryChemistry(staticRow.GetValueOrDefault("Chemistry"));
                if (!string.IsNullOrEmpty(staticChem) && staticChem is not ("Unknown" or "Other") &&
                    chemistry is "Unknown" or "Other")
                    chemistry = staticChem;
            }

            var fullRow = (await fullTask.ConfigureAwait(false))?.FirstOrDefault();
            if (fullRow != null)
            {
                var wmiFull = Convert.ToInt32(fullRow.GetValueOrDefault("FullChargedCapacity") ?? 0);
                if (wmiFull > 0)
                    fullChargeCapacity = wmiFull;
            }

            var statusRow = (await statusTask.ConfigureAwait(false))?.FirstOrDefault();
            if (statusRow != null)
            {
                voltage = Convert.ToDouble(statusRow.GetValueOrDefault("Voltage") ?? 0) / 1000.0;
                currentRate = Math.Abs(Convert.ToDouble(statusRow.GetValueOrDefault("DischargeRate") ?? 0)) / 1000.0;
                currentCharge = Convert.ToInt32(statusRow.GetValueOrDefault("RemainingCapacity") ?? 0);
            }

            var cycleRow = (await cycleTask.ConfigureAwait(false))?.FirstOrDefault();
            if (cycleRow != null)
                cycleCount = Convert.ToInt32(cycleRow.GetValueOrDefault("CycleCount") ?? 0);

            // Calculate health — never invent 100% when design capacity is missing
            double health = BatteryHealthMath.ComputePercent(designCapacity, fullChargeCapacity);

            // Fallback for current charge (only with known 0–100 charge %)
            if (currentCharge == 0 && fullChargeCapacity > 0 && BatteryHealthMath.IsKnownChargePercent(chargePercent))
                currentCharge = (int)(fullChargeCapacity * chargePercent / 100.0);

            var (wearLevel, estimatedCyclesRemaining, estimatedLifespan) =
                CalculateBatteryLifespan(designCapacity, fullChargeCapacity, cycleCount, chemistry);

            // === RECELLED / AFTERMARKET BATTERY DETECTION ===
            string? batteryOriginWarning = null;

            if (health >= 250)
            {
                batteryOriginWarning = _localization.Get("battery.eepromFault");
                health = 0;
            }
            else if (health > 110)
            {
                batteryOriginWarning = string.Format(_localization.Get("battery.healthExceeds110"), health.ToString("F0"));
            }
            else if (health > 100)
            {
                batteryOriginWarning = string.Format(_localization.Get("battery.healthAbove100"), health.ToString("F0"));
            }

            if (string.IsNullOrWhiteSpace(manufacturer) ||
                manufacturer.Equals("Unknown", StringComparison.OrdinalIgnoreCase) ||
                manufacturer.Equals("N/A", StringComparison.OrdinalIgnoreCase))
            {
                var mfgWarning = _localization.Get("battery.unknownManufacturer");
                batteryOriginWarning = batteryOriginWarning != null
                    ? batteryOriginWarning + "\n" + mfgWarning
                    : mfgWarning;
            }

            // === ABNORMAL BATTERY STATE DETECTION (0% stuck on AC or critically low voltage < 8.5V) ===
            var chargeKnownEarly = BatteryHealthMath.IsKnownChargePercent(chargePercent);
            if (voltage > 0 && voltage < 8.5)
            {
                var lowVoltWarning = string.Format(_localization.Get("battery.abnormalLowVoltage"), voltage);
                batteryOriginWarning = batteryOriginWarning != null
                    ? batteryOriginWarning + "\n" + lowVoltWarning
                    : lowVoltWarning;
            }
            if (isCharging && chargeKnownEarly && chargePercent == 0)
            {
                var stuckZeroWarning = _localization.Get("battery.abnormalStuckZero");
                batteryOriginWarning = batteryOriginWarning != null
                    ? batteryOriginWarning + "\n" + stuckZeroWarning
                    : stuckZeroWarning;
            }

            // Runtime estimates
            if (runtime == null && currentRate > 0 && currentCharge > 0 && !isCharging)
            {
                var runtimeHours = currentCharge / (currentRate * 1000);
                if (runtimeHours > 0 && runtimeHours < 24)
                    runtime = TimeSpan.FromHours(runtimeHours);
            }

            if (runtime == null && !isCharging && powerStatus.BatteryLifeTime != 0xFFFFFFFF && powerStatus.BatteryLifeTime > 0)
                runtime = TimeSpan.FromSeconds(powerStatus.BatteryLifeTime);

            var chargeKnown = BatteryHealthMath.IsKnownChargePercent(chargePercent);

            if (runtime == null && isCharging && chargeKnown && chargePercent < 100)
            {
                double chargeRateW = 0;
                if (statusRow != null)
                {
                    var rate = Convert.ToDouble(statusRow.GetValueOrDefault("ChargeRate") ?? 0);
                    if (rate > 0) chargeRateW = rate / 1000.0;
                }

                if (chargeRateW > 0 && fullChargeCapacity > 0)
                {
                    var remainingToChargeMWh = fullChargeCapacity * (100 - chargePercent) / 100.0;
                    var hoursToFull = remainingToChargeMWh / (chargeRateW * 1000);
                    if (hoursToFull > 0 && hoursToFull < 12)
                        runtime = TimeSpan.FromHours(hoursToFull);
                }
                else
                {
                    double capacityWh = fullChargeCapacity > 0 ? fullChargeCapacity / 1000.0 : 50.0;
                    var remainingToChargeWh = capacityWh * (100 - chargePercent) / 100.0;
                    var hoursToFull = remainingToChargeWh / DEFAULT_CHARGE_RATE_W;
                    if (hoursToFull > 0 && hoursToFull < 8)
                        runtime = TimeSpan.FromHours(hoursToFull);
                }
            }

            if (runtime == null && !isCharging && fullChargeCapacity > 0 && chargeKnown && chargePercent > 0)
            {
                var remainingCapacityWh = fullChargeCapacity * chargePercent / 100.0 / 1000.0;
                var estimatedHours = remainingCapacityWh / DEFAULT_AVG_POWER_W;
                if (estimatedHours > 0 && estimatedHours < 20)
                    runtime = TimeSpan.FromHours(estimatedHours);
            }

            if (runtime == null && chargeKnown && chargePercent > 0)
            {
                if (isCharging && chargePercent < 100)
                {
                    var remainingToChargeWh = DEFAULT_BATTERY_WH * (100 - chargePercent) / 100.0;
                    var hoursToFull = remainingToChargeWh / DEFAULT_CHARGE_RATE_W;
                    if (hoursToFull > 0)
                        runtime = TimeSpan.FromHours(hoursToFull);
                }
                else if (!isCharging)
                {
                    var estimatedHours = (DEFAULT_BATTERY_WH * chargePercent / 100.0) / DEFAULT_AVG_POWER_W;
                    if (estimatedHours > 0)
                        runtime = TimeSpan.FromHours(estimatedHours);
                }
            }

            return new BatteryDetailInfo(
                manufacturer,
                chemistry,
                designCapacity,
                fullChargeCapacity,
                currentCharge,
                chargePercent,
                cycleCount,
                health,
                voltage,
                currentRate,
                status,
                runtime,
                wearLevel,
                estimatedCyclesRemaining,
                estimatedLifespan,
                null,
                designCapacity,
                null,
                batteryOriginWarning
            );
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[BatteryTestService] GetBatteryDetailInfo failed: {ex.Message}");
            return new BatteryDetailInfo(
                "Unknown", "Unknown", 0, 0, 0, 0, 0, 0, 0, 0, _localization.Get("battery.unknown"), null,
                0, 0, "", null, 0, null, null);
        }
    }

    public async Task StartDrainTestAsync(Action<BatteryDrainReading> onReading, CancellationToken ct = default)
    {
        // Force first WMI sample immediately
        _lastDischargeWmiUtc = DateTime.MinValue;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                GetSystemPowerStatus(out var status);
                // kernel32 every 1s; WMI wattage throttled to ~5s
                var wattage = await GetDischargeWattageThrottledAsync(ct).ConfigureAwait(false);
                var life = BatteryHealthMath.SanitizeChargePercent(status.BatteryLifePercent);
                if (life < 0) life = 0; // unknown → 0 for drain series (no 255 spike)

                onReading(new BatteryDrainReading(
                    DateTime.Now,
                    life,
                    wattage
                ));
                await Task.Delay(1000, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[BatteryTestService] Drain reading loop error: {ex.Message}");
                await Task.Delay(1000, ct).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Detect installed applications for workload simulation
    /// </summary>
    public InstalledAppsInfo DetectInstalledApps()
    {
        var browsers = new List<string>();
        var officeApps = new List<string>();
        
        void Log(string msg) 
        {
            System.Diagnostics.Debug.WriteLine($"[BatteryTestService] {msg}");
        }

        // Helper to check app path
        bool CheckApp(string exeName, string[]? commonPaths = null)
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                // 1. Try App Paths registry
                try
                {
                    const string keyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths";
                    using var key = Registry.LocalMachine.OpenSubKey(Path.Combine(keyPath, exeName));
                    var path = key?.GetValue(null)?.ToString();
                    if (!string.IsNullOrEmpty(path) && File.Exists(path)) 
                    {
                        Log($"Found {exeName} via Registry: {path}");
                        return true;
                    }
                }
                catch (Exception ex) 
                {
                    Log($"Registry check failed for {exeName}: {ex.Message}");
                }

                // 2. Try common paths
                if (commonPaths != null)
                {
                    foreach (var path in commonPaths)
                    {
                        if (File.Exists(path))
                        {
                            Log($"Found {exeName} via Path: {path}");
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        // Check browsers
        if (CheckApp("chrome.exe", new[] { 
            @"C:\Program Files\Google\Chrome\Application\chrome.exe",
            @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe"
        })) browsers.Add("Chrome");

        if (CheckApp("msedge.exe", new[] {
            @"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
            @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
        })) browsers.Add("Edge");

        if (CheckApp("firefox.exe", new[] {
            @"C:\Program Files\Mozilla Firefox\firefox.exe",
            @"C:\Program Files (x86)\Mozilla Firefox\firefox.exe"
        })) browsers.Add("Firefox");
        
        // Check Office apps
        if (CheckApp("WINWORD.EXE", new[] {
            @"C:\Program Files\Microsoft Office\root\Office16\WINWORD.EXE",
            @"C:\Program Files (x86)\Microsoft Office\root\Office16\WINWORD.EXE"
        })) officeApps.Add("Word");

        if (CheckApp("EXCEL.EXE", new[] {
            @"C:\Program Files\Microsoft Office\root\Office16\EXCEL.EXE",
            @"C:\Program Files (x86)\Microsoft Office\root\Office16\EXCEL.EXE"
        })) officeApps.Add("Excel");

        if (CheckApp("POWERPNT.EXE", new[] {
            @"C:\Program Files\Microsoft Office\root\Office16\POWERPNT.EXE",
            @"C:\Program Files (x86)\Microsoft Office\root\Office16\POWERPNT.EXE"
        })) officeApps.Add("PowerPoint");
        
        Log($"Detected: Browsers=[{string.Join(",", browsers)}], Office=[{string.Join(",", officeApps)}]");
        return new InstalledAppsInfo(browsers, officeApps, browsers.Count > 0, officeApps.Count > 0);
    }



    /// <summary>
    /// Parse Windows Battery Report (powercfg /batteryreport)
    /// </summary>
    public async Task<BatteryReportData?> ParseBatteryReportAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var reportPath = Path.Combine(Path.GetTempPath(), $"battery-report-{Guid.NewGuid():N}.xml");

        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "powercfg",
                Arguments = $"/batteryreport /output \"{reportPath}\" /xml",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using var process = System.Diagnostics.Process.Start(psi);
            if (process == null)
                return null;

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(10));

            var stdoutTask = process.StandardOutput.ReadToEndAsync(timeoutCts.Token);
            var stderrTask = process.StandardError.ReadToEndAsync(timeoutCts.Token);
            try
            {
                await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
                await Task.WhenAll(stdoutTask, stderrTask).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch { /* ignore */ }
                if (cancellationToken.IsCancellationRequested)
                    throw;
                return null;
            }

            if (!File.Exists(reportPath))
                return null;

            var xmlContent = await File.ReadAllTextAsync(reportPath, cancellationToken).ConfigureAwait(false);
            var xml = XDocument.Parse(xmlContent);
            var ns = xml.Root?.GetDefaultNamespace() ?? XNamespace.None;

            var systemInfo = xml.Descendants(ns + "SystemInformation").FirstOrDefault();
            var computerName = systemInfo?.Element(ns + "ComputerName")?.Value ?? "";
            var systemProductName = systemInfo?.Element(ns + "SystemProductName")?.Value ?? "";
            var biosVersion = systemInfo?.Element(ns + "BIOSVersion")?.Value ?? "";
            var osVersion = systemInfo?.Element(ns + "OSBuild")?.Value ?? "";

            var batteryInfo = xml.Descendants(ns + "Battery").FirstOrDefault();
            var batteryName = batteryInfo?.Element(ns + "Id")?.Value ?? "";
            var manufacturer = batteryInfo?.Element(ns + "Manufacturer")?.Value ?? "";
            var chemistry = batteryInfo?.Element(ns + "Chemistry")?.Value ?? "";
            var designCapacity = ParseInt(batteryInfo?.Element(ns + "DesignCapacity")?.Value);
            var fullChargeCapacity = ParseInt(batteryInfo?.Element(ns + "FullChargeCapacity")?.Value);
            var cycleCount = ParseInt(batteryInfo?.Element(ns + "CycleCount")?.Value);

            var capacityHistory = new List<BatteryCapacityHistory>();
            var historyEntries = xml.Descendants(ns + "CapacityHistory")
                .SelectMany(ch => ch.Elements(ns + "CapacityHistoryEntry"));

            foreach (var entry in historyEntries)
            {
                var dateStr = entry.Element(ns + "StartDate")?.Value;
                if (DateTime.TryParse(dateStr, out var date))
                {
                    var fullCharge = ParseInt(entry.Element(ns + "FullChargeCapacity")?.Value);
                    var design = ParseInt(entry.Element(ns + "DesignCapacity")?.Value);
                    var health = design > 0 ? (double)fullCharge / design * 100 : 0;
                    capacityHistory.Add(new BatteryCapacityHistory(date, fullCharge, design, Math.Round(health, 1)));
                }
            }

            var recentUsage = new List<BatteryUsageEntry>();
            var usageEntries = xml.Descendants(ns + "RecentUsage")
                .SelectMany(ru => ru.Elements(ns + "UsageEntry"));

            foreach (var entry in usageEntries.Take(50))
            {
                var timestampStr = entry.Element(ns + "Timestamp")?.Value;
                if (DateTime.TryParse(timestampStr, out var timestamp))
                {
                    var state = entry.Element(ns + "State")?.Value ?? "";
                    var source = entry.Element(ns + "Source")?.Value ?? "";
                    var capacityRemaining = ParseInt(entry.Element(ns + "ChargeCapacity")?.Value);
                    var capacityPercent = ParseInt(entry.Element(ns + "ChargeCapacityPercent")?.Value);
                    recentUsage.Add(new BatteryUsageEntry(timestamp, state, source, capacityRemaining, capacityPercent));
                }
            }

            return new BatteryReportData(
                computerName, systemProductName, biosVersion, osVersion,
                DateTime.Now, batteryName, manufacturer, chemistry,
                designCapacity, fullChargeCapacity, cycleCount,
                capacityHistory.OrderByDescending(h => h.Date).ToList(),
                recentUsage.OrderByDescending(u => u.StartTime).ToList()
            );
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[BatteryTestService] ParseBatteryReport failed: {ex.Message}");
            return null;
        }
        finally
        {
            try
            {
                if (File.Exists(reportPath))
                    File.Delete(reportPath);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[BatteryTestService] Battery report temp delete failed: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Decodes BatteryStaticData.Chemistry (WMI root\WMI stores 4 ASCII bytes as little-endian UInt32,
    /// e.g. 1852787020 = 0x6E6F694C = "Lion" -> "Li-Ion") or string representations into a clean chemistry name.
    /// </summary>
    public static string ParseBatteryChemistry(object? rawChemistry)
    {
        if (rawChemistry == null)
            return "Unknown";

        string? decoded = null;

        if (rawChemistry is uint u32 && u32 > 255)
        {
            decoded = DecodeLittleEndianAscii(u32);
        }
        else if (rawChemistry is int i32 && i32 > 255)
        {
            decoded = DecodeLittleEndianAscii(unchecked((uint)i32));
        }
        else if (rawChemistry is long i64 && i64 > 255 && i64 <= uint.MaxValue)
        {
            decoded = DecodeLittleEndianAscii((uint)i64);
        }
        else if (rawChemistry is ulong u64 && u64 > 255 && u64 <= uint.MaxValue)
        {
            decoded = DecodeLittleEndianAscii((uint)u64);
        }
        else
        {
            var str = rawChemistry.ToString()?.Trim();
            if (string.IsNullOrEmpty(str))
                return "Unknown";

            if (uint.TryParse(str, out var parsed) && parsed > 255)
                decoded = DecodeLittleEndianAscii(parsed);
            else
                decoded = str;
        }

        if (string.IsNullOrWhiteSpace(decoded))
            return "Unknown";

        var upper = decoded.Trim().ToUpperInvariant();
        if (upper is "LION" or "LI-ION" or "LIION" or "LITHIUM-ION" or "LITHIUM ION")
            return "Li-Ion";
        if (upper is "LIPO" or "LIP" or "LI-PO" or "LI-POLY" or "LITHIUM POLYMER" or "POLY")
            return "Li-Po";
        if (upper is "NIMH" or "NI-MH")
            return "NiMH";
        if (upper is "NICD" or "NI-CD")
            return "NiCd";
        if (upper is "PBAC" or "LEAD ACID")
            return "Lead Acid";

        return decoded.Trim();
    }

    private static string DecodeLittleEndianAscii(uint value)
    {
        var bytes = BitConverter.GetBytes(value);
        var chars = bytes
            .Where(b => b >= 0x20 && b <= 0x7E)
            .Select(b => (char)b)
            .ToArray();
        return new string(chars).Trim();
    }

    /// <summary>
    /// Returns true when battery telemetry indicates a severely abnormal/failed battery pack:
    /// stuck at 0% charge while plugged into AC power, or pack voltage below 8.5V.
    /// </summary>
    public static bool IsAbnormalBatteryState(int chargePercent, bool isOnAcPower, double voltageV) =>
        (isOnAcPower && chargePercent == 0) || (voltageV > 0 && voltageV < 8.5);

    private static int ParseInt(string? value)
    {
        if (string.IsNullOrEmpty(value)) return 0;
        return int.TryParse(value, out var result) ? result : 0;
    }


    public void Dispose()
    {
        _isStressTestRunning = false;
        _stressHelper.StopAll();
        _workloadService.Dispose();
        _settingsManager.RestoreSystemSettings();
        _testLock.Dispose();
        GC.SuppressFinalize(this);
    }
}
