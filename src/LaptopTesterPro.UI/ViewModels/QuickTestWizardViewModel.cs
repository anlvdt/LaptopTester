using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI;
using LaptopTesterPro.UI.Views;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;

namespace LaptopTesterPro.UI.ViewModels;

public partial class QuickTestWizardViewModel : ObservableObject, IDisposable
{
    private readonly IHardwareService _hardwareService;
    private readonly IBatteryTestService _batteryService;
    private readonly IStorageTestService? _storageService;
    private readonly ISpeakerTestService? _speakerService;
    private readonly IMicrophoneTestService? _microphoneService;
    private readonly IKeyboardTestService? _keyboardTestService;
    private readonly IQuickTestNavigationService? _quickTestNav;
    private readonly ITestHistoryService? _historyService;
    private readonly IReportService? _reportService;
    private readonly ILocalizationService? _localization;
    private readonly ISettingsService? _settingsService;
    private readonly IAppDataPathResolver _pathResolver;
    private readonly IWinPeEnvironment _winPe;
    private readonly MainViewModel? _mainViewModel;
    private readonly TestResultsStore _resultsStore;
    private readonly IQuickTestScoreEngine _scoreEngine;
    private readonly HashSet<string> _smartRetestReusedSteps = new(StringComparer.Ordinal);
    private CancellationTokenSource? _cts;
    private CancellationTokenSource? _autoStartCts;
    private CancellationTokenSource? _speakerToggleCts;
    private bool _hasAutoStarted;
    private bool _stopped;
    private bool _resetRequested;
    private bool _isSyncingToStore;
    private bool _disposed;
    private TaskCompletionSource<bool>? _userInputTask;
    private int _micLevelPending;
    private double _latestMicLevel;

    private string L(string key) => _localization?.Get(key) ?? key;

    private string LOr(string key, string fallback)
    {
        var value = _localization?.Get(key);
        return !string.IsNullOrEmpty(value) && !string.Equals(value, key, StringComparison.Ordinal)
            ? value
            : fallback;
    }

    [ObservableProperty] private bool _smartRetestEnabled;
    [ObservableProperty] private int _smartRetestSkippableCount;
    [ObservableProperty] private bool _hasSmartRetestCandidates;
    [ObservableProperty] private bool _autoNavigateToReportOnComplete = true;
    public string SmartRetestLabel => LOr("quickTest.smartRetest", "Smart Re-test (skip Passed)");

    [ObservableProperty] private int _currentStep = 0;
    [ObservableProperty] private bool _isRunning;
    [ObservableProperty] private bool _isComplete;
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private int _progressPercent;
    
    [ObservableProperty] private string _hardwareResult = "", _hardwareStatus = "Pending";
    [ObservableProperty] private string _batteryResult = "", _batteryStatus = "Pending";
    [ObservableProperty] private string _displayResult = "", _displayStatus = "Pending";
    [ObservableProperty] private string _keyboardResult = "", _keyboardStatus = "Pending";
    [ObservableProperty] private string _touchpadResult = "", _touchpadStatus = "Pending";
    [ObservableProperty] private string _speakerResult = "", _speakerStatus = "Pending";
    [ObservableProperty] private string _microphoneResult = "", _microphoneStatus = "Pending";
    [ObservableProperty] private string _cameraResult = "", _cameraStatus = "Pending";
    [ObservableProperty] private string _storageResult = "", _storageStatus = "Pending";
    [ObservableProperty] private string _overallResult = "", _overallStatus = "Pending";
    
    [ObservableProperty] private string _cpuName = "", _ramInfo = "", _gpuName = "";
    [ObservableProperty] private string _storageInfo = "", _storageType = "", _storageHealthStatus = "";
    [ObservableProperty] private string _laptopManufacturer = "", _laptopModel = "", _laptopSerial = "";
    [ObservableProperty] private int _storageHealth, _batteryHealth, _overallScore;
    [ObservableProperty] private string _batteryCapacity = "", _overallVerdict = "";
    [ObservableProperty] private bool _hasBattery = true;
    
    [ObservableProperty] private bool _displayConfirmed;
    [ObservableProperty] private bool _waitingForDisplayConfirm;
    [ObservableProperty] private bool _waitingForKeyboardTest;
    [ObservableProperty] private bool _waitingForTouchpadConfirm;
    [ObservableProperty] private bool _waitingForSpeakerConfirm;
    [ObservableProperty] private bool _waitingForMicrophoneConfirm;
    [ObservableProperty] private bool _waitingForCameraConfirm;
    [ObservableProperty] private int _keysTestedCount;
    [ObservableProperty] private double _microphoneLevel;
    [ObservableProperty] private int _runningScore; // Running score that updates after each step
    [ObservableProperty] private string _verdictColor = VerdictBands.ColorGood;
    
    // Keyboard advanced metrics
    [ObservableProperty] private bool _fnLockWarning;
    [ObservableProperty] private int _maxSimultaneousKeys;
    
    // Microphone advanced metrics
    [ObservableProperty] private double _microphoneSNR;
    [ObservableProperty] private string _microphoneMuteWarning = "";
    public bool HasMicrophoneMuteWarning => !string.IsNullOrWhiteSpace(MicrophoneMuteWarning);
    partial void OnMicrophoneMuteWarningChanged(string value) => OnPropertyChanged(nameof(HasMicrophoneMuteWarning));
    
    public ObservableCollection<WizardStep> Steps { get; } = new();
    public ObservableCollection<ScoreDeduction> ScoreDeductions { get; } = new();

    public QuickTestWizardViewModel(
        IHardwareService hardwareService,
        IBatteryTestService batteryService,
        ITemperatureService temperatureService,
        IStressTestService? stressTestService = null,
        ISpeakerTestService? speakerService = null,
        IMicrophoneTestService? microphoneService = null,
        ICameraService? cameraService = null,
        IAIAdvisorService? aiAdvisor = null,
        ILocalizationService? localization = null,
        IQuickTestNavigationService? quickTestNav = null,
        IStorageTestService? storageService = null,
        ITestHistoryService? historyService = null,
        IReportService? reportService = null,
        IKeyboardTestService? keyboardTestService = null,
        IQuickTestScoreEngine? scoreEngine = null,
        ISettingsService? settingsService = null,
        IAppDataPathResolver? pathResolver = null,
        IWinPeEnvironment? winPe = null,
        MainViewModel? mainViewModel = null)
    {
        _hardwareService = hardwareService;
        _batteryService = batteryService;
        _speakerService = speakerService;
        _microphoneService = microphoneService;
        _storageService = storageService;
        _quickTestNav = quickTestNav;
        _historyService = historyService;
        _reportService = reportService;
        _keyboardTestService = keyboardTestService;
        _localization = localization;
        _settingsService = settingsService;
        _pathResolver = pathResolver ?? AppDataPathResolver.Current;
        _winPe = winPe ?? WinPeEnvironment.Current;
        _mainViewModel = mainViewModel;
        _resultsStore = TestResultsStore.Instance;
        _scoreEngine = scoreEngine ?? new QuickTestScoreEngine();
        StatusText = L("quickTest.ready");
        SpeakerButtonText = L("quickTest.speaker.play");
        InitializeSteps();
        _resultsStore.ResultsChanged += OnResultsStoreChanged;
        RefreshSmartRetestCandidates();
    }

    private static void CancelSafe(CancellationTokenSource? cts)
    {
        if (cts == null) return;
        try { cts.Cancel(); }
        catch (ObjectDisposedException) { }
    }
    
