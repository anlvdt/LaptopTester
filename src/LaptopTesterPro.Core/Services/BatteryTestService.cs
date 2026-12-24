using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Win32;

namespace LaptopTesterPro.Core.Services;

public partial class BatteryTestService : IBatteryTestService, IDisposable
{
    private readonly ILocalizationService _localization;
    private readonly IWorkloadSimulationService _workloadService;
    private readonly ISystemSettingsManager _settingsManager;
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
        IWorkloadSimulationService? workloadService = null,
        ISystemSettingsManager? settingsManager = null,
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

    private const int SystemBatteryStateInformationLevel = 5;

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_BATTERY_STATE
    {
        public byte AcOnLine;
        public byte BatteryPresent;
        public byte Charging;
        public byte Discharging;
        public byte Spare1;
        public byte Spare2;
        public byte Spare3;
        public byte Tag;
        public uint MaxCapacity;
        public uint RemainingCapacity;
        public int Rate;
        public uint EstimatedTime;
        public uint DefaultAlert1;
        public uint DefaultAlert2;
    }

    [DllImport("powrprof.dll")]
    private static extern uint CallNtPowerInformation(
        int InformationLevel,
        IntPtr lpInputBuffer,
        uint nInputBufferSize,
        out SYSTEM_BATTERY_STATE lpOutputBuffer,
        uint nOutputBufferSize);

    private static bool TryGetSystemBatteryState(out SYSTEM_BATTERY_STATE state)
    {
        state = default;
        if (!OperatingSystem.IsWindows())
            return false;
        try
        {
            return CallNtPowerInformation(
                SystemBatteryStateInformationLevel,
                IntPtr.Zero,
                0,
                out state,
                (uint)Marshal.SizeOf<SYSTEM_BATTERY_STATE>()) == 0;
        }
        catch
        {
            state = default;
            return false;
        }
    }

    /// <summary>Last NtPowerInformation(SystemBatteryState) charging flag observed on Windows, if readable.</summary>
    public bool? LastNtPowerCharging { get; private set; }

    /// <summary>Reads live NtPowerInformation(SystemBatteryState) charging state without modifying WMI capacity telemetry.</summary>
    public bool? GetNtPowerCharging()
    {
        LastNtPowerCharging = TryGetSystemBatteryState(out var state) && state.BatteryPresent != 0
            ? state.Charging != 0
            : null;
        return LastNtPowerCharging;
    }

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
                var cap = SanitizeWmiCapacityMWh(row.GetValueOrDefault("FullChargedCapacity"));
                if (cap > 0)
                    _cachedFullChargeMWh = cap;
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
                _cachedDischargeW = SanitizeWmiPowerW(row.GetValueOrDefault("DischargeRate"));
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
            _ = GetNtPowerCharging();

            string manufacturer = "Unknown", chemistry = "Unknown";
            int designCapacity = 0, fullChargeCapacity = 0, currentCharge = 0, cycleCount = 0;
            double voltage = 0, currentRate = 0, chargeRateW = 0;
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
                designCapacity = SanitizeWmiCapacityMWh(win32.GetValueOrDefault("DesignCapacity"));
                // Never invent fullCharge = design (that fabricates 100% health)
                fullChargeCapacity = SanitizeWmiCapacityMWh(win32.GetValueOrDefault("FullChargeCapacity"));

                var chemistryCode = SanitizeWmiInt(win32.GetValueOrDefault("Chemistry"), maxValid: 100);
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

