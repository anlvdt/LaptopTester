using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.Views;

namespace LaptopTesterPro.UI.ViewModels;

public partial class TemperatureViewModel : ObservableObject, IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME
    {
        public uint dwLowDateTime;
        public uint dwHighDateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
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

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out FILETIME lpIdleTime, out FILETIME lpKernelTime, out FILETIME lpUserTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    private static ulong ToUInt64(FILETIME ft) => ((ulong)ft.dwHighDateTime << 32) | ft.dwLowDateTime;

    private readonly ITemperatureService _temperatureService;
    private readonly ILocalizationService? _localization;
    private readonly IAIAdvisorService? _aiAdvisor;
    private CancellationTokenSource? _cts;
    private CancellationTokenSource? _stressCts;
    private long _monitoringStartTicks;
    private System.Timers.Timer? _usageTimer;
    private bool _wasPollingUsage = true;
    private int _fanLoadingBusy;
    private int _isStartingStress;
    private ulong _prevIdleTime;
    private ulong _prevKernelTime;
    private ulong _prevUserTime;
    private bool _hasPrevSystemTimes;
    private volatile bool _deactivated;
    private bool _disposed;

    private string L(string key) => _localization?.Get(key) ?? key;

    private string LOr(string key, string fallback)
    {
        var value = _localization?.Get(key);
        return !string.IsNullOrEmpty(value) && !string.Equals(value, key, StringComparison.Ordinal)
            ? value
            : fallback;
    }

    private string LocalizeTempStatus(string status) => status switch
    {
        "Normal" => LOr("temperature.normal", "Normal"),
        "Warm" => LOr("temperature.warm", "Warm"),
        "Hot" => LOr("temperature.hot", "Hot"),
        "Critical" => LOr("temperature.critical", "Critical"),
        "Unavailable" => LOr("temperature.unavailable", "Unavailable"),
        _ => status
    };

    private static void CancelSafe(CancellationTokenSource? cts)
    {
        if (cts == null) return;
        try { cts.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    private void RunOnUi(Action action)
    {
        if (_disposed) return;
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(() =>
            {
                if (!_disposed) action();
            });
        }
        else if (dispatcher == null || dispatcher.CheckAccess())
        {
            action();
        }
    }

    [ObservableProperty]
    private bool _isMonitoring;

    private bool _monitoringActiveFlag;

    partial void OnIsMonitoringChanged(bool value) => Volatile.Write(ref _monitoringActiveFlag, value);

    [ObservableProperty]
    private bool _isStressTesting;

    [ObservableProperty]
    private string _monitoringStatus = "";

    [ObservableProperty]
    private double _cpuUsage;

    [ObservableProperty]
    private double _ramUsage;

    [ObservableProperty]
    private double _ramUsed;

    [ObservableProperty]
    private double _ramTotal;

    [ObservableProperty]
    private string _cpuName = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MaxCpuTempDisplay))]
    [NotifyPropertyChangedFor(nameof(HasValidMaxCpuTemp))]
    private double _maxCpuTemp;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MaxGpuTempDisplay))]
    [NotifyPropertyChangedFor(nameof(HasValidMaxGpuTemp))]
    private double _maxGpuTemp;

    [ObservableProperty]
    private string _monitoringDuration = "00:00";

    // VM Detection
    public bool IsVirtualMachine => VmDetectionService.IsVirtualMachine;
    public string VmWarningMessage => VmDetectionService.WarningMessage;

    // Fan RPM monitoring
    [ObservableProperty]
    private string _fanSpeedInfo = "";

    [ObservableProperty]
    private bool _hasFanData;

    // Thermal throttling detection
    [ObservableProperty]
    private string _throttlingWarning = "";

    [ObservableProperty]
    private bool _isThrottling;

    // AI vs Expert Advice visibility
    public bool IsAiConfigured => _aiAdvisor?.IsConfigured ?? false;
    public bool ShowExpertAdvice => !IsAiConfigured;

    // AI Advisor
    [ObservableProperty]
    private string _aiAdvice = "";

    [ObservableProperty]
    private bool _hasAiAdvice;

    [ObservableProperty]
    private bool _isAiAnalyzing;

    [ObservableProperty]
    private List<AiAdviceSection> _aiSections = new();

    public bool HasAiSections => AiSections?.Count > 0;

    partial void OnAiSectionsChanged(List<AiAdviceSection> value) => OnPropertyChanged(nameof(HasAiSections));


    public ObservableCollection<TemperatureReading> Readings { get; } = new();

    public TemperatureViewModel(ITemperatureService temperatureService, ILocalizationService? localization = null, 
        IAIAdvisorService? aiAdvisor = null)
    {
        _temperatureService = temperatureService;
        _localization = localization;
        _aiAdvisor = aiAdvisor;
        if (_localization != null)
            _localization.LanguageChanged += OnLanguageChanged;
        MonitoringStatus = L("temperature.notStarted");
        
        // Initialize CPU/RAM usage monitoring and load system info
        LoadSystemInfo();
        InitializeUsageMonitor();
    }

    private void InitializeUsageMonitor()
    {
        // Prime GetSystemTimes baseline so the first 1s tick already has a valid delta
        if (OperatingSystem.IsWindows())
        {
            try
            {
                if (GetSystemTimes(out var idleFt, out var kernelFt, out var userFt))
                {
                    _prevIdleTime = ToUInt64(idleFt);
                    _prevKernelTime = ToUInt64(kernelFt);
                    _prevUserTime = ToUInt64(userFt);
                    _hasPrevSystemTimes = true;
                }
            }
            catch { /* ignore */ }
        }

        _usageTimer = new System.Timers.Timer(1000);
        _usageTimer.Elapsed += (s, e) => UpdateUsage();
        _usageTimer.Start();
    }

    private void LoadSystemInfo()
    {
        try
        {
            CpuName = TemperatureService.GetFriendlyCpuName();
        }
        catch (Exception ex) { Serilog.Log.Debug(ex, "[Temperature] LoadSystemInfo failed"); }
    }

    private int _usageBusy;

    private void UpdateUsage()
    {
        // Skip tick if disposed or previous poll still running
        if (_disposed || Interlocked.CompareExchange(ref _usageBusy, 1, 0) != 0) return;

        try
        {
            var (cpuVal, totalMem, usedMem, ramPct) = SampleSystemUsage();

            // Update duration (thread-safe reads across timer & UI threads)
            string? durationStr = null;
            if (Volatile.Read(ref _monitoringActiveFlag))
            {
                var startTicks = Interlocked.Read(ref _monitoringStartTicks);
                if (startTicks > 0)
                {
                    var duration = DateTime.Now - new DateTime(startTicks);
                    durationStr = $"{duration.Minutes:D2}:{duration.Seconds:D2}";
                }
            }

            // Marshal to UI thread
            RunOnUi(() =>
            {
                CpuUsage = cpuVal;
                RamTotal = totalMem;
                RamUsed = usedMem;
                RamUsage = ramPct;
                if (durationStr != null)
                    MonitoringDuration = durationStr;
            });
        }
        catch (Exception ex) { Serilog.Log.Debug(ex, "[Temperature] Native usage poll failed"); }
        finally
        {
            Interlocked.Exchange(ref _usageBusy, 0);
        }
    }

    internal (double CpuPercent, double TotalGb, double UsedGb, double RamPercent) SampleSystemUsage()
    {
        double cpuVal = 0;
        if (OperatingSystem.IsWindows() &&
            GetSystemTimes(out var idleFt, out var kernelFt, out var userFt))
        {
            var curIdle = ToUInt64(idleFt);
            var curKernel = ToUInt64(kernelFt);
            var curUser = ToUInt64(userFt);

            if (_hasPrevSystemTimes)
            {
                cpuVal = ComputeCpuPercent(_prevIdleTime, _prevKernelTime, _prevUserTime, curIdle, curKernel, curUser);
            }

            _prevIdleTime = curIdle;
            _prevKernelTime = curKernel;
            _prevUserTime = curUser;
            _hasPrevSystemTimes = true;
        }

        TryReadMemoryUsage(out var totalGb, out var usedGb, out var ramPct);
        return (cpuVal, totalGb, usedGb, ramPct);
    }

    internal static double ComputeCpuPercent(
        ulong prevIdle, ulong prevKernel, ulong prevUser,
        ulong curIdle, ulong curKernel, ulong curUser)
    {
        if (curIdle < prevIdle || curKernel < prevKernel || curUser < prevUser)
            return 0;

        var idleDelta = curIdle - prevIdle;
        var kernelDelta = curKernel - prevKernel;
        var userDelta = curUser - prevUser;
        // GetSystemTimes lpKernelTime includes lpIdleTime
        var totalDelta = kernelDelta + userDelta;
        if (totalDelta == 0 || idleDelta > totalDelta)
            return 0;

        return Math.Clamp(100.0 * (totalDelta - idleDelta) / totalDelta, 0.0, 100.0);
    }

    internal static bool TryReadMemoryUsage(out double totalGb, out double usedGb, out double ramPercent)
    {
        totalGb = 0;
        usedGb = 0;
        ramPercent = 0;

        if (!OperatingSystem.IsWindows())
            return false;

        var memStatus = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref memStatus) || memStatus.ullTotalPhys == 0)
            return false;

        const double bytesPerGb = 1024.0 * 1024.0 * 1024.0;
        totalGb = memStatus.ullTotalPhys / bytesPerGb;
        var availGb = memStatus.ullAvailPhys / bytesPerGb;
        usedGb = Math.Max(0, totalGb - availGb);
        ramPercent = Math.Clamp((usedGb / totalGb) * 100.0, 0.0, 100.0);
        return true;
    }

    [RelayCommand]
    private async Task StartMonitoringAsync()
    {
        if (_disposed || IsMonitoring) return;

        _deactivated = false;
        IsMonitoring = true;
        MonitoringStatus = L("temperature.monitoring");
        Interlocked.Exchange(ref _monitoringStartTicks, DateTime.Now.Ticks);
        MaxCpuTemp = 0;
        MaxGpuTemp = 0;
        var cts = new CancellationTokenSource();
        var oldCts = Interlocked.Exchange(ref _cts, cts);
        CancelSafe(oldCts);

        try
        {
            await _temperatureService.StartMonitoringAsync(OnTemperatureUpdate, cts.Token);
        }
        catch (OperationCanceledException)
        {
            MonitoringStatus = L("temperature.stopped");
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "[Temperature] Monitoring failed");
            MonitoringStatus = $"{L("common.error")}: {ex.Message}";
        }
        finally
        {
            var cleared = Interlocked.CompareExchange(ref _cts, null, cts) == cts;
            cts.Dispose();
            if (cleared)
                IsMonitoring = false;
        }
    }

    private void OnTemperatureUpdate(Dictionary<string, float> temps)
    {
        if (_disposed) return;
        RunOnUi(() =>
        {
            if (_disposed) return;

            var desired = new List<(string Name, float Value, string Status, string StatusDisplay)>(temps.Count + 1);
            bool hasCpuTemp = false;
            bool hasGpuTemp = false;
            float maxCpuValue = 0;
            
            foreach (var (name, value) in temps.OrderBy(t => t.Key, StringComparer.Ordinal))
            {
                var status = GetTempStatus(value);
                desired.Add((name, value, status, LocalizeTempStatus(status)));
                var valid = value > 0 && value <= 120;
                
                // Track max temps - check for CPU prefix or CPU in name
                if (name.StartsWith("CPU", StringComparison.OrdinalIgnoreCase) || 
                    name.Contains("CPU", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Core", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Package", StringComparison.OrdinalIgnoreCase))
                {
                    if (valid)
                    {
                        hasCpuTemp = true;
                        if (value > maxCpuValue)
                            maxCpuValue = value;
                        if (value > MaxCpuTemp)
                            MaxCpuTemp = value;
                    }
                }
                
                // Track GPU temps
                if (name.StartsWith("GPU", StringComparison.OrdinalIgnoreCase) || 
                    name.Contains("GPU", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Graphics", StringComparison.OrdinalIgnoreCase))
                {
                    if (valid)
                    {
                        hasGpuTemp = true;
                        if (value > MaxGpuTemp)
                            MaxGpuTemp = value;
                    }
                }
            }
            
            // For Intel integrated GPU, use CPU temp as estimate since they share the same die
            // This is common on laptops with Intel Core Ultra / Intel Graphics
            if (!hasGpuTemp && hasCpuTemp && maxCpuValue > 0)
            {
                if (!desired.Any(d => d.Name.Contains("GPU", StringComparison.Ordinal)))
                {
                    var gpuStatus = GetTempStatus(maxCpuValue);
                    desired.Add(("GPU: Intel iGPU (= CPU)", maxCpuValue, gpuStatus, LocalizeTempStatus(gpuStatus)));
                }
                if (maxCpuValue > MaxGpuTemp)
                    MaxGpuTemp = maxCpuValue;
            }

            // Diff-update Readings in-place so existing sensor objects & WPF containers are reused
            var desiredNames = new HashSet<string>(desired.Select(d => d.Name), StringComparer.Ordinal);
            for (int i = Readings.Count - 1; i >= 0; i--)
            {
                if (!desiredNames.Contains(Readings[i].Name))
                    Readings.RemoveAt(i);
            }

            for (int targetIdx = 0; targetIdx < desired.Count; targetIdx++)
            {
                var (name, value, status, statusDisplay) = desired[targetIdx];
                int existingIdx = -1;
                for (int j = targetIdx; j < Readings.Count; j++)
                {
                    if (string.Equals(Readings[j].Name, name, StringComparison.Ordinal))
                    {
                        existingIdx = j;
                        break;
                    }
                }

                if (existingIdx >= 0)
                {
                    var existing = Readings[existingIdx];
                    existing.Value = value;
                    existing.Status = status;
                    existing.StatusDisplay = statusDisplay;
                    if (existingIdx != targetIdx)
                        Readings.Move(existingIdx, targetIdx);
                }
                else
                {
                    Readings.Insert(targetIdx, new TemperatureReading(name, value, status, statusDisplay));
                }
            }
            
            // Load fan speeds
            _ = LoadFanAndThrottlingDataAsync();
        });
    }

    private async Task LoadFanAndThrottlingDataAsync()
    {
        if (_disposed || Interlocked.CompareExchange(ref _fanLoadingBusy, 1, 0) != 0)
            return;

        try
        {
            // Fan RPM
            var fans = await _temperatureService.GetFanSpeedsAsync();
            if (_disposed) return;

            var hasFan = fans.Count > 0;
            var fanText = hasFan
                ? string.Join(" | ", fans.Select(f => f.Value > 0
                    ? $"{f.Key}: {f.Value:F0} RPM"
                    : $"{f.Key}: ⚠ {L("temperature.fanNotSpinning")}"))
                : L("common.noFanData");

            RunOnUi(() =>
            {
                HasFanData = hasFan;
                FanSpeedInfo = fanText;
            });
            
            // Thermal throttling (only during stress test)
            if (IsStressTesting && MaxCpuTemp > 0)
            {
                var clocks = await _temperatureService.GetCpuClockSpeedsAsync();
                if (_disposed) return;

                if (clocks.Count > 0)
                {
                    // Get the highest "Bus Speed" or base clock
                    var baseClock = clocks.Where(c => c.Key.Contains("Bus")).Select(c => c.Value).FirstOrDefault();
                    var coreClocks = clocks.Where(c => c.Key.StartsWith("Core") || c.Key.StartsWith("CPU Core")).ToList();
                    
                    if (coreClocks.Count > 0)
                    {
                        var avgClock = coreClocks.Average(c => c.Value);
                        var maxClock = coreClocks.Max(c => c.Value);
                        
                        // Use max clock as base reference if no bus speed
                        if (baseClock <= 0) baseClock = maxClock;
                        
                        var (isThrottling, severity, warning) = ExpertAdvisorService.DetectThermalThrottling(
                            baseClock, avgClock, (float)MaxCpuTemp);
                        
                        RunOnUi(() =>
                        {
                            IsThrottling = isThrottling;
                            ThrottlingWarning = warning ?? "";
                        });
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Debug(ex, "[Temperature] Fan/throttling data failed");
        }
        finally
        {
            Interlocked.Exchange(ref _fanLoadingBusy, 0);
        }
    }

    private void RecordTemperatureResult()
    {
        TestStatus status;
        string details;
        if (Readings.Count == 0 || MaxCpuTemp <= 0)
        {
            status = TestStatus.Warning;
            details = L("temperature.sensorUnavailable");
        }
        else
        {
            status = MaxCpuTemp >= 100
                ? TestStatus.Failed
                : MaxCpuTemp >= 90
                    ? TestStatus.Warning
                    : TestStatus.Passed;
            details = $"CPU max: {MaxCpuTemp:F0}°C | GPU max: {MaxGpuTemp:F0}°C";
        }
        bool usedHardwareMonitor = _temperatureService is not TemperatureService ts || ts.LastReadUsedHardwareMonitor;
        var lhmDict = new Dictionary<string, float>();
        if (usedHardwareMonitor)
        {
            if (MaxCpuTemp > 0) lhmDict["CPU Package"] = (float)MaxCpuTemp;
            if (MaxGpuTemp > 0) lhmDict["GPU"] = (float)MaxGpuTemp;
        }
        var acpiZones = TemperatureService.ReadAcpiThermalZonesCelsius();
        var tempVer = PerTestCrossVerifier.VerifyTemperature(lhmDict, acpiZones);
        if (!usedHardwareMonitor && tempVer.Sources.Count == 1 && !tempVer.DowngradedToNeedsVerification)
        {
            tempVer = tempVer with
            {
                Summary = LOr("crossCheck.singleAcpiSource",
                    "Single ACPI thermal sensor reported (no independent sensor cross-check)")
            };
        }
        TestResultsStore.Instance.UpdateContext(ctx =>
        {
            if (MaxCpuTemp > 0) ctx.PeakCpuTempC = MaxCpuTemp;
        });
        TestResultsStore.Instance.UpdateResult(TestNames.Temperature, status, details, TestSource.Manual, tempVer);
    }

    [RelayCommand]
    private void StopMonitoring()
    {
        CancelSafe(Volatile.Read(ref _cts));
        MonitoringStatus = L("temperature.stopped");

        RecordTemperatureResult();

        // Get AI Advice asynchronously
        _ = GetAiAdviceAsync();
    }

    private async Task GetAiAdviceAsync()
    {
        if (_disposed) return;
        if (_aiAdvisor == null)
        {
            AiAdvice = L("temperature.aiNotAvailable");
            HasAiAdvice = false;
            return;
        }
        
        if (!_aiAdvisor.IsConfigured)
        {
            AiAdvice = L("temperature.aiNotConfigured");
            HasAiAdvice = false;
            return;
        }

        IsAiAnalyzing = true;
        AiAdvice = L("temperature.aiAnalyzing");
        AiSections = new List<AiAdviceSection>();

        try
        {
            // Get SSD temp from readings if available
            double ssdTemp = 0;
            var ssdReading = Readings.FirstOrDefault(r => r.Name.Contains("SSD", StringComparison.OrdinalIgnoreCase) 
                || r.Name.Contains("NVMe", StringComparison.OrdinalIgnoreCase)
                || r.Name.Contains("Disk", StringComparison.OrdinalIgnoreCase));
            if (ssdReading != null)
                ssdTemp = ssdReading.Value;

            var result = await _aiAdvisor.AnalyzeTemperatureAsync(
                MaxCpuTemp, MaxGpuTemp, ssdTemp,
                CpuUsage, RamUsage,
                IsStressTesting, MonitoringDuration);
            if (_disposed) return;

            if (result.Success)
            {
                AiAdvice = result.RawResponse;
                AiSections = AiResponseParser.Parse(result.RawResponse)
                    .Select(s => new AiAdviceSection
                    {
                        Icon = s.Icon,
                        Title = s.Title,
                        Content = s.Content,
                        IconColor = s.IconColor
                    }).ToList();
                HasAiAdvice = true;
            }
            else
            {
                AiAdvice = $"{L("common.error")}: {result.ErrorMessage}";
                HasAiAdvice = false;
            }
        }
        catch (Exception ex)
        {
            AiAdvice = $"{L("common.error")}: {ex.Message}";
            HasAiAdvice = false;
        }
        finally
        {
            IsAiAnalyzing = false;
        }
    }

    [RelayCommand]
    private async Task RefreshOnceAsync()
    {
        if (_disposed) return;
        MonitoringStatus = L("temperature.reading");
        var temps = await _temperatureService.GetTemperaturesAsync();
        if (_disposed) return;
        OnTemperatureUpdate(temps);
        RunOnUi(() =>
        {
            if (_disposed) return;
            MonitoringStatus = L("temperature.updated");
            RecordTemperatureResult();
        });

        // Get AI Advice after reading temperatures
        _ = GetAiAdviceAsync();
    }

    [RelayCommand]
    private async Task StartStressTestAsync()
    {
        if (_disposed || IsStressTesting || Interlocked.CompareExchange(ref _isStartingStress, 1, 0) != 0)
            return;

        _deactivated = false;

        try
        {
            var mainWindow = System.Windows.Application.Current?.MainWindow;
            var owner = mainWindow is { IsLoaded: true } ? mainWindow : null;
            var confirmed = ConfirmDialog.ShowConfirm(
                L("temperature.stressConfirmTitle"),
                L("temperature.stressConfirmMessage"),
                L("temperature.stressConfirmStart"),
                L("dialog.no"),
                owner);
            if (!confirmed || _disposed || _deactivated) return;

            IsStressTesting = true;
            MonitoringStatus = L("temperature.stressRunning");
            var stressCts = new CancellationTokenSource();
            var oldStressCts = Interlocked.Exchange(ref _stressCts, stressCts);
            CancelSafe(oldStressCts);

            // Start monitoring if not already
            if (!IsMonitoring)
            {
                _ = StartMonitoringAsync();
            }

            // Run CPU stress test
            var tasks = new List<Task>();
            int threadCount = Environment.ProcessorCount;

            for (int i = 0; i < threadCount; i++)
            {
                tasks.Add(Task.Run(() => StressWorker(stressCts.Token), stressCts.Token));
            }

            var wasCancelled = false;
            try
            {
                await Task.WhenAll(tasks);
            }
            catch (OperationCanceledException)
            {
                wasCancelled = true;
            }
            catch (Exception ex)
            {
                Serilog.Log.Warning(ex, "[Temperature] Stress test failed");
                MonitoringStatus = $"{L("common.error")}: {ex.Message}";
            }
            finally
            {
                var cleared = Interlocked.CompareExchange(ref _stressCts, null, stressCts) == stressCts;
                var cancelled = wasCancelled || stressCts.IsCancellationRequested;
                stressCts.Dispose();
                if (cleared)
                {
                    IsStressTesting = false;
                    MonitoringStatus = cancelled
                        ? L("temperature.stressStopped")
                        : L("temperature.stressComplete");
                    RunOnUi(() =>
                    {
                        if (!_disposed) RecordTemperatureResult();
                    });
                }
            }
        }
        finally
        {
            Interlocked.Exchange(ref _isStartingStress, 0);
        }
    }

    private void StressWorker(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            // CPU intensive work
            double result = 0;
            for (int i = 0; i < 1000000 && !ct.IsCancellationRequested; i++)
            {
                result += Math.Sqrt(i) * Math.Sin(i) * Math.Cos(i);
            }
        }
    }

    [RelayCommand]
    private void StopStressTest()
    {
        CancelSafe(Volatile.Read(ref _stressCts));
        MonitoringStatus = L("temperature.stressStopped");
    }

    private static string GetTempStatus(float temp) => temp switch
    {
        // 0 / negative / absurd = missing sensor (common on VMs), not Critical
        <= 0 or > 120 => "Unavailable",
        < 50 => "Normal",
        < 70 => "Warm",
        < 85 => "Hot",
        _ => "Critical"
    };

    /// <summary>Display string for max CPU — N/A when no valid reading.</summary>
    public string MaxCpuTempDisplay => MaxCpuTemp > 0 && MaxCpuTemp <= 120
        ? $"{MaxCpuTemp:F0}°C"
        : "N/A";

    /// <summary>Display string for max GPU — N/A when no valid reading.</summary>
    public string MaxGpuTempDisplay => MaxGpuTemp > 0 && MaxGpuTemp <= 120
        ? $"{MaxGpuTemp:F0}°C"
        : "N/A";

    public bool HasValidMaxCpuTemp => MaxCpuTemp > 0 && MaxCpuTemp <= 120;
    public bool HasValidMaxGpuTemp => MaxGpuTemp > 0 && MaxGpuTemp <= 120;

    /// <summary>Pauses 1s polling timer and stops active monitoring/CPU stress when leaving the tab.</summary>
    public void Deactivate()
    {
        _deactivated = true;
        if (_usageTimer != null)
        {
            _wasPollingUsage = _usageTimer.Enabled;
            _usageTimer.Stop();
        }
        CancelSafe(Volatile.Read(ref _cts));
        CancelSafe(Volatile.Read(ref _stressCts));
    }

    /// <summary>Resumes 1s usage polling when returning to the Temperature tab if it was previously active.</summary>
    public void Activate()
    {
        if (_disposed) return;
        _deactivated = false;
        if (_usageTimer != null && _wasPollingUsage && !_usageTimer.Enabled)
        {
            _usageTimer.Start();
        }
    }

    private void OnLanguageChanged()
    {
        if (_disposed) return;
        RunOnUi(() =>
        {
            if (_disposed || Readings.Count == 0) return;
            for (int i = 0; i < Readings.Count; i++)
            {
                var r = Readings[i];
                r.StatusDisplay = LocalizeTempStatus(r.Status);
            }
        });
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _deactivated = true;
        if (_localization != null)
            _localization.LanguageChanged -= OnLanguageChanged;
        var timer = Interlocked.Exchange(ref _usageTimer, null);
        timer?.Stop();
        timer?.Dispose();
        CancelSafe(Interlocked.Exchange(ref _cts, null));
        CancelSafe(Interlocked.Exchange(ref _stressCts, null));
        GC.SuppressFinalize(this);
    }
}

public partial class TemperatureReading : ObservableObject
{
    public string Name { get; }

    [ObservableProperty]
    private float _value;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayStatus))]
    private string _status;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayStatus))]
    private string? _statusDisplay;

    public TemperatureReading(string name, float value, string status, string? statusDisplay = null)
    {
        Name = name;
        _value = value;
        _status = status;
        _statusDisplay = statusDisplay;
    }

    public string DisplayStatus => string.IsNullOrEmpty(StatusDisplay) ? Status : StatusDisplay;

    public override string ToString() => Value > 0 && Value <= 120
        ? $"{Name}: {Value:F0}°C ({DisplayStatus})"
        : $"{Name}: N/A ({DisplayStatus})";
}