    public async Task AutoStartAsync()
    {
        if (_disposed || _stopped || _hasAutoStarted || IsRunning) return;
        _hasAutoStarted = true;

        var autoCts = new CancellationTokenSource();
        var oldAutoCts = Interlocked.Exchange(ref _autoStartCts, autoCts);
        CancelSafe(oldAutoCts);

        try
        {
            await Task.Delay(500, autoCts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        finally
        {
            Interlocked.CompareExchange(ref _autoStartCts, null, autoCts);
            autoCts.Dispose();
        }

        if (_disposed || _stopped || IsRunning) return;
        await StartTestAsync();
    }

    private void InitializeSteps()
    {
        Steps.Add(new WizardStep(_localization) { Number = 1, Title = L("quickTest.step.hardware"), Status = "Pending" });
        Steps.Add(new WizardStep(_localization) { Number = 2, Title = L("quickTest.step.storage"), Status = "Pending" });
        Steps.Add(new WizardStep(_localization) { Number = 3, Title = L("quickTest.step.battery"), Status = "Pending" });
        Steps.Add(new WizardStep(_localization) { Number = 4, Title = L("quickTest.step.display"), Status = "Pending" });
        Steps.Add(new WizardStep(_localization) { Number = 5, Title = L("quickTest.step.keyboard"), Status = "Pending" });
        Steps.Add(new WizardStep(_localization) { Number = 6, Title = L("quickTest.step.touchpad"), Status = "Pending" });
        Steps.Add(new WizardStep(_localization) { Number = 7, Title = L("quickTest.step.speaker"), Status = "Pending" });
        Steps.Add(new WizardStep(_localization) { Number = 8, Title = L("quickTest.step.microphone"), Status = "Pending" });
        Steps.Add(new WizardStep(_localization) { Number = 9, Title = L("quickTest.step.camera"), Status = "Pending" });
        Steps.Add(new WizardStep(_localization) { Number = 10, Title = L("quickTest.step.summary"), Status = "Pending" });
    }

    private static readonly string[] WizardStoreTestNames =
    {
        TestNames.Hardware,
        TestNames.Storage,
        TestNames.Battery,
        TestNames.Display,
        TestNames.Keyboard,
        TestNames.Touchpad,
        TestNames.Speaker,
        TestNames.Microphone,
        TestNames.Camera
    };

    /// <summary>
    /// Returns the ordered list of canonical <see cref="TestNames"/> that will run for the given mode.
    /// When <paramref name="smartRetest"/> is true, steps already marked <see cref="TestStatus.Passed"/>
    /// in <see cref="TestResultsStore"/> are filtered out.
    /// </summary>
    public IReadOnlyList<string> GetStepsToRun(bool smartRetest)
    {
        if (!smartRetest)
            return WizardStoreTestNames;

        return WizardStoreTestNames
            .Where(name => _resultsStore.GetResult(name)?.Status != TestStatus.Passed)
            .ToList();
    }

    public bool ShouldSkipStepInSmartRetest(string testName) =>
        SmartRetestEnabled && _resultsStore.GetResult(testName)?.Status == TestStatus.Passed;

    private void RefreshSmartRetestCandidates()
    {
        if (_disposed) return;
        var count = WizardStoreTestNames.Count(name => _resultsStore.GetResult(name)?.Status == TestStatus.Passed);
        SmartRetestSkippableCount = count;
        HasSmartRetestCandidates = count > 0;
    }

    private void OnResultsStoreChanged(object? sender, EventArgs e)
    {
        if (_disposed || _isSyncingToStore) return;

        void Apply()
        {
            if (_disposed || _isSyncingToStore) return;
            RefreshSmartRetestCandidates();
        }

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(Apply);
        }
        else if (dispatcher == null || dispatcher.CheckAccess())
        {
            Apply();
        }
    }

    private MainViewModel? ResolveMainViewModel()
    {
        if (_mainViewModel != null) return _mainViewModel;
        try
        {
            return App.Services?.GetService(typeof(MainViewModel)) as MainViewModel;
        }
        catch
        {
            return null;
        }
    }

    [RelayCommand]
    private void OpenReport()
    {
        ResolveMainViewModel()?.NavigateToCommand.Execute("Report");
    }

    [RelayCommand]
    private async Task StartSmartRetestAsync()
    {
        SmartRetestEnabled = true;
        await StartTestAsync();
    }

    [RelayCommand]
    private async Task StartTestAsync()
    {
        if (_disposed || IsRunning) return;
        _stopped = false;
        _resetRequested = false;
        _smartRetestReusedSteps.Clear();
        IsRunning = true;
        IsComplete = false;
        var completedCleanly = false;
        var cts = new CancellationTokenSource();
        var oldCts = Interlocked.Exchange(ref _cts, cts);
        CancelSafe(oldCts);
        var ct = cts.Token;

        // Start quick test mode
        _quickTestNav?.StartQuickTestMode();

        try
        {
            await RunStep1HardwareAsync(ct);
            ct.ThrowIfCancellationRequested();
            await RunStep2StorageAsync(ct);
            ct.ThrowIfCancellationRequested();
            await RunStep3BatteryAsync(ct);
            ct.ThrowIfCancellationRequested();
            await RunStep4DisplayAsync(ct);
            ct.ThrowIfCancellationRequested();
            await RunStep5KeyboardAsync(ct);
            ct.ThrowIfCancellationRequested();
            await RunStep6TouchpadAsync(ct);
            ct.ThrowIfCancellationRequested();
            await RunStep7SpeakerAsync(ct);
            ct.ThrowIfCancellationRequested();
            await RunStep8MicrophoneAsync(ct);
            ct.ThrowIfCancellationRequested();
            await RunStep9CameraAsync(ct);
            ct.ThrowIfCancellationRequested();
            await RunStep10SummaryAsync(ct);

            IsComplete = true;
            StatusText = L("quickTest.complete");
            completedCleanly = true;
        }
        catch (OperationCanceledException)
        {
            if (!_resetRequested)
                StatusText = L("quickTest.stopped");
        }
        catch (Exception ex) { StatusText = $"{L("quickTest.error")}{ex.Message}"; }
        finally
        {
            var cleared = Interlocked.CompareExchange(ref _cts, null, cts) == cts;
            cts.Dispose();
            if (cleared)
            {
                IsRunning = false;
                _quickTestNav?.EndQuickTestMode();
                WaitingForDisplayConfirm = WaitingForKeyboardTest = WaitingForTouchpadConfirm = WaitingForSpeakerConfirm = WaitingForMicrophoneConfirm = WaitingForCameraConfirm = false;
            }
        }

        if (completedCleanly && AutoNavigateToReportOnComplete && !_disposed && !_stopped && !_resetRequested)
        {
            OpenReport();
        }
    }

    private bool TryReusePassedStepFromStore(
        string testName,
        int stepIndex,
        int progressPercent,
        Action<string, string> applyStatusAndResult)
    {
        if (!ShouldSkipStepInSmartRetest(testName))
            return false;

        var entry = _resultsStore.GetResult(testName);
        if (entry == null || entry.Status != TestStatus.Passed)
            return false;

        CurrentStep = stepIndex + 1;
        var detail = string.IsNullOrWhiteSpace(entry.Details)
            ? LOr("quickTest.smartRetestSkipped", "Skipped (already Passed)")
            : entry.Details;

        applyStatusAndResult("Passed", detail);
        Steps[stepIndex].Status = "Passed";
        _smartRetestReusedSteps.Add(testName);
        UpdateRunningScore("Passed");
        ProgressPercent = progressPercent;
        StatusText = $"{Steps[stepIndex].Title}: {LOr("quickTest.smartRetestSkipped", "Skipped (already Passed)")}";
        return true;
    }

    private void SyncStepToStore(string testName, string status, string details, CrossVerificationResult? crossVerification = null)
    {
        _isSyncingToStore = true;
        try
        {
            _resultsStore.UpdateResult(testName, ToTestStatus(status), details, TestSource.QuickTest, crossVerification);
        }
        finally
        {
            _isSyncingToStore = false;
        }
        RefreshSmartRetestCandidates();
    }

    private static TestStatus ToTestStatus(string status) => status switch
    {
        "Passed" => TestStatus.Passed,
        "Warning" => TestStatus.Warning,
        "Failed" => TestStatus.Failed,
        "Skipped" => TestStatus.Skipped,
        _ => TestStatus.NotStarted
    };

    [RelayCommand]
    private void StopTest()
    {
        _stopped = true;
        CancelSafe(Volatile.Read(ref _autoStartCts));
        CancelSafe(Volatile.Read(ref _cts));
        CancelSafe(Volatile.Read(ref _keyboardCts));
        CancelSafe(Volatile.Read(ref _speakerToggleCts));
        _userInputTask?.TrySetCanceled();
        _speakerService?.Stop();
        _microphoneService?.StopRecording();
        StatusText = L("quickTest.stopped");
    }

    private async Task RunStep1HardwareAsync(CancellationToken ct)
    {
        if (TryReusePassedStepFromStore(TestNames.Hardware, 0, 10, (st, res) =>
            {
                HardwareStatus = st;
                HardwareResult = res;
                if (string.IsNullOrEmpty(CpuName)) CpuName = res;
            }))
        {
            return;
        }

        CurrentStep = 1;
        Steps[0].Status = "Running";
        StatusText = L("quickTest.status.checkingHardware");
        ProgressPercent = 5;
        await Task.Delay(500, ct);

        var (sysInfo, cpu, ram, storages, gpus) = await Task.Run(async () =>
        {
            var sys = await _hardwareService.GetSystemInfoAsync();
            var c = await _hardwareService.GetCpuInfoAsync();
            var r = await _hardwareService.GetRamInfoAsync();
            var s = await _hardwareService.GetStorageInfoAsync();
            var g = await _hardwareService.GetGpuInfoAsync();
            return (sys, c, r, s, g);
        }, ct);

        ct.ThrowIfCancellationRequested();

        // System info
        LaptopManufacturer = sysInfo.Manufacturer ?? "Unknown";
        LaptopModel = sysInfo.Model ?? "Unknown";
        LaptopSerial = sysInfo.SerialNumber ?? "Unknown";

        CpuName = cpu.Name ?? L("quickTest.unknownCpu");
        var ramGb = ram.TotalCapacity / (1024.0 * 1024 * 1024);
        var ramType = !string.IsNullOrWhiteSpace(ram.MemoryType) &&
                      !ram.MemoryType.Equals("Unknown", StringComparison.OrdinalIgnoreCase)
            ? $" {ram.MemoryType.Trim()}"
            : "";
        RamInfo = ram.Speed > 0
            ? $"{ramGb:F0} GB{ramType} {ram.Speed} MHz"
            : $"{ramGb:F0} GB{ramType}";
        GpuName = HardwareService.SelectPrimaryGpu(gpus)?.Name ?? "Unknown GPU";

        if (storages.Any())
        {
            var s = storages.First();
            StorageInfo = $"{s.Model ?? "Unknown"} ({s.Capacity / (1024.0 * 1024 * 1024):F0} GB)";
            var mediaType = (s.MediaType ?? "").ToLower();
            var interfaceType = (s.InterfaceType ?? "").ToLower();
            StorageType = interfaceType.Contains("nvme") || mediaType.Contains("nvme") ? "NVMe SSD" :
                          mediaType.Contains("ssd") || interfaceType.Contains("ssd") ? "SATA SSD" :
                          mediaType.Contains("hdd") || mediaType.Contains("hard") ? "HDD" : "SSD";
        }
        else { StorageInfo = L("quickTest.notFound"); StorageType = "Unknown"; }

        HardwareStatus = !string.IsNullOrEmpty(CpuName) && ram.TotalCapacity > 0 ? "Passed" : "Warning";
        HardwareResult = HardwareStatus == "Passed" ? L("quickTest.hardware.cpuRamOk") : L("quickTest.hasIssue");
        Steps[0].Status = HardwareStatus;
        SyncStepToStore(TestNames.Hardware, HardwareStatus, HardwareResult);
        UpdateRunningScore(HardwareStatus);
        ProgressPercent = 10;
        await Task.Delay(800, ct);
    }

    private async Task RunStep2StorageAsync(CancellationToken ct)
    {
        if (TryReusePassedStepFromStore(TestNames.Storage, 1, 18, (st, res) =>
            {
                StorageStatus = st;
                StorageResult = res;
            }))
        {
            return;
        }

        CurrentStep = 2;
        Steps[1].Status = "Running";
        StatusText = L("quickTest.status.checkingStorage");
        ProgressPercent = 12;
        await Task.Delay(800, ct);

        CrossVerificationResult? storageVerification = null;
        if (_storageService != null)
        {
            try
            {
                StatusText = L("quickTest.status.readingSmart");
                var drives = await _storageService.GetDrivesAsync();
                await Task.Delay(500, ct);

                if (drives.Any())
                {
                    var mainDrive = drives.FirstOrDefault(d =>
                        string.Equals(d.Letter?.TrimEnd(':', '\\'), "C", StringComparison.OrdinalIgnoreCase))
                        ?? drives.First();
                    var health = await _storageService.GetHealthInfoAsync(mainDrive.Letter);
                    _resultsStore.UpdateContext(ctx => ctx.Storage = health);

                    var rawStatus = health.Status ?? string.Empty;
                    var isConflict = health.Confidence == SmartVerificationConfidence.Conflict
                        || VerdictBands.IsStorageConflictStatus(rawStatus);
                    var isCritical = VerdictBands.IsStorageCriticalStatus(rawStatus);
                    var hasSmartMetrics = health.Temperature > 0 || health.PowerOnHours > 0;
                    var smartUnavailable = !isConflict && !isCritical &&
                        (health.Confidence == SmartVerificationConfidence.Unavailable
                         || rawStatus.Contains("Unavailable", StringComparison.OrdinalIgnoreCase)
                         || rawStatus.Contains("Cannot read", StringComparison.OrdinalIgnoreCase)
                         || rawStatus.Equals("Unknown", StringComparison.OrdinalIgnoreCase)
                         || rawStatus.Equals(L("storage.smartUnavailable"), StringComparison.OrdinalIgnoreCase)
                         || (health.HealthPercent <= 0 && !hasSmartMetrics));

                    storageVerification = PerTestCrossVerifier.FromSmartData(new SmartData
                    {
                        HealthPercent = health.HealthPercent,
                        HealthStatus = rawStatus,
                        Temperature = health.Temperature,
                        PowerOnHours = (int)Math.Clamp(health.PowerOnHours, 0, int.MaxValue),
                        VerificationConfidence = smartUnavailable ? SmartVerificationConfidence.Unavailable : health.Confidence,
                        VerificationSummary = health.VerificationSummary ?? "",
                        ConflictWarning = health.ConflictWarning,
                        AgreeingSourceCount = smartUnavailable ? 0 : 1,
                        TotalSourceCount = smartUnavailable ? 0 : 1
                    });

                    if (isConflict)
                    {
                        StorageHealth = health.HealthPercent;
                        StorageHealthStatus = L("quickTest.storage.needsVerification");
                        StorageStatus = "Warning";
                        StorageResult = $"{StorageType} - {L("quickTest.storage.needsVerification")}";
                        StatusText = $"{L("quickTest.storage.label")}: {L("quickTest.storage.needsVerification")}";
                    }
                    else if (smartUnavailable)
                    {
                        StorageHealth = 0;
                        StorageHealthStatus = L("quickTest.storage.cannotReadSmart");
                        StorageStatus = "Warning";
                        StorageResult = $"{StorageType} - {L("quickTest.storage.cannotReadSmart")}";
                        StatusText = $"{L("quickTest.storage.label")}: {L("quickTest.storage.cannotReadSmart")}";
                    }
                    else
                    {
                        StorageHealth = health.HealthPercent;
                        StorageStatus = VerdictBands.EvaluateStorageHealthStatus(health.HealthPercent, rawStatus);
                        StorageHealthStatus = StorageStatus switch
                        {
                            "Passed" => L("quickTest.storage.good"),
                            "Warning" => L("quickTest.storage.average"),
                            _ => L("quickTest.storage.weak")
                        };
                        StorageResult = $"{StorageType} - {StorageHealth}%";
                        StatusText = $"{L("quickTest.storage.label")}: {StorageHealthStatus} ({StorageHealth}%)";
                    }
                    await Task.Delay(1000, ct);
                }
                else
                {
                    StorageStatus = "Warning";
                    StorageResult = L("quickTest.storage.cannotReadSmart");
                    await Task.Delay(1000, ct);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Serilog.Log.Warning(ex, "[QuickTest] Storage check failed");
                StorageHealth = 0;
                StorageStatus = "Warning";
                StorageResult = L("quickTest.storage.cannotReadSmart");
                await Task.Delay(1000, ct);
            }
        }
        else { StorageStatus = "Skipped"; StorageResult = StorageType; }

        Steps[1].Status = StorageStatus;
        SyncStepToStore(TestNames.Storage, StorageStatus, StorageResult, storageVerification);
        UpdateRunningScore(StorageStatus);
        ProgressPercent = 18;
    }

    internal async Task RunStep3BatteryAsync(CancellationToken ct)
    {
        if (TryReusePassedStepFromStore(TestNames.Battery, 2, 28, (st, res) =>
            {
                BatteryStatus = st;
                BatteryResult = res;
            }))
        {
            return;
        }

        CurrentStep = 3;
        Steps[2].Status = "Running";
        StatusText = L("quickTest.status.checkingBattery");
        ProgressPercent = 20;
        await Task.Delay(500, ct);

        var battery = await Task.Run(() => _batteryService.GetBatteryInfoAsync(ct), ct);
        ct.ThrowIfCancellationRequested();
        var isOnAc = _batteryService.IsOnAcPower();
        _resultsStore.UpdateContext(ctx =>
        {
            ctx.BatteryDetail = battery;
            ctx.IsOnAcPower = isOnAc;
        });

        HasBattery = battery.DesignCapacityMWh > 0 ||
                     battery.FullChargeCapacityMWh > 0 ||
                     battery.VoltageV > 0 ||
                     battery.IsAbnormal ||
                     battery.IsZeroChargePending;
        var isAbnormal = HasBattery &&
                         (battery.IsAbnormal ||
                          BatteryTestService.IsAbnormalBatteryState(
                              battery.ChargePercent,
                              isOnAc,
                              battery.VoltageV));
        var isZeroPending = HasBattery &&
                            !isAbnormal &&
                            (battery.IsZeroChargePending ||
                             BatteryTestService.IsZeroChargePending(
                                 battery.ChargePercent,
                                 isOnAc,
                                 battery.VoltageV));
        BatteryHealth = HasBattery && !isAbnormal && battery.DesignCapacityMWh > 0
            ? (int)battery.HealthPercent
            : 0;
        BatteryCapacity = HasBattery && battery.DesignCapacityMWh > 0
            ? $"{battery.FullChargeCapacityMWh / 1000.0:F1} / {battery.DesignCapacityMWh / 1000.0:F1} Wh"
            : HasBattery
                ? L("quickTest.battery.unknownHealth")
                : L("quickTest.battery.noBattery");

        if (!HasBattery) { BatteryStatus = "Skipped"; BatteryResult = L("quickTest.battery.noBattery"); }
        else if (isAbnormal)
        {
            BatteryStatus = "Failed";
            BatteryResult = battery.VoltageV > 0
                ? $"{battery.ChargePercent}% · {battery.VoltageV:F1}V — {L("battery.abnormalStatus")}"
                : $"{battery.ChargePercent}% — {L("battery.abnormalStatus")}";
        }
        else if (isZeroPending)
        {
            BatteryStatus = "Warning";
            BatteryResult = string.Format(L("battery.zeroChargePending"), BatteryTestService.ZeroChargeMinutesRemaining());
        }
        else if (battery.DesignCapacityMWh <= 0)
        {
            if (battery.VoltageV > 0)
            {
                BatteryStatus = "Failed";
                BatteryResult = $"{battery.ChargePercent}% · {battery.VoltageV:F1}V — {L("battery.abnormalStatus")}";
            }
            else if (battery.FullChargeCapacityMWh > 0)
            {
                BatteryStatus = "Warning";
                BatteryResult = L("quickTest.battery.unknownHealth");
            }
            else
            {
                BatteryStatus = "Skipped";
                BatteryResult = L("quickTest.battery.noBattery");
            }
        }
        else if (BatteryHealth < 0) { BatteryStatus = "Warning"; BatteryResult = L("quickTest.battery.unknownHealth"); }
        else
        {
            BatteryStatus = VerdictBands.EvaluateBatteryHealthStatus(BatteryHealth);
            BatteryResult = BatteryStatus switch
            {
                "Passed" => $"{L("quickTest.battery.good")} ({BatteryHealth}%)",
                "Warning" => $"{L("quickTest.battery.degraded")} ({BatteryHealth}%)",
                _ => $"{L("quickTest.battery.weak")} ({BatteryHealth}%)"
            };
        }

        var batteryVerification = HasBattery ? PerTestCrossVerifier.VerifyBattery(battery) : null;
        Steps[2].Status = BatteryStatus;
        SyncStepToStore(TestNames.Battery, BatteryStatus, BatteryResult, batteryVerification);
        UpdateRunningScore(BatteryStatus);
        ProgressPercent = 28;
        await Task.Delay(500, ct);
    }

    private async Task RunStep4DisplayAsync(CancellationToken ct)
    {
        if (TryReusePassedStepFromStore(TestNames.Display, 3, 38, (st, res) =>
            {
                DisplayConfirmed = true;
                DisplayStatus = st;
                DisplayResult = res;
            }))
        {
            return;
        }

        CurrentStep = 4;
        Steps[3].Status = "Running";
        StatusText = L("quickTest.status.checkingDisplay");
        ProgressPercent = 30;

        {
            WaitingForDisplayConfirm = true;
            _userInputTask = new TaskCompletionSource<bool>();

            // Wait for user confirmation or 60s timeout
            await Task.WhenAny(_userInputTask.Task, Task.Delay(TimeSpan.FromSeconds(60), ct));

            WaitingForDisplayConfirm = false;
            ct.ThrowIfCancellationRequested();
            if (!DisplayConfirmed) { DisplayStatus = "Skipped"; DisplayResult = L("quickTest.timeout"); }
        }

        Steps[3].Status = DisplayStatus;
        SyncStepToStore(TestNames.Display, DisplayStatus, DisplayResult);
        UpdateRunningScore(DisplayStatus);
        ProgressPercent = 38;
    }

    [RelayCommand] private void ConfirmDisplayOk() { DisplayConfirmed = true; DisplayStatus = "Passed"; DisplayResult = L("quickTest.display.good"); _userInputTask?.TrySetResult(true); }
    [RelayCommand] private void ConfirmDisplayBad() { DisplayConfirmed = true; DisplayStatus = "Failed"; DisplayResult = L("quickTest.hasIssue"); _userInputTask?.TrySetResult(true); }
    [RelayCommand] private void SkipDisplayTest() { DisplayConfirmed = true; DisplayStatus = "Skipped"; DisplayResult = L("quickTest.skipped"); _userInputTask?.TrySetResult(true); }

    private CancellationTokenSource? _keyboardCts;

    private async Task RunStep5KeyboardAsync(CancellationToken ct)
    {
        if (TryReusePassedStepFromStore(TestNames.Keyboard, 4, 50, (st, res) =>
            {
                KeyboardStatus = st;
                KeyboardResult = res;
            }))
        {
            return;
        }

        CurrentStep = 5;
        Steps[4].Status = "Running";
        StatusText = L("quickTest.status.checkingKeyboard");
        ProgressPercent = 42;

        Task? hookTask = null;
        CancellationTokenSource? keyboardCts = null;
        try
        {
            if (_keyboardTestService != null)
            {
                keyboardCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                _keyboardCts = keyboardCts;
                // Start test in background (installs hook for Fn lock detection)
                hookTask = Task.Run(() => _keyboardTestService.StartTestAsync(keyboardCts.Token), keyboardCts.Token);
                await Task.Delay(100, ct); // Let hook install
            }

            WaitingForKeyboardTest = true;
            StatusText = L("quickTest.status.pressKeysToTest");
            _userInputTask = new TaskCompletionSource<bool>();

            await Task.WhenAny(_userInputTask.Task, Task.Delay(TimeSpan.FromSeconds(120), ct));

            WaitingForKeyboardTest = false;
            ct.ThrowIfCancellationRequested();
            if (KeyboardStatus == "Pending") { KeyboardStatus = "Skipped"; KeyboardResult = L("quickTest.timeout"); }
        }
        finally
        {
            WaitingForKeyboardTest = false;
            keyboardCts?.Cancel();
            if (hookTask != null)
            {
                try { await hookTask; }
                catch (OperationCanceledException) { }
                catch (Exception ex) { Serilog.Log.Debug(ex, "[QuickTest] Keyboard hook task"); }
            }
            if (ReferenceEquals(_keyboardCts, keyboardCts))
                _keyboardCts = null;
            keyboardCts?.Dispose();
        }

        // Capture final metrics from keyboard service
        if (_keyboardTestService != null)
        {
            await Task.Delay(50, ct); // Let hook cleanup
            var finalReport = _keyboardTestService.GetCurrentReport();
            MaxSimultaneousKeys = finalReport.MaxSimultaneousKeys;
            FnLockWarning = finalReport.FnLockWarning;
        }

        Steps[4].Status = KeyboardStatus;
        SyncStepToStore(TestNames.Keyboard, KeyboardStatus, KeyboardResult);
        UpdateRunningScore(KeyboardStatus);
        ProgressPercent = 50;
    }

    /// <summary>
    /// Called by code-behind on each PreviewKeyDown to feed real-time metrics.
    /// This updates N-key rollover, response time, and Fn lock detection live.
    /// </summary>
    public void OnKeyPressedInQuickTest(int virtualKeyCode)
    {
        if (!WaitingForKeyboardTest || _keyboardTestService == null) return;
        
        _keyboardTestService.RecordKeyPress(virtualKeyCode);
        
        var report = _keyboardTestService.GetCurrentReport();
        MaxSimultaneousKeys = report.MaxSimultaneousKeys;
        FnLockWarning = report.FnLockWarning;
    }

    public void OnKeyReleasedInQuickTest(int virtualKeyCode)
    {
        if (!WaitingForKeyboardTest || _keyboardTestService == null) return;
        _keyboardTestService.RecordKeyRelease(virtualKeyCode);
    }


    [RelayCommand] private void ConfirmKeyboardOk()
    {
        // Build detailed result string with metrics
        var details = L("quickTest.keyboard.good");
        var extras = new List<string>();
        if (MaxSimultaneousKeys > 0) extras.Add($"N-Key: {MaxSimultaneousKeys}");
        if (FnLockWarning) extras.Add($"⚠ {L("quickTest.keyboard.fnLockOff")}");
        if (extras.Count > 0) details += $" ({string.Join(" | ", extras)})";
        
        KeyboardStatus = FnLockWarning ? "Warning" : "Passed";
        KeyboardResult = details;
        _userInputTask?.TrySetResult(true);
    }
    [RelayCommand] private void ConfirmKeyboardBad() { KeyboardStatus = "Failed"; KeyboardResult = L("quickTest.hasIssue"); _userInputTask?.TrySetResult(true); }
    [RelayCommand] private void SkipKeyboardTest() { KeyboardStatus = "Skipped"; KeyboardResult = L("quickTest.skipped"); _userInputTask?.TrySetResult(true); }

    private async Task RunStep6TouchpadAsync(CancellationToken ct)
    {
        if (TryReusePassedStepFromStore(TestNames.Touchpad, 5, 62, (st, res) =>
            {
                TouchpadStatus = st;
                TouchpadResult = res;
            }))
        {
            return;
        }

        CurrentStep = 6;
        Steps[5].Status = "Running";
        StatusText = L("quickTest.status.checkingTouchpad");
        ProgressPercent = 54;

        {
            WaitingForTouchpadConfirm = true;
            StatusText = L("quickTest.status.moveTouchpad");
            _userInputTask = new TaskCompletionSource<bool>();

            await Task.WhenAny(_userInputTask.Task, Task.Delay(TimeSpan.FromSeconds(120), ct));

            WaitingForTouchpadConfirm = false;
            ct.ThrowIfCancellationRequested();
            if (TouchpadStatus == "Pending") { TouchpadStatus = "Skipped"; TouchpadResult = L("quickTest.timeout"); }
        }

        Steps[5].Status = TouchpadStatus;
        SyncStepToStore(TestNames.Touchpad, TouchpadStatus, TouchpadResult);
        UpdateRunningScore(TouchpadStatus);
        ProgressPercent = 62;
    }

    [RelayCommand] private void ConfirmTouchpadOk() { TouchpadStatus = "Passed"; TouchpadResult = L("quickTest.touchpad.good"); _userInputTask?.TrySetResult(true); }
    [RelayCommand] private void ConfirmTouchpadBad() { TouchpadStatus = "Failed"; TouchpadResult = L("quickTest.hasIssue"); _userInputTask?.TrySetResult(true); }
    [RelayCommand] private void SkipTouchpadTest() { TouchpadStatus = "Skipped"; TouchpadResult = L("quickTest.skipped"); _userInputTask?.TrySetResult(true); }

    private async Task RunStep7SpeakerAsync(CancellationToken ct)
    {
        if (TryReusePassedStepFromStore(TestNames.Speaker, 6, 74, (st, res) =>
            {
                SpeakerStatus = st;
                SpeakerResult = res;
            }))
        {
            return;
        }

        CurrentStep = 7;
        Steps[6].Status = "Running";
        StatusText = L("quickTest.status.checkingSpeaker");
        ProgressPercent = 66;

        Task? playTask = null;
        try
        {
            WaitingForSpeakerConfirm = true;
            StatusText = L("quickTest.status.setVolume");
            _userInputTask = new TaskCompletionSource<bool>();

            // Start playing in background (Infinite Loop until Stop)
            IsSpeakerPlaying = true;
            SpeakerButtonIcon = "\xE71A"; // Stop
            SpeakerButtonText = L("quickTest.speaker.stop");
            playTask = _speakerService?.PlayStereoTestAsync(-1, ct);

            await Task.WhenAny(_userInputTask.Task, Task.Delay(TimeSpan.FromSeconds(60), ct));
        }
        finally
        {
            _speakerService?.Stop();
            if (playTask != null)
            {
                try { await playTask; }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    Serilog.Log.Warning(ex, "[QuickTest] Speaker playback task failed");
                    StatusText = $"{L("quickTest.error")}{ex.Message}";
                }
            }
            IsSpeakerPlaying = false;
            SpeakerButtonIcon = "\xE768";
            SpeakerButtonText = L("quickTest.speaker.play");
            WaitingForSpeakerConfirm = false;
        }

        ct.ThrowIfCancellationRequested();
        if (SpeakerStatus == "Pending") { SpeakerStatus = "Skipped"; SpeakerResult = L("quickTest.timeout"); }

        Steps[6].Status = SpeakerStatus;
        SyncStepToStore(TestNames.Speaker, SpeakerStatus, SpeakerResult);
        UpdateRunningScore(SpeakerStatus);
        ProgressPercent = 74;
    }

    [RelayCommand] private void ConfirmSpeakerOk() { SpeakerStatus = "Passed"; SpeakerResult = L("quickTest.speaker.good"); _userInputTask?.TrySetResult(true); }
    [RelayCommand] private void ConfirmSpeakerBad() { SpeakerStatus = "Failed"; SpeakerResult = L("quickTest.hasIssue"); _userInputTask?.TrySetResult(true); }
    [RelayCommand] private void SkipSpeakerTest() { SpeakerStatus = "Skipped"; SpeakerResult = L("quickTest.skipped"); _userInputTask?.TrySetResult(true); }

    private async Task RunStep8MicrophoneAsync(CancellationToken ct)
    {
        if (TryReusePassedStepFromStore(TestNames.Microphone, 7, 80, (st, res) =>
            {
                MicrophoneStatus = st;
                MicrophoneResult = res;
            }))
        {
            return;
        }

        CurrentStep = 8;
        Steps[7].Status = "Running";
        StatusText = L("quickTest.status.checkingMicrophone");
        ProgressPercent = 76;

        if (_microphoneService != null)
        {
            Task? recordingTask = null;
            MicrophoneMuteWarning = "";
            _microphoneService.InputLevelChanged += OnMicrophoneLevelChanged;
            _microphoneService.StatusChanged += OnMicrophoneStatusChanged;
            try
            {
                try
                {
                    var micStatus = await _microphoneService.GetMicrophoneStatusAsync(ct);
                    if (micStatus != null)
                        ApplyQuickTestMicMuteWarning(micStatus);
                }
                catch (OperationCanceledException) { throw; }
                catch { /* Non-fatal mute pre-check */ }

                StatusText = L("quickTest.status.speakToMic");
                WaitingForMicrophoneConfirm = true;
                _userInputTask = new TaskCompletionSource<bool>();

                // Start recording
                recordingTask = _microphoneService.StartRecordingAsync(ct);

                // Wait for user confirmation or timeout
                await Task.WhenAny(_userInputTask.Task, Task.Delay(TimeSpan.FromSeconds(30), ct));

                ct.ThrowIfCancellationRequested();

                // Stop recording before calculating SNR
                _microphoneService.StopRecording();
                if (recordingTask != null)
                {
                    try { await recordingTask; }
                    catch (OperationCanceledException) { }
                    catch (Exception ex) { Serilog.Log.Debug(ex, "[QuickTest] Mic recording task"); }
                    recordingTask = null;
                }

                // Calculate SNR from recorded data
                try
                {
                    var recordedData = _microphoneService.GetRecordedData();
                    if (recordedData != null && recordedData.Length > 0 && _microphoneService is MicrophoneTestService micService)
                    {
                        MicrophoneSNR = micService.CalculateSNR(recordedData, 0.002);
                    }
                }
                catch (Exception ex) { Serilog.Log.Debug(ex, "[QuickTest] SNR calculation failed"); }

                if (MicrophoneStatus == "Pending") { MicrophoneStatus = "Skipped"; MicrophoneResult = L("quickTest.timeout"); }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Serilog.Log.Warning(ex, "[QuickTest] Microphone step failed");
                MicrophoneStatus = "Warning";
                MicrophoneResult = L("quickTest.microphone.testError");
            }
            finally
            {
                _microphoneService.StopRecording();
                _microphoneService.InputLevelChanged -= OnMicrophoneLevelChanged;
                _microphoneService.StatusChanged -= OnMicrophoneStatusChanged;
                if (recordingTask != null)
                {
                    try { await recordingTask; }
                    catch (OperationCanceledException) { }
                    catch (Exception ex) { Serilog.Log.Debug(ex, "[QuickTest] Mic recording task cleanup"); }
                }
                WaitingForMicrophoneConfirm = false;
            }
        }
        else
        {
            WaitingForMicrophoneConfirm = true;
            StatusText = L("quickTest.status.manualMicTest");
            _userInputTask = new TaskCompletionSource<bool>();

            await Task.WhenAny(_userInputTask.Task, Task.Delay(TimeSpan.FromSeconds(60), ct));

            WaitingForMicrophoneConfirm = false;
            ct.ThrowIfCancellationRequested();
            if (MicrophoneStatus == "Pending") { MicrophoneStatus = "Skipped"; MicrophoneResult = L("quickTest.skipped"); }
        }

        Steps[7].Status = MicrophoneStatus;
        SyncStepToStore(TestNames.Microphone, MicrophoneStatus, MicrophoneResult);
        UpdateRunningScore(MicrophoneStatus);
        ProgressPercent = 80;
    }
    
    private void OnMicrophoneLevelChanged(object? sender, double level)
    {
        if (_disposed) return;
        Volatile.Write(ref _latestMicLevel, level);
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            if (Interlocked.CompareExchange(ref _micLevelPending, 1, 0) == 0)
            {
                try
                {
                    dispatcher.BeginInvoke(() =>
                    {
                        try
                        {
                            if (!_disposed)
                                MicrophoneLevel = Volatile.Read(ref _latestMicLevel);
                        }
                        finally
                        {
                            Interlocked.Exchange(ref _micLevelPending, 0);
                        }
                    });
                }
                catch
                {
                    Interlocked.Exchange(ref _micLevelPending, 0);
                }
            }
            return;
        }

        if (dispatcher == null || dispatcher.CheckAccess())
            MicrophoneLevel = level;
    }