                var estimatedRuntime = SanitizeWmiInt(win32.GetValueOrDefault("EstimatedRunTime"), maxValid: 71582787);
                if (estimatedRuntime > 0)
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
                var staticDesign = SanitizeWmiCapacityMWh(staticRow.GetValueOrDefault("DesignedCapacity"));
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
                var wmiFull = SanitizeWmiCapacityMWh(fullRow.GetValueOrDefault("FullChargedCapacity"));
                if (wmiFull > 0)
                    fullChargeCapacity = wmiFull;
            }

            var statusRow = (await statusTask.ConfigureAwait(false))?.FirstOrDefault();
            if (statusRow != null)
            {
                voltage = SanitizeWmiVoltageV(statusRow.GetValueOrDefault("Voltage"));
                currentRate = SanitizeWmiPowerW(statusRow.GetValueOrDefault("DischargeRate"));
                chargeRateW = SanitizeWmiPowerW(statusRow.GetValueOrDefault("ChargeRate"));
                currentCharge = SanitizeWmiCapacityMWh(statusRow.GetValueOrDefault("RemainingCapacity"));
            }

            var cycleRow = (await cycleTask.ConfigureAwait(false))?.FirstOrDefault();
            if (cycleRow != null)
                cycleCount = SanitizeWmiCycleCount(cycleRow.GetValueOrDefault("CycleCount"));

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

            // === ABNORMAL BATTERY STATE DETECTION (0% stuck on AC or critically low voltage < 6.0V) ===
            var chargeKnownEarly = BatteryHealthMath.IsKnownChargePercent(chargePercent);
            if (chargeKnownEarly)
                ZeroChargeConfirmation.Current.Observe(chargePercent, isCharging, isAcceptingCharge: chargeRateW > 0);
            var isAbnormal = (chargeKnownEarly && IsAbnormalBatteryState(chargePercent, isCharging, voltage)) ||
                             IsCriticallyLowVoltage(voltage);
            if (voltage > 0 && voltage < 6.0)
            {
                var lowVoltWarning = string.Format(_localization.Get("battery.abnormalLowVoltage"), voltage);
                batteryOriginWarning = batteryOriginWarning != null
                    ? batteryOriginWarning + "\n" + lowVoltWarning
                    : lowVoltWarning;
            }
            if (isAbnormal && isCharging && chargeKnownEarly && chargePercent == 0)
            {
                var stuckZeroWarning = _localization.Get("battery.abnormalStuckZero");
                batteryOriginWarning = batteryOriginWarning != null
                    ? batteryOriginWarning + "\n" + stuckZeroWarning
                    : stuckZeroWarning;
            }
            else if (!isAbnormal && isCharging && chargeKnownEarly && chargePercent == 0)
            {
                var pendingWarning = string.Format(_localization.Get("battery.zeroChargePending"), ZeroChargeMinutesRemaining());
                batteryOriginWarning = batteryOriginWarning != null
                    ? batteryOriginWarning + "\n" + pendingWarning
                    : pendingWarning;
            }

            if (isAbnormal)
            {
                runtime = null;
            }
            else
            {
                // Runtime estimates
                if (runtime == null && currentRate > 0 && currentCharge > 0 && !isCharging)
                {
                    var runtimeHours = currentCharge / (currentRate * 1000);
                    if (runtimeHours > 0 && runtimeHours < 24)
                        runtime = TimeSpan.FromHours(runtimeHours);
                }

                if (runtime == null && !isCharging && powerStatus.BatteryLifeTime != 0xFFFFFFFF && powerStatus.BatteryLifeTime > 0)
                    runtime = TimeSpan.FromSeconds(powerStatus.BatteryLifeTime);

                var chargeKnown = chargeKnownEarly;

                if (runtime == null && isCharging && chargeKnown && chargePercent < 100)
                {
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
                if (DateTime.TryParse(dateStr, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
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
                if (DateTime.TryParse(timestampStr, CultureInfo.InvariantCulture, DateTimeStyles.None, out var timestamp))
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

            if (uint.TryParse(str, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed > 255)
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
    /// Returns true when a localized or raw battery status string indicates AC power / charging.
    /// </summary>
    public static bool IsStatusOnAcPower(string? status)
    {
        if (string.IsNullOrWhiteSpace(status)) return false;
        if (status.Contains("Discharging", StringComparison.OrdinalIgnoreCase) ||
            status.Contains("Not Charging", StringComparison.OrdinalIgnoreCase))
            return false;

        return status.Contains("Đang sạc", StringComparison.OrdinalIgnoreCase) ||
               status.Contains("Charging", StringComparison.OrdinalIgnoreCase) ||
               status.Contains("Plugged", StringComparison.OrdinalIgnoreCase) ||
               status.Contains("AC", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Returns true when battery telemetry indicates a severely abnormal/failed battery pack:
    /// stuck at 0% charge while plugged into AC power, or pack voltage below 6.0V
    /// (supports healthy 2-cell 7.4V/7.6V ultrabook batteries).
    /// </summary>
    /// <summary>Below the 2S Li-ion cutoff (~3.0 V/cell): the pack is deeply discharged or dead.</summary>
    public static bool IsCriticallyLowVoltage(double voltageV) => voltageV > 0 && voltageV < 6.0;

    /// <summary>
    /// Abnormal = critically low voltage, or stuck at 0% on AC for the full confirmation window
    /// without charge current (see <see cref="ZeroChargeConfirmation"/>). A single 0%-on-AC
    /// sample is "pending", not abnormal: healthy flat packs read 0% right after plug-in.
    /// </summary>
    public static bool IsAbnormalBatteryState(int chargePercent, bool isOnAcPower, double voltageV) =>
        IsCriticallyLowVoltage(voltageV) ||
        (isOnAcPower && chargePercent == 0 && ZeroChargeConfirmation.Current.IsConfirmed);

    /// <summary>0% on AC seen but not yet confirmed as stuck: re-check after the window.</summary>
    public static bool IsZeroChargePending(int chargePercent, bool isOnAcPower, double voltageV) =>
        isOnAcPower && chargePercent == 0 && !IsAbnormalBatteryState(chargePercent, isOnAcPower, voltageV);

    /// <summary>Whole minutes (at least 1) until a pending 0%-on-AC reading can be confirmed.</summary>
    public static int ZeroChargeMinutesRemaining() =>
        Math.Max(1, (int)Math.Ceiling(ZeroChargeConfirmation.Current.Remaining.TotalMinutes));

    internal static int SanitizeWmiCapacityMWh(object? raw)
    {
        if (!TryReadUInt64(raw, out var val)) return 0;
        if (val == uint.MaxValue || val > 1_000_000UL) return 0; // 0xFFFFFFFF sentinel or >1000 Wh
        return (int)val;
    }

    internal static int SanitizeWmiCycleCount(object? raw)
    {
        if (!TryReadUInt64(raw, out var val)) return 0;
        if (val == uint.MaxValue || val == ushort.MaxValue || val > 50_000UL) return 0;
        return (int)val;
    }

    internal static double SanitizeWmiVoltageV(object? raw)
    {
        if (!TryReadUInt64(raw, out var val)) return 0.0;
        if (val == uint.MaxValue || val == ushort.MaxValue || val > 35_000UL) return 0.0; // >35V impossible for laptop pack
        return val / 1000.0;
    }

    internal static double SanitizeWmiPowerW(object? raw)
    {
        if (raw == null) return 0.0;
        try
        {
            // Some battery drivers report signed negative discharge rate; handle uint sentinels first
            if (raw is uint u32)
            {
                if (u32 == uint.MaxValue || u32 > 500_000u) return 0.0;
                return u32 / 1000.0;
            }
            if (raw is ulong u64)
            {
                if (u64 == uint.MaxValue || u64 > 500_000UL) return 0.0;
                return u64 / 1000.0;
            }
            var d = Convert.ToDouble(raw, CultureInfo.InvariantCulture);
            if (double.IsNaN(d) || double.IsInfinity(d)) return 0.0;
            var abs = Math.Abs(d);
            if (abs >= uint.MaxValue || abs > 500_000.0) return 0.0; // Guard 0xFFFFFFFF / >500W MW spikes
            return abs / 1000.0;
        }
        catch
        {
            return 0.0;
        }
    }

    internal static int SanitizeWmiInt(object? raw, int maxValid)
    {
        if (!TryReadUInt64(raw, out var val)) return 0;
        if (val == uint.MaxValue || val > (ulong)maxValid) return 0;
        return (int)val;
    }

    private static bool TryReadUInt64(object? raw, out ulong value)
    {
        value = 0;
        if (raw == null) return false;
        try
        {
            switch (raw)
            {
                case uint u32: value = u32; return true;
                case ushort u16: value = u16; return true;
                case byte u8: value = u8; return true;
                case ulong u64: value = u64; return true;
                case int i32 when i32 >= 0: value = (ulong)i32; return true;
                case long i64 when i64 >= 0: value = (ulong)i64; return true;
                case short i16 when i16 >= 0: value = (ulong)i16; return true;
                default:
                    var s = raw.ToString()?.Trim();
                    return ulong.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
            }
        }
        catch
        {
            return false;
        }
    }

    private static int ParseInt(string? value)
    {
        if (string.IsNullOrEmpty(value)) return 0;
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) ? result : 0;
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
