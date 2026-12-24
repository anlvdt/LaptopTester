using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI;
using LaptopTesterPro.UI.Views;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Media;

namespace LaptopTesterPro.UI.ViewModels;

public partial class BenchmarkViewModel : ObservableObject, IDisposable
{
    private readonly IBenchmarkService? _benchmarkService;
    private readonly IHardwareService? _hardwareService;
    private readonly IExpertAdvisorService? _advisorService;
    private readonly ILocalizationService? _localization;
    private readonly IBenchmarkReferenceService? _referenceService;
    private readonly IAIAdvisorService? _aiAdvisorService;
    private readonly ITemperatureService? _temperatureService;
    private CancellationTokenSource? _cts;
    private System.Timers.Timer? _realtimeTimer;
    private bool _disposed;
    private bool _cpuRan;
    private bool _gpuRan;
    private double _cpuTempC;
    private double _gpuTempC;
    private bool _cpuOverheated;
    private bool _gpuOverheated;
    private bool _gpuIsWarp;
    private string _cpuDetails = "";
    private string _gpuDetails = "";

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
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

    private static bool? TryReadIsOnAcPower()
    {
        if (!OperatingSystem.IsWindows()) return null;
        try
        {
            if (GetSystemPowerStatus(out var s) && s.ACLineStatus is 0 or 1)
                return s.ACLineStatus == 1;
        }
        catch { /* ignore */ }
        return null;
    }

    private void UpdateCrossTestBenchmarkContext(double maxTempC)
    {
        var ac = TryReadIsOnAcPower();
        TestResultsStore.Instance.UpdateContext(ctx =>
        {
            if (maxTempC > 0 && maxTempC <= 120)
                ctx.PeakCpuTempC = ctx.PeakCpuTempC.HasValue ? Math.Max(ctx.PeakCpuTempC.Value, maxTempC) : maxTempC;
            if (ac.HasValue)
                ctx.IsOnAcPower = ac.Value;
        });
    }

    // Localization helper
    private string L(string key) => _localization?.Get(key) ?? key;

    [ObservableProperty] private bool _isTesting;
    [ObservableProperty] private bool _hasResult;
    [ObservableProperty] private bool _hasWarnings;

    // Hardware Info
    [ObservableProperty] private string _cpuName = "";
    [ObservableProperty] private string _gpuName = "";
    [ObservableProperty] private string _gpuVram = "---";
    [ObservableProperty] private string _gpuType = "";
    [ObservableProperty] private string _memoryInfo = "";

    // CPU Scores
    [ObservableProperty] private int _singleCoreScore;
    [ObservableProperty] private int _multiCoreScore;
    [ObservableProperty] private string _singleCoreRating = "";
    [ObservableProperty] private string _multiCoreRating = "";

    // GPU Scores
    [ObservableProperty] private int _gpuScore;
    [ObservableProperty] private string _gpuRating = "";

    // Memory Scores
    [ObservableProperty] private double _memoryReadSpeed;
    [ObservableProperty] private double _memoryWriteSpeed;
    [ObservableProperty] private double _memoryCopySpeed;
    [ObservableProperty] private double _memoryLatency;

    // Progress & Status
    [ObservableProperty] private int _testProgress;
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private string _currentPhase = "";