    private void OnMicrophoneStatusChanged(object? sender, MicrophoneStatusSnapshot snapshot)
    {
        if (_disposed || snapshot == null) return;
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(() =>
            {
                if (!_disposed) ApplyQuickTestMicMuteWarning(snapshot);
            });
            return;
        }
        if (dispatcher == null || dispatcher.CheckAccess())
            ApplyQuickTestMicMuteWarning(snapshot);
    }

    private void ApplyQuickTestMicMuteWarning(MicrophoneStatusSnapshot status)
    {
        MicrophoneMuteWarning = status.MuteState switch
        {
            MicrophoneMuteState.EndpointMuted => $"{L("microphone.mute.endpointTitle")}: {L("microphone.mute.endpointMessage")}",
            MicrophoneMuteState.VolumeZero => $"{L("microphone.mute.volumeZeroTitle")}: {L("microphone.mute.volumeZeroMessage")}",
            MicrophoneMuteState.PrivacyBlocked => $"{L("microphone.mute.privacyTitle")}: {L("microphone.mute.privacyMessage")}",
            MicrophoneMuteState.DeviceDisabled => $"{L("microphone.mute.disabledTitle")}: {L("microphone.mute.disabledMessage")}",
            MicrophoneMuteState.Unavailable => $"{L("microphone.mute.unavailableTitle")}: {L("microphone.mute.unavailableMessage")}",
            MicrophoneMuteState.SuspectedHardwareMute => $"{L("microphone.mute.suspectedHwTitle")}: {L("microphone.mute.suspectedHwMessage")}",
            _ => ""
        };
    }

    [RelayCommand] private void ConfirmMicrophoneOk()
    {
        var details = L("quickTest.microphone.good");
        if (MicrophoneSNR > 0) details += $" (SNR: {MicrophoneSNR:F1} dB)";
        MicrophoneStatus = "Passed";
        MicrophoneResult = details;
        _userInputTask?.TrySetResult(true);
    }
    [RelayCommand] private void ConfirmMicrophoneBad() { MicrophoneStatus = "Failed"; MicrophoneResult = L("quickTest.hasIssue"); _userInputTask?.TrySetResult(true); }
    [RelayCommand] private void SkipMicrophoneTest() { MicrophoneStatus = "Skipped"; MicrophoneResult = L("quickTest.skipped"); _userInputTask?.TrySetResult(true); }

    private async Task RunStep9CameraAsync(CancellationToken ct)
    {
        if (TryReusePassedStepFromStore(TestNames.Camera, 8, 90, (st, res) =>
            {
                CameraStatus = st;
                CameraResult = res;
            }))
        {
            return;
        }

        CurrentStep = 9;
        Steps[8].Status = "Running";
        StatusText = L("quickTest.status.checkingCamera");
        ProgressPercent = 84;

        {
            WaitingForCameraConfirm = true;
            StatusText = L("quickTest.status.cameraPreview");
            _userInputTask = new TaskCompletionSource<bool>();

            await Task.WhenAny(_userInputTask.Task, Task.Delay(TimeSpan.FromSeconds(120), ct));

            WaitingForCameraConfirm = false;
            ct.ThrowIfCancellationRequested();
            if (CameraStatus == "Pending") { CameraStatus = "Skipped"; CameraResult = L("quickTest.timeout"); }
        }

        Steps[8].Status = CameraStatus;
        SyncStepToStore(TestNames.Camera, CameraStatus, CameraResult);
        UpdateRunningScore(CameraStatus);
        ProgressPercent = 90;
    }

    [RelayCommand] private void ConfirmCameraOk() { CameraStatus = "Passed"; CameraResult = L("quickTest.camera.good"); _userInputTask?.TrySetResult(true); }
    [RelayCommand] private void ConfirmCameraBad() { CameraStatus = "Failed"; CameraResult = L("quickTest.hasIssue"); _userInputTask?.TrySetResult(true); }
    [RelayCommand] private void SkipCameraTest() { CameraStatus = "Skipped"; CameraResult = L("quickTest.skipped"); _userInputTask?.TrySetResult(true); }

    private async Task RunStep10SummaryAsync(CancellationToken ct)
    {
        CurrentStep = 10;
        Steps[9].Status = "Running";
        StatusText = L("quickTest.status.summarizing");
        ProgressPercent = 94;

        // Run Tier-1 cross-test consistency evaluation before final scoring
        var testStatuses = GetCurrentTestStatuses();
        ApplyCrossTestAdjustments(testStatuses);

        // Use QuickTestScoreEngine for consistent scoring
        var scoreResult = _scoreEngine.Calculate(testStatuses);

        OverallScore = scoreResult.TotalScore;
        OverallVerdict = L(scoreResult.Verdict);
        VerdictColor = scoreResult.VerdictColor;

        // Update deductions for UI display, resolving localization keys
        var localizedDeductions = LocalizeDeductions(scoreResult.Deductions);
        ScoreDeductions.Clear();
        foreach (var deduction in localizedDeductions)
        {
            ScoreDeductions.Add(deduction);
        }

        // Set overall status and result based on score
        if (OverallScore == 100)
        {
            OverallStatus = "Passed";
            OverallResult = L("quickTest.summary.allGood");
        }
        else if (OverallScore >= 80)
        {
            OverallStatus = "Passed";
            OverallResult = L("quickTest.summary.worthBuying");
        }
        else if (OverallScore >= 50)
        {
            OverallStatus = "Warning";
            OverallResult = string.Join(", ", localizedDeductions.Select(d => d.TestName));
        }
        else
        {
            OverallStatus = "Failed";
            OverallResult = string.Join(", ", localizedDeductions.Select(d => d.TestName));
        }

        Steps[9].Status = OverallStatus;
        ProgressPercent = 100;

        // Save results to TestResultsStore for Report
        SaveResultsToStore();

        // Save session to History
        SaveSessionToHistory();

        await Task.Delay(500, ct);
    }

    private List<ScoreDeduction> LocalizeDeductions(IEnumerable<ScoreDeduction> deductions)
    {
        var result = new List<ScoreDeduction>();
        foreach (var deduction in deductions)
        {
            var reason = deduction.Reason;
            var parts = reason.Split('|');
            if (parts.Length == 3)
            {
                var formatKey = parts[0];
                var testName = L($"evaluation.testName.{parts[1].ToLowerInvariant()}");
                var points = parts[2];
                reason = string.Format(L(formatKey), testName, points);
            }

            var nameKey = $"evaluation.testName.{deduction.TestName.ToLowerInvariant()}";
            var localizedTestName = L(nameKey);
            result.Add(new ScoreDeduction
            {
                TestName = localizedTestName != nameKey ? localizedTestName : deduction.TestName,
                Status = deduction.Status,
                MaxPoints = deduction.MaxPoints,
                PointsDeducted = deduction.PointsDeducted,
                Reason = reason
            });
        }
        return result;
    }
    
    /// <summary>
    /// Get current test statuses as dictionary for score engine.
    /// </summary>
    private Dictionary<string, string> GetCurrentTestStatuses()
    {
        return new Dictionary<string, string>
        {
            ["Hardware"] = HardwareStatus,
            ["Storage"] = StorageStatus,
            ["Battery"] = BatteryStatus,
            ["Display"] = DisplayStatus,
            ["Keyboard"] = KeyboardStatus,
            ["Touchpad"] = TouchpadStatus,
            ["Speaker"] = SpeakerStatus,
            ["Microphone"] = MicrophoneStatus,
            ["Camera"] = CameraStatus
        };
    }
    
    private void ApplyCrossTestAdjustments(Dictionary<string, string> testStatuses)
    {
        var snapshots = new Dictionary<string, CrossTestSnapshot>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in _resultsStore.GetAllResults())
        {
            var normalized = CrossTestVerificationEngine.NormalizeKey(kv.Key);
            snapshots[normalized] = new CrossTestSnapshot(normalized, kv.Value.Status, kv.Value.Details, kv.Value.CrossVerification);
        }

        void Overlay(string canonicalKey, string statusStr, string details)
        {
            if (_smartRetestReusedSteps.Contains(canonicalKey))
                return;
            snapshots[canonicalKey] = new CrossTestSnapshot(
                canonicalKey,
                ToTestStatus(statusStr),
                details,
                _resultsStore.GetResult(canonicalKey)?.CrossVerification);
        }

        Overlay(TestNames.Hardware, HardwareStatus, HardwareResult);
        Overlay(TestNames.Storage, StorageStatus, StorageResult);
        Overlay(TestNames.Battery, BatteryStatus, BatteryResult);
        Overlay(TestNames.Display, DisplayStatus, DisplayResult);
        Overlay(TestNames.Keyboard, KeyboardStatus, KeyboardResult);
        Overlay(TestNames.Touchpad, TouchpadStatus, TouchpadResult);
        Overlay(TestNames.Speaker, SpeakerStatus, SpeakerResult);
        Overlay(TestNames.Microphone, MicrophoneStatus, MicrophoneResult);
        Overlay(TestNames.Camera, CameraStatus, CameraResult);

        var report = CrossTestVerificationEngine.Evaluate(snapshots.Values, _resultsStore.GetContextSnapshot());

        void ApplyAdjusted(string canonicalKey, string scoreEngineKey, int stepIndex, Func<string> getStatus, Action<string> setStatus)
        {
            if (_smartRetestReusedSteps.Contains(canonicalKey))
                return;
            if (getStatus() == "Failed" &&
                report.AdjustedStatuses.TryGetValue(canonicalKey, out var adjusted) &&
                adjusted == TestStatus.Warning)
            {
                setStatus("Warning");
                testStatuses[scoreEngineKey] = "Warning";
                if (stepIndex >= 0 && stepIndex < Steps.Count)
                    Steps[stepIndex].Status = "Warning";
            }
        }

        ApplyAdjusted(TestNames.Hardware, "Hardware", 0, () => HardwareStatus, s => HardwareStatus = s);
        ApplyAdjusted(TestNames.Storage, "Storage", 1, () => StorageStatus, s => StorageStatus = s);
        ApplyAdjusted(TestNames.Battery, "Battery", 2, () => BatteryStatus, s => BatteryStatus = s);
        ApplyAdjusted(TestNames.Display, "Display", 3, () => DisplayStatus, s => DisplayStatus = s);
        ApplyAdjusted(TestNames.Keyboard, "Keyboard", 4, () => KeyboardStatus, s => KeyboardStatus = s);
        ApplyAdjusted(TestNames.Touchpad, "Touchpad", 5, () => TouchpadStatus, s => TouchpadStatus = s);
        ApplyAdjusted(TestNames.Speaker, "Speaker", 6, () => SpeakerStatus, s => SpeakerStatus = s);
        ApplyAdjusted(TestNames.Microphone, "Microphone", 7, () => MicrophoneStatus, s => MicrophoneStatus = s);
        ApplyAdjusted(TestNames.Camera, "Camera", 8, () => CameraStatus, s => CameraStatus = s);
    }

    private void SaveResultsToStore()
    {
        void SyncIfNotReused(string testName, string status, string details)
        {
            if (_smartRetestReusedSteps.Contains(testName) && _resultsStore.GetResult(testName)?.Status == TestStatus.Passed)
                return;
            var existingCv = _resultsStore.GetResult(testName)?.CrossVerification;
            _resultsStore.UpdateResult(testName, ToTestStatus(status), details, TestSource.QuickTest, existingCv);
        }

        _isSyncingToStore = true;
        try
        {
            // Tag all results with QuickTest source for filtering
            SyncIfNotReused(TestNames.Hardware, HardwareStatus, HardwareResult);
            SyncIfNotReused(TestNames.Storage, StorageStatus, StorageResult);
            SyncIfNotReused(TestNames.Battery, BatteryStatus, BatteryResult);
            SyncIfNotReused(TestNames.Display, DisplayStatus, DisplayResult);
            SyncIfNotReused(TestNames.Keyboard, KeyboardStatus, KeyboardResult);
            SyncIfNotReused(TestNames.Touchpad, TouchpadStatus, TouchpadResult);
            SyncIfNotReused(TestNames.Speaker, SpeakerStatus, SpeakerResult);
            SyncIfNotReused(TestNames.Microphone, MicrophoneStatus, MicrophoneResult);
            SyncIfNotReused(TestNames.Camera, CameraStatus, CameraResult);
        }
        finally
        {
            _isSyncingToStore = false;
        }
        RefreshSmartRetestCandidates();
    }
    
    private void SaveSessionToHistory()
    {
        if (_historyService == null) return;
        
        var session = new TestSession
        {
            Date = DateTime.Now,
            MachineName = Environment.MachineName,
            MachineModel = LaptopModel,
            WorkflowType = "Quick Test",
            SourceType = "Quick Test", // Tag as Quick Test source
            Hardware = new HardwareSummary
            {
                CPU = CpuName,
                GPU = GpuName,
                RAM = RamInfo,
                Storage = StorageInfo,
                Display = DisplayResult,
                Battery = BatteryCapacity
            },
            Results = new List<TestResultItem>
            {
                new() { TestName = L("quickTest.step.hardware"), Status = HardwareStatus, Details = HardwareResult },
                new() { TestName = L("quickTest.step.storage"), Status = StorageStatus, Details = StorageResult },
                new() { TestName = L("quickTest.step.battery"), Status = BatteryStatus, Details = BatteryResult },
                new() { TestName = L("quickTest.step.display"), Status = DisplayStatus, Details = DisplayResult },
                new() { TestName = L("quickTest.step.keyboard"), Status = KeyboardStatus, Details = KeyboardResult },
                new() { TestName = L("quickTest.step.touchpad"), Status = TouchpadStatus, Details = TouchpadResult },
                new() { TestName = L("quickTest.step.speaker"), Status = SpeakerStatus, Details = SpeakerResult },
                new() { TestName = L("quickTest.step.microphone"), Status = MicrophoneStatus, Details = MicrophoneResult },
                new() { TestName = L("quickTest.step.camera"), Status = CameraStatus, Details = CameraResult }
            }
        };
        
        // Calculate totals
        session.TotalTests = session.Results.Count;
        session.PassedTests = session.Results.Count(r => r.Status == "Passed");
        session.WarningTests = session.Results.Count(r => r.Status == "Warning");
        session.FailedTests = session.Results.Count(r => r.Status == "Failed");
        
        _historyService.SaveSession(session);
    }

    [RelayCommand]
    private void Reset()
    {
        _resetRequested = true;
        _stopped = false;
        _hasAutoStarted = false;
        _userInputTask?.TrySetCanceled();
        CancelSafe(Volatile.Read(ref _autoStartCts));
        CancelSafe(Volatile.Read(ref _keyboardCts));
        CancelSafe(Volatile.Read(ref _speakerToggleCts));
        CancelSafe(Volatile.Read(ref _cts));
        _speakerService?.Stop();
        _microphoneService?.StopRecording();
        CurrentStep = 0; IsComplete = false; ProgressPercent = 0;
        StatusText = L("quickTest.ready");
        RunningScore = 0; VerdictColor = VerdictBands.ColorGood;
        ScoreDeductions.Clear();
        HardwareStatus = BatteryStatus = DisplayStatus = KeyboardStatus = TouchpadStatus = SpeakerStatus = MicrophoneStatus = CameraStatus = StorageStatus = OverallStatus = "Pending";
        HardwareResult = BatteryResult = DisplayResult = KeyboardResult = TouchpadResult = SpeakerResult = MicrophoneResult = CameraResult = StorageResult = OverallResult = "";
        CpuName = RamInfo = StorageInfo = StorageType = StorageHealthStatus = GpuName = BatteryCapacity = OverallVerdict = "";
        LaptopManufacturer = LaptopModel = LaptopSerial = "";
        StorageHealth = BatteryHealth = OverallScore = 0;
        HasBattery = true;
        KeysTestedCount = 0;
        MicrophoneLevel = 0;
        MicrophoneMuteWarning = "";
        DisplayConfirmed = false;
        FnLockWarning = false; MaxSimultaneousKeys = 0;
        MicrophoneSNR = 0;
        IsSpeakerPlaying = false;
        SpeakerButtonIcon = "\xE768";
        SpeakerButtonText = L("quickTest.speaker.play");
        _smartRetestReusedSteps.Clear();
        foreach (var step in Steps) step.Status = "Pending";
        RefreshSmartRetestCandidates();
    }
    
    /// <summary>
    /// Updates running score after each test step completes using QuickTestScoreEngine.
    /// </summary>
    private void UpdateRunningScore(string status)
    {
        // Use score engine to calculate running score based on completed tests
        var testStatuses = GetCurrentTestStatuses();
        RunningScore = _scoreEngine.CalculateRunningScore(testStatuses);
    }
    [ObservableProperty] private string _speakerButtonIcon = "\xE768"; // Play
    [ObservableProperty] private string _speakerButtonText = "";
    [ObservableProperty] private bool _isSpeakerPlaying;

    [RelayCommand]
    private Task ToggleSpeakerTest()
    {
        if (_disposed || _speakerService == null) return Task.CompletedTask;

        if (IsSpeakerPlaying)
        {
            CancelSafe(Volatile.Read(ref _speakerToggleCts));
            _speakerService.Stop();
            IsSpeakerPlaying = false;
            SpeakerButtonIcon = "\xE768"; // Play
            SpeakerButtonText = L("quickTest.speaker.playAgain");
        }
        else
        {
            IsSpeakerPlaying = true;
            SpeakerButtonIcon = "\xE71A"; // Stop
            SpeakerButtonText = L("quickTest.speaker.stop");

            var toggleCts = new CancellationTokenSource();
            var oldToggleCts = Interlocked.Exchange(ref _speakerToggleCts, toggleCts);
            CancelSafe(oldToggleCts);
            var ct = toggleCts.Token;

            _ = Task.Run(async () =>
            {
                try
                {
                    await _speakerService.PlayStereoTestAsync(-1, ct);
                }
                catch (OperationCanceledException) { /* Expected when stopped */ }
                catch (Exception ex)
                {
                    Serilog.Log.Warning(ex, "[QuickTest] Speaker play error");
                    var errMsg = $"{L("quickTest.error")}{ex.Message}";
                    var dispatcher = System.Windows.Application.Current?.Dispatcher;
                    if (dispatcher != null &&
                        !dispatcher.HasShutdownStarted &&
                        !dispatcher.HasShutdownFinished &&
                        !dispatcher.CheckAccess())
                    {
                        _ = dispatcher.BeginInvoke(() => { if (!_disposed) StatusText = errMsg; });
                    }
                    else if (dispatcher == null || dispatcher.CheckAccess())
                    {
                        StatusText = errMsg;
                    }
                }
                finally
                {
                    Interlocked.CompareExchange(ref _speakerToggleCts, null, toggleCts);
                    toggleCts.Dispose();

                    // Update UI back to Play state if stopped externally or naturally
                    void ResetButton()
                    {
                        if (_disposed) return;
                        if (IsSpeakerPlaying)
                        {
                            IsSpeakerPlaying = false;
                            SpeakerButtonIcon = "\xE768";
                            SpeakerButtonText = L("quickTest.speaker.playAgain");
                        }
                    }

                    var dispatcher = System.Windows.Application.Current?.Dispatcher;
                    if (dispatcher != null &&
                        !dispatcher.HasShutdownStarted &&
                        !dispatcher.HasShutdownFinished &&
                        !dispatcher.CheckAccess())
                    {
                        _ = dispatcher.BeginInvoke(ResetButton);
                    }
                    else if (dispatcher == null || dispatcher.CheckAccess())
                    {
                        ResetButton();
                    }
                }
            });
        }
        return Task.CompletedTask;
    }

    #region Quick Report Export

    [RelayCommand]
    private async Task ExportQuickReportPdfAsync()
    {
        if (_reportService == null || !IsComplete) return;

        var maskSensitive = _settingsService?.Settings.MaskSensitiveData ?? false;

        var dialog = new SaveFileDialog
        {
            Filter = "PDF Files (*.pdf)|*.pdf",
            DefaultExt = ".pdf",
            FileName = $"QuickTest_{DateTime.Now:yyyyMMdd_HHmmss}.pdf",
            InitialDirectory = ResolveExportInitialDirectory()
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                StatusText = L("quickTest.export.exportingPdf");
                var session = CreateQuickTestSession();
                await _reportService.GenerateQuickReportPdfAsync(session, dialog.FileName, false, maskSensitive);
                if (_winPe.IsWinPe)
                {
                    StatusText = string.Format(L("Report.SavedWinPeNoPreview"), dialog.FileName);
                }
                else
                {
                    StatusText = L("quickTest.export.pdfSuccess");
                    TryOpenExportedFile(dialog.FileName);
                }
            }
            catch (Exception ex)
            {
                StatusText = $"{L("quickTest.export.pdfError")}{ex.Message}";
            }
        }
    }

    [RelayCommand]
    private async Task ExportQuickReportHtmlAsync()
    {
        if (_reportService == null || !IsComplete) return;

        var maskSensitive = _settingsService?.Settings.MaskSensitiveData ?? false;

        var dialog = new SaveFileDialog
        {
            Filter = "HTML Files (*.html)|*.html",
            DefaultExt = ".html",
            FileName = $"QuickTest_{DateTime.Now:yyyyMMdd_HHmmss}.html",
            InitialDirectory = ResolveExportInitialDirectory()
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                StatusText = L("quickTest.export.exportingHtml");
                var session = CreateQuickTestSession();
                await _reportService.GenerateQuickReportHtmlAsync(session, dialog.FileName, false, maskSensitive);
                if (_winPe.IsWinPe)
                {
                    StatusText = string.Format(L("Report.SavedWinPeNoPreview"), dialog.FileName);
                }
                else
                {
                    StatusText = L("quickTest.export.htmlSuccess");
                    TryOpenExportedFile(dialog.FileName);
                }
            }
            catch (Exception ex)
            {
                StatusText = $"{L("quickTest.export.htmlError")}{ex.Message}";
            }
        }
    }

    private string ResolveExportInitialDirectory()
    {
        if (_winPe.IsWinPe)
        {
            var peReports = _pathResolver.GetReportsDirectory();
            if (!string.IsNullOrEmpty(peReports) && AppDataPathResolver.TryCreateDirectory(peReports))
                return peReports;
        }

        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (!string.IsNullOrWhiteSpace(desktop) && Directory.Exists(desktop))
            return desktop;

        var fallback = _pathResolver.GetReportsDirectory();
        if (!string.IsNullOrEmpty(fallback) && AppDataPathResolver.TryCreateDirectory(fallback))
            return fallback;

        return Path.GetTempPath();
    }

    private static void TryOpenExportedFile(string path)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "[QuickTest] Could not auto-open exported file {Path}", path);
        }
    }

    /// <summary>
    /// Create QuickTestSession from current test results for report generation.
    /// </summary>
    private QuickTestSession CreateQuickTestSession()
    {
        var testStatuses = GetCurrentTestStatuses();
        var scoreResult = _scoreEngine.Calculate(testStatuses);

        return new QuickTestSession
        {
            Date = DateTime.Now,
            MachineName = Environment.MachineName,
            MachineModel = LaptopModel,
            Hardware = new HardwareSummary
            {
                Manufacturer = LaptopManufacturer,
                Model = LaptopModel,
                SerialNumber = LaptopSerial,
                CPU = CpuName,
                GPU = GpuName,
                RAM = RamInfo,
                Storage = StorageInfo,
                StorageType = StorageType,
                Display = DisplayResult,
                Battery = BatteryCapacity,
                OS = Environment.OSVersion.ToString()
            },
            Results = new List<QuickTestResultItem>
            {
                CreateQuickTestResult("Hardware", HardwareStatus, HardwareResult),
                CreateQuickTestResult("Storage", StorageStatus, StorageResult),
                CreateQuickTestResult("Battery", BatteryStatus, BatteryResult),
                CreateQuickTestResult("Display", DisplayStatus, DisplayResult),
                CreateQuickTestResult("Keyboard", KeyboardStatus, KeyboardResult),
                CreateQuickTestResult("Touchpad", TouchpadStatus, TouchpadResult),
                CreateQuickTestResult("Speaker", SpeakerStatus, SpeakerResult),
                CreateQuickTestResult("Microphone", MicrophoneStatus, MicrophoneResult),
                CreateQuickTestResult("Camera", CameraStatus, CameraResult)
            },
            Score = scoreResult.TotalScore,
            Verdict = L(scoreResult.Verdict),
            Deductions = LocalizeDeductions(scoreResult.Deductions)
        };
    }

    private static QuickTestResultItem CreateQuickTestResult(string testName, string status, string details)
    {
        var maxPoints = QuickTestScoreEngine.TestPoints.GetValueOrDefault(testName, 0);
        var earnedPoints = status switch
        {
            "Passed" => maxPoints,
            "Warning" => maxPoints / 2,
            _ => 0
        };

        return new QuickTestResultItem
        {
            TestName = testName,
            Status = status,
            Details = details,
            MaxPoints = maxPoints,
            EarnedPoints = earnedPoints
        };
    }

    #endregion

    internal bool IsDisposed => _disposed;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _stopped = true;
        _userInputTask?.TrySetCanceled();
        var autoCts = Interlocked.Exchange(ref _autoStartCts, null);
        CancelSafe(autoCts);
        autoCts?.Dispose();
        var cts = Interlocked.Exchange(ref _cts, null);
        CancelSafe(cts);
        var kbCts = Interlocked.Exchange(ref _keyboardCts, null);
        CancelSafe(kbCts);
        var spkCts = Interlocked.Exchange(ref _speakerToggleCts, null);
        CancelSafe(spkCts);
        _speakerService?.Stop();
        _microphoneService?.StopRecording();
        _resultsStore.ResultsChanged -= OnResultsStoreChanged;
        if (_microphoneService != null)
        {
            _microphoneService.InputLevelChanged -= OnMicrophoneLevelChanged;
            _microphoneService.StatusChanged -= OnMicrophoneStatusChanged;
        }
        GC.SuppressFinalize(this);
    }
}

public partial class WizardStep : ObservableObject
{
    private readonly ILocalizationService? _localization;
    
    private string L(string key) => _localization?.Get(key) ?? key;
    
    public WizardStep(ILocalizationService? localization = null)
    {
        _localization = localization;
    }
    
    [ObservableProperty] private int _number;
    [ObservableProperty] private string _title = "";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(StatusTextVi))] private string _status = "Pending";
    
    public string StatusTextVi => Status switch
    {
        "Pending" => L("quickTest.wizardStatus.pending"),
        "Running" => L("quickTest.wizardStatus.running"),
        "Passed" => L("quickTest.wizardStatus.passed"),
        "Warning" => L("quickTest.wizardStatus.warning"),
        "Failed" => L("quickTest.wizardStatus.failed"),
        "Skipped" => L("quickTest.wizardStatus.skipped"),
        _ => Status
    };

    public override string ToString() => $"{Number}. {Title} ({StatusTextVi})";
}
