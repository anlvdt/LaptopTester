using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.Views;
using System.Collections.ObjectModel;

namespace LaptopTesterPro.UI.ViewModels;

public partial class TemperatureViewModel : ObservableObject, IDisposable
{
    private readonly ITemperatureService _temperatureService;
    private readonly ILocalizationService? _localization;
    private readonly IAIAdvisorService? _aiAdvisor;
    private CancellationTokenSource? _cts;
    private CancellationTokenSource? _stressCts;
    private DateTime _monitoringStartTime;
    private System.Timers.Timer? _usageTimer;
    private bool _wasPollingUsage = true;
    private bool _disposed;

    private string L(string key) => _localization?.Get(key) ?? key;

    [ObservableProperty]
    private bool _isMonitoring;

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
        MonitoringStatus = L("temperature.notStarted");
        
        // Initialize CPU/RAM usage monitoring and load system info
        LoadSystemInfo();
        InitializeUsageMonitor();
    }

    private void InitializeUsageMonitor()
    {
        _usageTimer = new System.Timers.Timer(1000);
        _usageTimer.Elapsed += (s, e) => UpdateUsage();
        _usageTimer.Start();
    }

    private void LoadSystemInfo()
    {
        try
        {
            CpuName = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "Unknown CPU";
        }
        catch (Exception ex) { Serilog.Log.Debug(ex, "[Temperature] LoadSystemInfo failed"); }
    }

    private int _usageBusy;

    private void UpdateUsage()
    {
        // Skip tick if previous WMI query still running (avoid pile-up / UI lag)
        if (System.Threading.Interlocked.CompareExchange(ref _usageBusy, 1, 0) != 0) return;

        try
        {
            // CPU Usage using WMI (thread-pool timer — never block UI)
            using var cpuSearcher = new System.Management.ManagementObjectSearcher(
                "SELECT PercentProcessorTime FROM Win32_PerfFormattedData_PerfOS_Processor WHERE Name='_Total'");
            double cpuVal = 0;
            foreach (var obj in cpuSearcher.Get())
            {
                cpuVal = Convert.ToDouble(obj["PercentProcessorTime"]);
                break;
            }

            // RAM Usage using WMI
            using var memSearcher = new System.Management.ManagementObjectSearcher(
                "SELECT TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem");
            double totalMem = 0, usedMem = 0, ramPct = 0;
            foreach (var obj in memSearcher.Get())
            {
                totalMem = Convert.ToDouble(obj["TotalVisibleMemorySize"]) / (1024 * 1024); // GB
                var freeMem = Convert.ToDouble(obj["FreePhysicalMemory"]) / (1024 * 1024); // GB
                usedMem = totalMem - freeMem;
                if (totalMem > 0) ramPct = (usedMem / totalMem) * 100;
                break;
            }

            // Update duration
            string? durationStr = null;
            if (IsMonitoring)
            {
                var duration = DateTime.Now - _monitoringStartTime;
                durationStr = $"{duration.Minutes:D2}:{duration.Seconds:D2}";
            }

            // Marshal to UI thread
            System.Windows.Application.Current?.Dispatcher?.BeginInvoke(() =>
            {
                if (_disposed) return;
                CpuUsage = cpuVal;
                RamTotal = totalMem;
                RamUsed = usedMem;
                RamUsage = ramPct;
                if (durationStr != null)
                    MonitoringDuration = durationStr;
            });
        }
        catch (Exception ex) { Serilog.Log.Debug(ex, "[Temperature] WMI usage query failed"); }
        finally
        {
            System.Threading.Interlocked.Exchange(ref _usageBusy, 0);
        }
    }

    [RelayCommand]
    private async Task StartMonitoringAsync()
    {
        if (IsMonitoring) return;

        IsMonitoring = true;
        MonitoringStatus = L("temperature.monitoring");
        _monitoringStartTime = DateTime.Now;
        MaxCpuTemp = 0;
        MaxGpuTemp = 0;
        var cts = new CancellationTokenSource();
        var oldCts = Interlocked.Exchange(ref _cts, cts);
        oldCts?.Cancel();
        oldCts?.Dispose();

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
            IsMonitoring = false;
            if (ReferenceEquals(_cts, cts))
                _cts = null;
            cts.Dispose();
        }
    }

    private void OnTemperatureUpdate(Dictionary<string, float> temps)
    {
        if (_disposed) return;
        System.Windows.Application.Current?.Dispatcher?.BeginInvoke(() =>
        {
            if (_disposed) return;
            Readings.Clear();
            bool hasCpuTemp = false;
            bool hasGpuTemp = false;
            float maxCpuValue = 0;
            
            foreach (var (name, value) in temps.OrderBy(t => t.Key))
            {
                Readings.Add(new TemperatureReading(name, value, GetTempStatus(value)));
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
                // Intel iGPU shares die with CPU, so CPU temp is a good approximation
                // Add a note in readings
                if (!Readings.Any(r => r.Name.Contains("GPU")))
                {
                    Readings.Add(new TemperatureReading("GPU: Intel iGPU (= CPU)", maxCpuValue, GetTempStatus(maxCpuValue)));
                }
                MaxGpuTemp = maxCpuValue;
            }
            
            // Load fan speeds
            _ = LoadFanAndThrottlingDataAsync();
        });
    }

    private async Task LoadFanAndThrottlingDataAsync()
    {
        try
        {
            // Fan RPM
            var fans = await _temperatureService.GetFanSpeedsAsync();
            if (fans.Count > 0)
            {
                HasFanData = true;
                var fanStrings = fans.Select(f => f.Value > 0
                    ? $"{f.Key}: {f.Value:F0} RPM"
                    : $"{f.Key}: ⚠ {L("temperature.fanNotSpinning")}");
                FanSpeedInfo = string.Join(" | ", fanStrings);
            }
            else
            {
                HasFanData = false;
                FanSpeedInfo = L("common.noFanData");
            }
            
            // Thermal throttling (only during stress test)
            if (IsStressTesting && MaxCpuTemp > 0)
            {
                var clocks = await _temperatureService.GetCpuClockSpeedsAsync();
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
                        
                        IsThrottling = isThrottling;
                        ThrottlingWarning = warning ?? "";
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Debug(ex, "[Temperature] Fan/throttling data failed");
        }
    }

    [RelayCommand]
    private void StopMonitoring()
    {
        _cts?.Cancel();
        MonitoringStatus = L("temperature.stopped");
        
        // Update TestResultsStore — detect sensor unavailability
        TestStatus status;
        string details;
        if (Readings.Count == 0 || MaxCpuTemp <= 0)
        {
            status = TestStatus.Warning;
            details = L("temperature.sensorUnavailable");
        }
        else
        {
            status = MaxCpuTemp < 85 ? TestStatus.Passed : TestStatus.Warning;
            details = $"CPU max: {MaxCpuTemp:F0}°C | GPU max: {MaxGpuTemp:F0}°C";
        }
        TestResultsStore.Instance.UpdateResult(TestNames.Temperature, status, details);
        
        // Get AI Advice asynchronously
        _ = GetAiAdviceAsync();
    }

    private async Task GetAiAdviceAsync()
    {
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

            if (result.Success)
            {
                AiAdvice = result.RawResponse;
                AiSections = ParseAiSections(result.RawResponse);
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

    private static List<AiAdviceSection> ParseAiSections(string rawResponse)
    {
        return AiResponseParser.Parse(rawResponse)
            .Select(s => new AiAdviceSection
            {
                Icon = s.Icon,
                Title = s.Title,
                Content = s.Content,
                IconColor = s.IconColor
            }).ToList();
    }

    [RelayCommand]
    private async Task RefreshOnceAsync()
    {
        MonitoringStatus = L("temperature.reading");
        var temps = await _temperatureService.GetTemperaturesAsync();
        OnTemperatureUpdate(temps);
        MonitoringStatus = L("temperature.updated");
        
        // Get AI Advice after reading temperatures
        _ = GetAiAdviceAsync();
    }

    [RelayCommand]
    private async Task StartStressTestAsync()
    {
        if (IsStressTesting) return;

        var owner = System.Windows.Application.Current?.MainWindow;
        var confirmed = ConfirmDialog.ShowConfirm(
            L("temperature.stressConfirmTitle"),
            L("temperature.stressConfirmMessage"),
            L("temperature.stressConfirmStart"),
            L("dialog.no"),
            owner);
        if (!confirmed) return;

        IsStressTesting = true;
        MonitoringStatus = L("temperature.stressRunning");
        var stressCts = new CancellationTokenSource();
        var oldStressCts = Interlocked.Exchange(ref _stressCts, stressCts);
        oldStressCts?.Cancel();
        oldStressCts?.Dispose();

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
            IsStressTesting = false;
            if (wasCancelled || stressCts.IsCancellationRequested)
                MonitoringStatus = L("temperature.stressStopped");
            else
                MonitoringStatus = L("temperature.stressComplete");

            if (ReferenceEquals(_stressCts, stressCts))
                _stressCts = null;
            stressCts.Dispose();
        }
    }

    private void StressWorker(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            // CPU intensive work
            double result = 0;
            for (int i = 0; i < 1000000; i++)
            {
                result += Math.Sqrt(i) * Math.Sin(i) * Math.Cos(i);
            }
        }
    }

    [RelayCommand]
    private void StopStressTest()
    {
        _stressCts?.Cancel();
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
        if (_usageTimer != null)
        {
            _wasPollingUsage = _usageTimer.Enabled;
            _usageTimer.Stop();
        }
        _cts?.Cancel();
        _stressCts?.Cancel();
    }

    /// <summary>Resumes 1s usage polling when returning to the Temperature tab if it was previously active.</summary>
    public void Activate()
    {
        if (_disposed) return;
        if (_usageTimer != null && _wasPollingUsage && !_usageTimer.Enabled)
        {
            _usageTimer.Start();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _usageTimer?.Stop();
        _usageTimer?.Dispose();
        _usageTimer = null;
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        _stressCts?.Cancel();
        _stressCts?.Dispose();
        _stressCts = null;
    }
}

public record TemperatureReading(string Name, float Value, string Status);