    // Real-time Stats
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TemperatureDisplay))]
    [NotifyPropertyChangedFor(nameof(HasValidTemperature))]
    private double _temperature;

    public string TemperatureDisplay => Temperature > 0 && Temperature <= 120
        ? $"{Temperature:F0}°C"
        : "N/A";

    public bool HasValidTemperature => Temperature > 0 && Temperature <= 120;
    [ObservableProperty] private double _clockSpeed;
    [ObservableProperty] private double _cpuUsage;
    [ObservableProperty] private double _gpuUsage;
    [ObservableProperty] private bool _isOverheating;

    // Expert Advice
    [ObservableProperty] private string _overallRating = "";
    [ObservableProperty] private int _overallScore;
    [ObservableProperty] private Brush _overallRatingColor = ResolveThemeBrush("TextPrimary", Brushes.Transparent);
    [ObservableProperty] private Brush _overallRatingBackground = ResolveThemeBrush("Surface", Brushes.Transparent);

    internal static Brush ResolveThemeBrush(string resourceKey, Brush fallback)
    {
        try
        {
            if (System.Windows.Application.Current?.TryFindResource(resourceKey) is Brush brush)
                return brush;
        }
        catch { /* design-time / headless test */ }
        return fallback;
    }
    
    // AI Advice
    [ObservableProperty] private string _aiAdvice = "";
    [ObservableProperty] private bool _isLoadingAiAdvice;
    [ObservableProperty] private string _referenceInfo = "";
    
    // AI Advice Sections for better display
    public ObservableCollection<AiAdviceSection> AiSections { get; } = new();
    
    [ObservableProperty] private bool _hasAiSections;
    

    // VM Detection
    public bool IsVirtualMachine => VmDetectionService.IsVirtualMachine;
    public string VmWarningMessage => VmDetectionService.WarningMessage;

    // AI vs Expert Advice visibility
    public bool IsAiConfigured => _aiAdvisorService?.IsConfigured ?? false;
    public bool ShowExpertAdvice => !IsAiConfigured;

    // Collections
    public ObservableCollection<CpuComparisonItem> CpuComparisons { get; } = new();
    public ObservableCollection<string> SuitableUseCases { get; } = new();
    public ObservableCollection<string> Warnings { get; } = new();

    public BenchmarkViewModel() : this(null, null, null, null, null, null, null) { }

    public BenchmarkViewModel(IBenchmarkService? benchmarkService, IHardwareService? hardwareService, 
        IExpertAdvisorService? advisorService, ILocalizationService? localization,
        IBenchmarkReferenceService? referenceService = null, IAIAdvisorService? aiAdvisorService = null,
        ITemperatureService? temperatureService = null)
    {
        _benchmarkService = benchmarkService;
        _hardwareService = hardwareService;
        _advisorService = advisorService;
        _localization = localization;
        _referenceService = referenceService ?? new BenchmarkReferenceService();
        _aiAdvisorService = aiAdvisorService;
        _temperatureService = temperatureService;
        
        StatusMessage = L("benchmark.clickToStart");
        _ = LoadHardwareInfoAsync(); // Fire-and-forget with async Task
        InitializeComparisons();
        _ = LoadRealtimeStatsAsync();
    }

    private async Task LoadRealtimeStatsAsync()
    {
        if (_hardwareService == null && _temperatureService == null) return;
        
        try
        {
            if (_hardwareService != null)
            {
                var cpuInfo = await _hardwareService.GetCpuInfoAsync();
                if (_disposed) return;
                ClockSpeed = cpuInfo.MaxClockSpeed;
                _lastClockSpeed = cpuInfo.MaxClockSpeed;
                CpuUsage = 5;
            }

            if (_temperatureService != null)
            {
                var temps = await _temperatureService.GetTemperaturesAsync();
                if (_disposed) return;
                var cpuTemp = ExtractCpuTemp(temps);
                if (cpuTemp > 0)
                {
                    _lastTemperature = cpuTemp;
                    Temperature = cpuTemp;
                }

                var clocks = await _temperatureService.GetCpuClockSpeedsAsync();
                if (_disposed) return;
                var liveClock = clocks.Values.Where(v => v > 0).DefaultIfEmpty(0).Average();
                if (liveClock > 0)
                {
                    _lastClockSpeed = Math.Round(liveClock, 0);
                    ClockSpeed = _lastClockSpeed;
                }
            }
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[BenchmarkViewModel] Ignore errors : {ex.Message}"); }
    }

    private static double ExtractCpuTemp(Dictionary<string, float>? temps)
    {
        if (temps == null || temps.Count == 0) return 0;
        var cpuTemps = temps
            .Where(kv => kv.Value > 0 && kv.Value <= 120 &&
                         (kv.Key.StartsWith("CPU", StringComparison.OrdinalIgnoreCase) ||
                          kv.Key.Contains("Package", StringComparison.OrdinalIgnoreCase) ||
                          kv.Key.Contains("Core", StringComparison.OrdinalIgnoreCase)))
            .Select(kv => (double)kv.Value)
            .ToList();
        return cpuTemps.Count > 0 ? Math.Round(cpuTemps.Max(), 1) : 0;
    }

    private static void CancelSafe(CancellationTokenSource? cts)
    {
        if (cts == null) return;
        try { cts.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    private Task RunOnUiAsync(Action action)
    {
        if (_disposed) return Task.CompletedTask;
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            return dispatcher.InvokeAsync(() =>
            {
                if (!_disposed) action();
            }).Task;
        }

        if (dispatcher == null || dispatcher.CheckAccess())
            action();
        return Task.CompletedTask;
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

    private void StartRealtimeMonitoring()
    {
        StopRealtimeMonitoring();
        var timer = new System.Timers.Timer(500); // Update every 500ms
        timer.Elapsed += (s, e) => UpdateRealtimeStats();
        _realtimeTimer = timer;
        timer.Start();
    }

    private void StopRealtimeMonitoring()
    {
        var timer = Interlocked.Exchange(ref _realtimeTimer, null);
        timer?.Stop();
        timer?.Dispose();
    }

    private double _lastTemperature;
    private double _lastClockSpeed;
    private double _lastCpuUsage;
    private double _lastGpuUsage;
    private int _statsBusy; // reentrancy guard for 500ms timer + slow WMI

    private void UpdateRealtimeStats()
    {
        if (_disposed || !IsTesting) return;
        // Never run WMI on UI thread — timer callback + Dispatcher.Invoke was janking the UI
        if (System.Threading.Interlocked.CompareExchange(ref _statsBusy, 1, 0) != 0) return;

        _ = Task.Run(async () =>
        {
            try
            {
                if (_disposed || !IsTesting) return;

                double cpu = _lastCpuUsage;
                try
                {
                    foreach (var obj in NativeWmiClient.Query(
                        "SELECT PercentProcessorTime FROM Win32_PerfFormattedData_PerfOS_Processor WHERE Name='_Total'"))
                    {
                        if (obj.GetValueOrDefault("PercentProcessorTime") is object val)
                            cpu = Convert.ToDouble(val, CultureInfo.InvariantCulture);
                        break;
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[BenchmarkViewModel] CPU usage WMI failed: {ex.Message}");
                }

                double liveTemp = _lastTemperature;
                double liveClock = _lastClockSpeed;
                if (_temperatureService != null)
                {
                    try
                    {
                        var temps = await _temperatureService.GetTemperaturesAsync().ConfigureAwait(false);
                        var t = ExtractCpuTemp(temps);
                        if (t > 0) liveTemp = t;

                        var clocks = await _temperatureService.GetCpuClockSpeedsAsync().ConfigureAwait(false);
                        var avgClk = clocks.Values.Where(v => v > 0).DefaultIfEmpty(0).Average();
                        if (avgClk > 0) liveClock = Math.Round(avgClk, 0);
                    }
                    catch { /* keep last known stats */ }
                }

                if (_disposed || !IsTesting) return;

                await RunOnUiAsync(() =>
                {
                    if (_disposed || !IsTesting) return;
                    _lastCpuUsage = cpu;
                    CpuUsage = cpu;
                    if (liveTemp > 0)
                    {
                        _lastTemperature = liveTemp;
                        Temperature = liveTemp;
                    }
                    if (liveClock > 0)
                    {
                        _lastClockSpeed = liveClock;
                        ClockSpeed = liveClock;
                    }
                    IsOverheating = _lastTemperature > 90 && _lastTemperature <= 120;
                    if (IsOverheating)
                    {
                        if (CurrentPhase == "CPU Benchmark") _cpuOverheated = true;
                        else if (CurrentPhase == "GPU Benchmark") _gpuOverheated = true;
                    }
                }).ConfigureAwait(false);

                await UpdateGpuLoadAsync().ConfigureAwait(false);
            }
            finally
            {
                System.Threading.Interlocked.Exchange(ref _statsBusy, 0);
            }
        });
    }

    private void RestoreLastStats()
    {
        // Restore last known values after benchmark completes
        if (_lastTemperature > 0) Temperature = _lastTemperature;
        if (_lastClockSpeed > 0) ClockSpeed = _lastClockSpeed;
        if (_lastCpuUsage > 0) CpuUsage = _lastCpuUsage;
        if (_lastGpuUsage > 0) GpuUsage = _lastGpuUsage;
    }

    private async Task UpdateGpuLoadAsync()
    {
        if (_disposed || _temperatureService == null || !IsTesting) return;
        try
        {
            var load = await _temperatureService.GetGpuLoadPercentAsync().ConfigureAwait(false);
            if (_disposed || !IsTesting) return;

            await RunOnUiAsync(() =>
            {
                if (_disposed || !IsTesting) return;
                _lastGpuUsage = load;
                GpuUsage = load;
            }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[BenchmarkViewModel] GPU load read failed: {ex.Message}");
        }
    }

    private async Task LoadHardwareInfoAsync()
    {
        try
        {
            if (_hardwareService == null)
            {
                CpuName = L("benchmark.serviceError");
                GpuName = L("benchmark.serviceError");
                GpuVram = "---";
                GpuType = "";
                MemoryInfo = L("benchmark.serviceError");
                return;
            }

            var cpuInfo = await _hardwareService.GetCpuInfoAsync();
            if (_disposed) return;
            CpuName = cpuInfo.Name;

            var gpuList = await _hardwareService.GetGpuInfoAsync();
            if (_disposed) return;
            var gpuInfo = HardwareService.SelectPrimaryGpu(gpuList);
            if (gpuInfo != null)
            {
                GpuName = gpuInfo.Name;
                var vramGB = gpuInfo.VideoMemory / (1024.0 * 1024 * 1024);
                GpuVram = vramGB > 0.5 ? $"{vramGB:F0}GB" : L("benchmark.shared");
                GpuType = gpuInfo.Name.ToLower().Contains("intel") || gpuInfo.Name.ToLower().Contains("amd radeon graphics") 
                    ? L("benchmark.integrated") : L("benchmark.discrete");
            }

            var ramInfo = await _hardwareService.GetRamInfoAsync();
            if (_disposed) return;
            var totalGB = ramInfo.TotalCapacity / (1024.0 * 1024 * 1024);
            var rawType = ramInfo.MemoryType?.Trim();
            var hasType = !string.IsNullOrWhiteSpace(rawType) &&
                          !rawType.Equals("Unknown", StringComparison.OrdinalIgnoreCase);
            MemoryInfo = ramInfo.Speed > 0
                ? $"{totalGB:F0}GB {(hasType ? rawType : "DDR")}-{ramInfo.Speed}"
                : hasType
                    ? $"{totalGB:F0}GB {rawType}"
                    : $"{totalGB:F0}GB";
        }
        catch (Exception ex)
        {
            CpuName = $"{L("common.error")}: {ex.Message}";
            GpuName = L("hardware.errorLoadingGpu");
            MemoryInfo = L("hardware.errorLoadingRam");
        }
    }

    private void InitializeComparisons()
    {
        // Reference CPUs for comparison (2026 standards)
        CpuComparisons.Clear();
        CpuComparisons.Add(new CpuComparisonItem("i9-14900K", 3200, 0, false));
        CpuComparisons.Add(new CpuComparisonItem("Ryzen 9 7950X", 2900, 0, false));
        CpuComparisons.Add(new CpuComparisonItem("i7-13700K", 2500, 0, false));
        CpuComparisons.Add(new CpuComparisonItem("i5-13600K", 2100, 0, false));
        CpuComparisons.Add(new CpuComparisonItem("Ryzen 5 7600X", 1900, 0, false));
        CpuComparisons.Add(new CpuComparisonItem(L("benchmark.yourCpu"), 0, 0, true));
    }


    [RelayCommand]
    private async Task RunAllBenchmarksAsync()
    {
        if (_disposed || IsTesting) return;

        var cts = new CancellationTokenSource();
        var oldCts = Interlocked.Exchange(ref _cts, cts);
        CancelSafe(oldCts);
        IsTesting = true;
        TestProgress = 0;
        ResetScores();
        StartRealtimeMonitoring();

        try
        {
            // CPU Benchmark (0-50%)
            CurrentPhase = "CPU Benchmark";
            StatusMessage = L("benchmark.testingSingleCore");
            await RunCpuBenchmarkInternalAsync(new Progress<int>(p => TestProgress = p / 2), cts.Token);

            // GPU Benchmark (50-75%)
            CurrentPhase = "GPU Benchmark";
            StatusMessage = L("benchmark.testingGpu");
            await RunGpuBenchmarkInternalAsync(new Progress<int>(p => TestProgress = 50 + p / 4), cts.Token);

            // Memory Benchmark (75-100%)
            CurrentPhase = "Memory Benchmark";
            StatusMessage = L("benchmark.testingMemory");
            await RunMemoryBenchmarkInternalAsync(new Progress<int>(p => TestProgress = 75 + p / 4), cts.Token);

            CalculateOverallScore();
            StatusMessage = L("benchmark.complete");
        }
        catch (OperationCanceledException)
        {
            StatusMessage = L("benchmark.stopped");
        }
        catch (Exception ex)
        {
            StatusMessage = $"{L("common.error")}: {ex.Message}";
            if (CurrentPhase == "CPU Benchmark")
                TestResultsStore.Instance.UpdateResult(TestNames.CPUBenchmark, TestStatus.Failed, ex.Message);
            else if (CurrentPhase == "GPU Benchmark")
                TestResultsStore.Instance.UpdateResult(TestNames.GPUBenchmark, TestStatus.Failed, ex.Message);
        }
        finally
        {
            var cleared = Interlocked.CompareExchange(ref _cts, null, cts) == cts;
            cts.Dispose();
            if (cleared)
            {
                StopRealtimeMonitoring();
                RestoreLastStats();
                IsTesting = false;
                CurrentPhase = "";
            }
        }
    }

    [RelayCommand]
    private async Task RunCpuBenchmarkAsync()
    {
        if (_disposed || IsTesting) return;

        var cts = new CancellationTokenSource();
        var oldCts = Interlocked.Exchange(ref _cts, cts);
        CancelSafe(oldCts);
        IsTesting = true;
        TestProgress = 0;
        SingleCoreScore = 0;
        MultiCoreScore = 0;
        _cpuRan = false;
        _cpuTempC = 0;
        _cpuOverheated = false;
        _cpuDetails = "";
        StartRealtimeMonitoring();

        try
        {
            CurrentPhase = "CPU Benchmark";
            await RunCpuBenchmarkInternalAsync(new Progress<int>(p => TestProgress = p), cts.Token);
            CalculateOverallScore();
        }
        catch (OperationCanceledException)
        {
            StatusMessage = L("benchmark.stopped");
        }
        catch (Exception ex)
        {
            StatusMessage = $"{L("common.error")}: {ex.Message}";
            TestResultsStore.Instance.UpdateResult(TestNames.CPUBenchmark, TestStatus.Failed, ex.Message);
        }
        finally
        {
            var cleared = Interlocked.CompareExchange(ref _cts, null, cts) == cts;
            cts.Dispose();
            if (cleared)
            {
                StopRealtimeMonitoring();
                RestoreLastStats();
                IsTesting = false;
                CurrentPhase = "";
            }
        }
    }

    [RelayCommand]
    private async Task RunGpuBenchmarkAsync()
    {
        if (_disposed || IsTesting) return;

        var cts = new CancellationTokenSource();
        var oldCts = Interlocked.Exchange(ref _cts, cts);
        CancelSafe(oldCts);
        IsTesting = true;
        TestProgress = 0;
        GpuScore = 0;
        _gpuRan = false;
        _gpuTempC = 0;
        _gpuOverheated = false;
        _gpuIsWarp = false;
        _gpuDetails = "";
        StartRealtimeMonitoring();

        try
        {
            CurrentPhase = "GPU Benchmark";
            await RunGpuBenchmarkInternalAsync(new Progress<int>(p => TestProgress = p), cts.Token);
            CalculateOverallScore();
        }
        catch (OperationCanceledException)
        {
            StatusMessage = L("benchmark.stopped");
        }
        catch (Exception ex)
        {
            StatusMessage = $"{L("common.error")}: {ex.Message}";
            TestResultsStore.Instance.UpdateResult(TestNames.GPUBenchmark, TestStatus.Failed, ex.Message);
        }
        finally
        {
            var cleared = Interlocked.CompareExchange(ref _cts, null, cts) == cts;
            cts.Dispose();
            if (cleared)
            {
                StopRealtimeMonitoring();
                RestoreLastStats();
                IsTesting = false;
                CurrentPhase = "";
            }
        }
    }

    [RelayCommand]
    private async Task RunMemoryBenchmarkAsync()
    {
        if (_disposed || IsTesting) return;

        var cts = new CancellationTokenSource();
        var oldCts = Interlocked.Exchange(ref _cts, cts);
        CancelSafe(oldCts);
        IsTesting = true;
        TestProgress = 0;
        MemoryReadSpeed = 0;
        MemoryWriteSpeed = 0;
        StartRealtimeMonitoring();

        try
        {
            CurrentPhase = "Memory Benchmark";
            await RunMemoryBenchmarkInternalAsync(new Progress<int>(p => TestProgress = p), cts.Token);
            CalculateOverallScore();
        }
        catch (OperationCanceledException)
        {
            StatusMessage = L("benchmark.stopped");
        }
        catch (Exception ex)
        {
            StatusMessage = $"{L("common.error")}: {ex.Message}";
        }
        finally
        {
            var cleared = Interlocked.CompareExchange(ref _cts, null, cts) == cts;
            cts.Dispose();
            if (cleared)
            {
                StopRealtimeMonitoring();
                RestoreLastStats();
                IsTesting = false;
                CurrentPhase = "";
            }
        }
    }

    private async Task RunCpuBenchmarkInternalAsync(IProgress<int> progress, CancellationToken ct)
    {
        StatusMessage = L("benchmark.testingSingleCore");

        if (_benchmarkService == null)
        {
            StatusMessage = L("error.benchmarkService");
            return;
        }

        var result = await _benchmarkService.RunCpuBenchmarkAsync(progress, ct);
        _cpuRan = true;
        SingleCoreScore = result.SingleCoreScore;
        MultiCoreScore = result.MultiCoreScore;
        _cpuTempC = result.MaxTempC;
        
        // Store real values from benchmark result
        _lastTemperature = result.MaxTempC > 0 ? result.MaxTempC : _lastTemperature;
        _lastClockSpeed = result.AvgClockMHz > 0 ? result.AvgClockMHz : _lastClockSpeed;
        Temperature = _lastTemperature;
        ClockSpeed = _lastClockSpeed;
        var cpuOverheated = result.MaxTempC > 90 && result.MaxTempC <= 120;
        _cpuOverheated |= cpuOverheated;
        IsOverheating = cpuOverheated;
        UpdateCrossTestBenchmarkContext(_lastTemperature);

        // Update ratings
        SingleCoreRating = GetSingleCoreRating(SingleCoreScore);
        MultiCoreRating = GetMultiCoreRating(MultiCoreScore);
        
        // Update comparison chart
        UpdateCpuComparison(SingleCoreScore);

        StatusMessage = $"CPU: S:{SingleCoreScore:N0} M:{MultiCoreScore:N0}";
        _cpuDetails = $"Single: {SingleCoreScore:N0} | Multi: {MultiCoreScore:N0}";

        var cpuStatus = (SingleCoreScore <= 0 || MultiCoreScore <= 0)
            ? TestStatus.Failed
            : _cpuOverheated
                ? TestStatus.Warning
                : TestStatus.Passed;
        TestResultsStore.Instance.UpdateResult(TestNames.CPUBenchmark, cpuStatus, _cpuDetails);
    }

    private async Task RunGpuBenchmarkInternalAsync(IProgress<int> progress, CancellationToken ct)
    {
        StatusMessage = L("benchmark.testingGpu");

        if (_benchmarkService == null)
        {
            StatusMessage = L("error.benchmarkService");
            return;
        }

        var result = await _benchmarkService.RunGpuBenchmarkAsync(progress, ct);
        _gpuRan = true;
        GpuScore = result.Score;
        _gpuTempC = result.MaxTempC;
        _gpuIsWarp = result.IsWarpDevice;
        
        // Store real values from benchmark result
        _lastTemperature = result.MaxTempC > 0 ? result.MaxTempC : _lastTemperature;
        Temperature = _lastTemperature;
        var gpuOverheated = result.MaxTempC > 90 && result.MaxTempC <= 120;
        _gpuOverheated |= gpuOverheated;
        IsOverheating = gpuOverheated;
        UpdateCrossTestBenchmarkContext(_lastTemperature);

        // Prefer service rating (DX12 scale) localized when present; else map by score bands
        GpuRating = !string.IsNullOrWhiteSpace(result.Rating) ? LocalizeRating(result.Rating) : GetGpuRating(GpuScore);
        StatusMessage = string.IsNullOrWhiteSpace(result.Disclaimer)
            ? $"GPU: {GpuScore:N0} pts"
            : $"GPU: {GpuScore:N0} pts · {result.Disclaimer}";
        _gpuDetails = string.IsNullOrWhiteSpace(result.Disclaimer)
            ? $"Score: {GpuScore:N0} | {GpuRating}"
            : $"Score: {GpuScore:N0} | {GpuRating} | {result.Disclaimer}";

        var gpuStatus = (GpuScore <= 0 || result.IsWarpDevice)
            ? TestStatus.Failed
            : _gpuOverheated
                ? TestStatus.Warning
                : TestStatus.Passed;
        TestResultsStore.Instance.UpdateResult(TestNames.GPUBenchmark, gpuStatus, _gpuDetails);
    }

    private async Task RunMemoryBenchmarkInternalAsync(IProgress<int> progress, CancellationToken ct)
    {
        StatusMessage = L("benchmark.testingMemory");

        if (_benchmarkService == null)
        {
            StatusMessage = L("error.benchmarkService");
            return;
        }

        var result = await _benchmarkService.RunMemoryBenchmarkAsync(progress, ct);
        MemoryReadSpeed = result.ReadMBps;
        MemoryWriteSpeed = result.WriteMBps;
        MemoryCopySpeed = result.CopyMBps;
        MemoryLatency = result.LatencyNs;

        StatusMessage = $"RAM: R:{MemoryReadSpeed:N0} W:{MemoryWriteSpeed:N0} MB/s";

        var ramStatus = MemoryReadSpeed <= 0 ? TestStatus.Failed : TestStatus.Passed;
        TestResultsStore.Instance.UpdateResult(TestNames.RAM, ramStatus, 
            $"R:{MemoryReadSpeed:N0} W:{MemoryWriteSpeed:N0} MB/s | {MemoryLatency:F1}ns");
    }

    [RelayCommand]
    private void StopBenchmark()
    {
        CancelSafe(Volatile.Read(ref _cts));
        StopRealtimeMonitoring();
        IsTesting = false;
        StatusMessage = L("benchmark.stopped");
        CurrentPhase = "";
    }

    private void ResetScores()
    {
        SingleCoreScore = 0;
        MultiCoreScore = 0;
        GpuScore = 0;
        MemoryReadSpeed = 0;
        MemoryWriteSpeed = 0;
        MemoryCopySpeed = 0;
        MemoryLatency = 0;
        // Don't reset real-time stats - they should persist after benchmark
        // Temperature = 0;
        // ClockSpeed = 0;
        // CpuUsage = 0;
        // GpuUsage = 0;
        SingleCoreRating = "";
        MultiCoreRating = "";
        GpuRating = "";
        HasResult = false;
        _cpuRan = false;
        _gpuRan = false;
        _cpuTempC = 0;
        _gpuTempC = 0;
        _cpuOverheated = false;
        _gpuOverheated = false;
        _gpuIsWarp = false;
        _cpuDetails = "";
        _gpuDetails = "";
        SuitableUseCases.Clear();
        Warnings.Clear();
    }

    private void UpdateCpuComparison(int score)
    {
        var maxScore = 3200; // i9-14900K reference
        foreach (var item in CpuComparisons)
        {
            if (item.IsCurrentCpu)
            {
                item.Score = score;
            }
            item.BarWidth = Math.Min(200, (item.Score / (double)maxScore) * 200);
        }
        
        // Sort by score descending
        var sorted = CpuComparisons.OrderByDescending(x => x.Score).ToList();
        CpuComparisons.Clear();
        foreach (var item in sorted)
        {
            CpuComparisons.Add(item);
        }
    }

    private void CalculateOverallScore()
    {
        HasResult = SingleCoreScore > 0 || GpuScore > 0 || MemoryReadSpeed > 0;
        if (!HasResult) return;

        // Use reference service for accurate comparison
        var benchmarkResult = new BenchmarkTestResult(
            CpuName, GpuName, SingleCoreScore, MultiCoreScore, GpuScore,
            MemoryReadSpeed, MemoryWriteSpeed);
        
        var comparison = _referenceService?.CompareBenchmark(benchmarkResult);
        
        if (comparison != null)
        {
            // Average ONLY components that were actually benchmarked (and fallback if CPU/GPU isn't in RefDb)
            // so running CPU-only benchmark NEVER displays "ĐIỂM: 0".
            var parts = new List<double>();
            if (SingleCoreScore > 0)
                parts.Add(comparison.SingleCorePercent > 0 ? comparison.SingleCorePercent : Math.Clamp(SingleCoreScore / 35.0, 10, 100));
            if (MultiCoreScore > 0)
                parts.Add(comparison.MultiCorePercent > 0 ? comparison.MultiCorePercent : Math.Clamp(MultiCoreScore / 150.0, 10, 100));
            if (GpuScore > 0)
                parts.Add(comparison.GpuPercent > 0 ? comparison.GpuPercent : Math.Clamp(GpuScore / 150.0, 10, 100));
            if (parts.Count == 0 && MemoryReadSpeed > 0)
                parts.Add(Math.Clamp(MemoryReadSpeed / 400.0, 10, 100));

            OverallScore = parts.Count > 0 ? Math.Clamp((int)Math.Round(parts.Average()), 1, 100) : 0;
            
            SuitableUseCases.Clear();
            Warnings.Clear();
            
            foreach (var useCase in comparison.SuitableUseCases)
                SuitableUseCases.Add(useCase);
            
            foreach (var warning in comparison.Warnings)
                Warnings.Add(warning);
            
            // Set rating based on tier
            SetRatingFromTier(comparison.OverallTier);
            
            // Build reference info - show useful information
            var refInfo = new System.Text.StringBuilder();
            if (comparison.CpuReference != null)
            {
                refInfo.AppendLine($"CPU: {comparison.CpuReference.Name}");
                refInfo.AppendLine(string.Format(L("benchmark.segmentLabel"), LocalizeTier(comparison.CpuReference.Tier)));
                refInfo.AppendLine(string.Format(L("benchmark.tdpLabel"), comparison.CpuReference.TdpW));
                refInfo.AppendLine(string.Format(L("benchmark.sourceLabel"), comparison.CpuReference.Source));
            }
            if (comparison.GpuReference != null)
            {
                refInfo.AppendLine($"GPU: {comparison.GpuReference.Name}");
                refInfo.AppendLine(string.Format(L("benchmark.segmentLabel"), LocalizeTier(comparison.GpuReference.Tier)));
                if (comparison.GpuReference.VramGB > 0)
                    refInfo.AppendLine(string.Format(L("benchmark.vramLabel"), comparison.GpuReference.VramGB));
                else
                    refInfo.AppendLine(L("benchmark.typeIntegrated"));
            }
            ReferenceInfo = refInfo.ToString();
        }
        else
        {
            // Fallback to simple assessment
            SetSimpleRating();
        }
        
        HasWarnings = Warnings.Count > 0;
        UpdateCrossTestBenchmarkContext(_lastTemperature);

        if (comparison != null)
        {
            bool cpuRegression = (comparison.SingleCorePercent is >= 15 and < 70) ||
                                 (comparison.MultiCorePercent is >= 15 and < 70);
            bool gpuRegression = comparison.GpuPercent is >= 15 and < 70;
            bool hasPerfWarning = comparison.Warnings.Any(w =>
                !w.Contains("GPU tích hợp", StringComparison.OrdinalIgnoreCase) &&
                !w.Contains("CPU thế hệ cũ", StringComparison.OrdinalIgnoreCase));

            if (_cpuRan)
            {
                var cpuFinalStatus = (SingleCoreScore <= 0 || MultiCoreScore <= 0)
                    ? TestStatus.Failed
                    : (_cpuOverheated || (_cpuTempC > 90 && _cpuTempC <= 120) || cpuRegression || (hasPerfWarning && !gpuRegression))
                        ? TestStatus.Warning
                        : TestStatus.Passed;
                TestResultsStore.Instance.UpdateResult(TestNames.CPUBenchmark, cpuFinalStatus, _cpuDetails);
            }

            if (_gpuRan)
            {
                var gpuFinalStatus = (GpuScore <= 0 || _gpuIsWarp)
                    ? TestStatus.Failed
                    : (_gpuOverheated || (_gpuTempC > 90 && _gpuTempC <= 120) || gpuRegression || (hasPerfWarning && !cpuRegression))
                        ? TestStatus.Warning
                        : TestStatus.Passed;
                TestResultsStore.Instance.UpdateResult(TestNames.GPUBenchmark, gpuFinalStatus, _gpuDetails);
            }
        }
        
        // Request AI advice asynchronously
        _ = GetAiAdviceAsync(benchmarkResult, comparison);
    }
    
    private void SetRatingFromTier(string tier)
    {
        OverallRating = tier;
        var lowerTier = tier.ToLowerInvariant();

        if (lowerTier.Contains("flagship") || lowerTier.Contains("cao cấp"))
        {
            OverallRatingColor = ResolveThemeBrush("Success", Brushes.Transparent);
            OverallRatingBackground = ResolveThemeBrush("SuccessSubtle", Brushes.Transparent);
        }
        else if (lowerTier.Contains("high") || lowerTier.Contains("hiệu năng") || lowerTier.Contains("gaming"))
        {
            OverallRatingColor = ResolveThemeBrush("Info", Brushes.Transparent);
            OverallRatingBackground = ResolveThemeBrush("InfoSubtle", Brushes.Transparent);
        }
        else if (lowerTier.Contains("mid") || lowerTier.Contains("tầm trung"))
        {
            OverallRatingColor = ResolveThemeBrush("AccentLight", Brushes.Transparent);
            OverallRatingBackground = ResolveThemeBrush("AccentSubtle", Brushes.Transparent);
        }
        else if (lowerTier.Contains("ultrabook") || lowerTier.Contains("văn phòng"))
        {
            OverallRatingColor = ResolveThemeBrush("Warning", Brushes.Transparent);
            OverallRatingBackground = ResolveThemeBrush("WarningSubtle", Brushes.Transparent);
        }
        else
        {
            OverallRatingColor = ResolveThemeBrush("TextSecondary", Brushes.Transparent);
            OverallRatingBackground = ResolveThemeBrush("Surface", Brushes.Transparent);
        }
    }

    private void SetSimpleRating()
    {
        SuitableUseCases.Clear();
        Warnings.Clear();

        if (SingleCoreScore > 2000 && GpuScore > 10000)
        {
            OverallRating = L("benchmark.highPerformance");
            SuitableUseCases.Add(L("benchmark.suitableGaming"));
        }
        else if (SingleCoreScore > 1500)
        {
            OverallRating = L("benchmark.goodOffice");
            SuitableUseCases.Add(L("benchmark.suitableOffice"));
        }
        else
        {
            OverallRating = L("benchmark.basicTier");
            SuitableUseCases.Add(L("benchmark.suitableLight"));
        }

        OverallRatingColor = ResolveThemeBrush("TextSecondary", Brushes.Transparent);
        OverallRatingBackground = ResolveThemeBrush("Surface", Brushes.Transparent);
    }
    
    private async Task GetAiAdviceAsync(BenchmarkTestResult result, BenchmarkComparison? comparison)
    {
        if (_disposed) return;
        if (_aiAdvisorService == null)
        {
            AiAdvice = L("ai.serviceNotAvailable");
            HasAiSections = false;
            return;
        }
        
        if (!_aiAdvisorService.IsConfigured)
        {
            AiAdvice = L("ai.notConfigured");
            HasAiSections = false;
            return;
        }
        
        IsLoadingAiAdvice = true;
        AiAdvice = L("ai.analyzing");
        RunOnUi(() =>
        {
            AiSections.Clear();
            HasAiSections = false;
        });
        
        try
        {
            var aiResult = await _aiAdvisorService.AnalyzeBenchmarkAsync(
                result.CpuName,
                result.SingleCoreScore,
                result.MultiCoreScore,
                result.GpuName,
                result.GpuScore,
                result.MemoryReadMBps,
                result.MemoryWriteMBps,
                0, // latency
                _lastTemperature
            );
            if (_disposed) return;
            
            if (aiResult.Success)
            {
                AiAdvice = aiResult.RawResponse;
                ParseAiSections(aiResult.RawResponse);
            }
            else
            {
                AiAdvice = string.Format(L("ai.cannotGetAdvice"), aiResult.ErrorMessage);
            }
        }
        catch (Exception ex)
        {
            AiAdvice = string.Format(L("common.errorFormat"), ex.Message);
        }
        finally
        {
            IsLoadingAiAdvice = false;
        }
    }
    
    private void ParseAiSections(string rawResponse)
    {
        if (_disposed || string.IsNullOrWhiteSpace(rawResponse)) return;

        var parsedSections = AiResponseParser.Parse(rawResponse)
            .Select(s => new AiAdviceSection
            {
                Icon = s.Icon,
                Title = s.Title,
                Content = s.Content,
                IconColor = s.IconColor
            }).ToList();

        RunOnUi(() =>
        {
            AiSections.Clear();
            foreach (var section in parsedSections)
                AiSections.Add(section);
            HasAiSections = AiSections.Count > 0;
        });
    }
    


    internal string GetSingleCoreRating(int score)
    {
        // Calibrated to BenchmarkService ops/s scale (2015 Skylake i7-6600U ≈ 1,800 = Budget/Entry,
        // modern mid-range ≈ 2,500-3,200, high-end ≈ 3,500+, flagship ≈ 4,200+)
        if (score >= 4200) return L("benchmark.tier.flagship");
        if (score >= 3200) return L("benchmark.tier.highend");
        if (score >= 2400) return L("benchmark.tier.midrange");
        if (score >= 1500) return L("benchmark.tier.budget");
        return L("benchmark.tier.entry");
    }

    private string GetMultiCoreRating(int score)
    {
        if (score >= 20000) return L("benchmark.tier.flagship");
        if (score >= 14000) return L("benchmark.tier.highend");
        if (score >= 10000) return L("benchmark.tier.midrange");
        if (score >= 6000) return L("benchmark.tier.budget");
        return L("benchmark.tier.entry");
    }

    private string LocalizeRating(string rating) => rating.Trim() switch
    {
        "Excellent" => L("benchmark.rating.excellent"),
        "Good" => L("benchmark.rating.good"),
        "Average" => L("benchmark.rating.average"),
        "Poor" => L("benchmark.rating.basic"),
        _ => rating
    };

    private string LocalizeTier(string? tier)
    {
        if (string.IsNullOrWhiteSpace(tier)) return L("benchmark.tier.entry");
        return tier.Trim() switch
        {
            "Integrated Entry" => $"{L("benchmark.tier.integrated")} ({L("benchmark.tier.entry")})",
            "Integrated Mid" => $"{L("benchmark.tier.integrated")} ({L("benchmark.tier.midrange")})",
            "Integrated High" => $"{L("benchmark.tier.integrated")} ({L("benchmark.tier.highend")})",
            "Integrated Flagship" => $"{L("benchmark.tier.integrated")} ({L("benchmark.tier.flagship")})",
            "Mobile Ultrabook" => "Ultrabook",
            "Mobile Flagship" or "Desktop Flagship" => L("benchmark.tier.flagship"),
            "Mobile High-End" or "Desktop High-End" => L("benchmark.tier.highend"),
            "Mobile Mid-High" or "Desktop Mid-High" or "Mobile Mid-Range" or "Desktop Mid-Range" => L("benchmark.tier.midrange"),
            "Mobile Budget" => L("benchmark.tier.budget"),
            "Mobile Entry" or "Desktop Entry" => L("benchmark.tier.entry"),
            _ => tier
        };
    }

    private string GetGpuRating(int score)
    {
        if (score >= 15000) return L("benchmark.tier.flagship");
        if (score >= 10000) return L("benchmark.tier.highend");
        if (score >= 6000) return L("benchmark.tier.midrange");
        if (score >= 3000) return L("benchmark.tier.budget");
        return L("benchmark.tier.integrated");
    }

    public void Deactivate()
    {
        CancelSafe(Volatile.Read(ref _cts));
        StopRealtimeMonitoring();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        StopRealtimeMonitoring();
        var cts = Interlocked.Exchange(ref _cts, null);
        CancelSafe(cts);
        GC.SuppressFinalize(this);
    }
}

public partial class CpuComparisonItem : ObservableObject
{
    public string Name { get; set; }
    
    [ObservableProperty] private int _score;
    [ObservableProperty] private double _barWidth;
    
    public bool IsCurrentCpu { get; set; }
    
    public string FontWeight => IsCurrentCpu ? "Bold" : "Normal";
    public Brush Color => IsCurrentCpu
        ? BenchmarkViewModel.ResolveThemeBrush("AccentLight", Brushes.Transparent)
        : BenchmarkViewModel.ResolveThemeBrush("BorderHoverBrush", Brushes.Transparent);
    public Brush TextColor => IsCurrentCpu
        ? BenchmarkViewModel.ResolveThemeBrush("AccentLight", Brushes.Transparent)
        : BenchmarkViewModel.ResolveThemeBrush("TextSecondary", Brushes.Transparent);

    public CpuComparisonItem(string name, int score, double barWidth, bool isCurrentCpu)
    {
        Name = name;
        Score = score;
        BarWidth = barWidth;
        IsCurrentCpu = isCurrentCpu;
    }

    public override string ToString() => $"{Name}: {Score:N0}";
}
