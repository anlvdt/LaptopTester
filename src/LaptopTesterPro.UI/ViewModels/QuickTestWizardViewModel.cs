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

public partial class QuickTestWizardViewModel : ObservableObject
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
    private readonly TestResultsStore _resultsStore;
    private readonly IQuickTestScoreEngine _scoreEngine;
    private CancellationTokenSource? _cts;
    private bool _hasAutoStarted;
    private TaskCompletionSource<bool>? _userInputTask;

    private string L(string key) => _localization?.Get(key) ?? key;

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
        ISettingsService? settingsService = null)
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
        _resultsStore = TestResultsStore.Instance;
        _scoreEngine = scoreEngine ?? new QuickTestScoreEngine();
        StatusText = L("quickTest.ready");
        SpeakerButtonText = L("quickTest.speaker.play");
        InitializeSteps();
    }
    
    public async Task AutoStartAsync()
    {
        if (_hasAutoStarted || IsRunning) return;
        _hasAutoStarted = true;
        await Task.Delay(500);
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

    [RelayCommand]
    private async Task StartTestAsync()
    {
        if (IsRunning) return;
        IsRunning = true;
        IsComplete = false;
        _cts = new CancellationTokenSource();
        
        // Start quick test mode
        _quickTestNav?.StartQuickTestMode();
        
        try
        {
            await RunStep1HardwareAsync();
            if (_cts.Token.IsCancellationRequested) return;
            await RunStep2StorageAsync();
            if (_cts.Token.IsCancellationRequested) return;
            await RunStep3BatteryAsync();
            if (_cts.Token.IsCancellationRequested) return;
            await RunStep4DisplayAsync();
            if (_cts.Token.IsCancellationRequested) return;
            await RunStep5KeyboardAsync();
            if (_cts.Token.IsCancellationRequested) return;
            await RunStep6TouchpadAsync();
            if (_cts.Token.IsCancellationRequested) return;
            await RunStep7SpeakerAsync();
            if (_cts.Token.IsCancellationRequested) return;
            await RunStep8MicrophoneAsync();
            if (_cts.Token.IsCancellationRequested) return;
            await RunStep9CameraAsync();
            if (_cts.Token.IsCancellationRequested) return;
            await RunStep10SummaryAsync();
            
            IsComplete = true;
            StatusText = L("quickTest.complete");
        }
        catch (Exception ex) { StatusText = $"{L("quickTest.error")}{ex.Message}"; }
        finally
        {
            IsRunning = false;
            _quickTestNav?.EndQuickTestMode();
            WaitingForDisplayConfirm = WaitingForKeyboardTest = WaitingForTouchpadConfirm = WaitingForSpeakerConfirm = WaitingForMicrophoneConfirm = WaitingForCameraConfirm = false;
        }
    }

    [RelayCommand]
    private void StopTest()
    {
        _cts?.Cancel();
        _userInputTask?.TrySetCanceled();
        IsRunning = false;
        StatusText = L("quickTest.stopped");
    }

    private async Task RunStep1HardwareAsync()
    {
        CurrentStep = 1;
        Steps[0].Status = "Running";
        StatusText = L("quickTest.status.checkingHardware");
        ProgressPercent = 5;
        await Task.Delay(500);
        
        var (sysInfo, cpu, ram, storages, gpus) = await Task.Run(async () =>
        {
            var sys = await _hardwareService.GetSystemInfoAsync();
            var c = await _hardwareService.GetCpuInfoAsync();
            var r = await _hardwareService.GetRamInfoAsync();
            var s = await _hardwareService.GetStorageInfoAsync();
            var g = await _hardwareService.GetGpuInfoAsync();
            return (sys, c, r, s, g);
        });
        
        // System info
        LaptopManufacturer = sysInfo.Manufacturer ?? "Unknown";
        LaptopModel = sysInfo.Model ?? "Unknown";
        LaptopSerial = sysInfo.SerialNumber ?? "Unknown";
        
        CpuName = cpu.Name ?? L("quickTest.unknownCpu");
        RamInfo = $"{ram.TotalCapacity / (1024.0 * 1024 * 1024):F0} GB {ram.Speed} MHz";
        GpuName = gpus.FirstOrDefault()?.Name ?? "Unknown GPU";
        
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
        UpdateRunningScore(HardwareStatus);
        ProgressPercent = 10;
        await Task.Delay(800);
    }

    private async Task RunStep2StorageAsync()
    {
        CurrentStep = 2;
        Steps[1].Status = "Running";
        StatusText = L("quickTest.status.checkingStorage");
        ProgressPercent = 12;
        await Task.Delay(800);
        
        if (_storageService != null)
        {
            try
            {
                StatusText = L("quickTest.status.readingSmart");
                var drives = await _storageService.GetDrivesAsync();
                await Task.Delay(500);
                
                if (drives.Any())
                {
                    var mainDrive = drives.FirstOrDefault(d => d.Letter == "C") ?? drives.First();
                    var health = await _storageService.GetHealthInfoAsync(mainDrive.Letter);
                    StorageHealth = health.HealthPercent;
                    StorageHealthStatus = health.HealthPercent >= 80 ? L("quickTest.storage.good") : health.HealthPercent >= 50 ? L("quickTest.storage.average") : L("quickTest.storage.weak");
                    StorageStatus = health.HealthPercent >= 80 ? "Passed" : health.HealthPercent >= 50 ? "Warning" : "Failed";
                    StorageResult = $"{StorageType} - {StorageHealth}%";
                    StatusText = $"{L("quickTest.storage.label")}: {StorageHealthStatus} ({StorageHealth}%)";
                    await Task.Delay(1000);
                }
                else
                {
                    StorageStatus = "Warning";
                    StorageResult = L("quickTest.storage.cannotReadSmart");
                    await Task.Delay(1000);
                }
            }
            catch (Exception ex)
            {
                Serilog.Log.Warning(ex, "[QuickTest] Storage check failed");
                StorageHealth = 0;
                StorageStatus = "Warning";
                StorageResult = L("quickTest.storage.cannotReadSmart");
                await Task.Delay(1000);
            }
        }
        else { StorageStatus = "Skipped"; StorageResult = StorageType; }
        
        Steps[1].Status = StorageStatus;
        UpdateRunningScore(StorageStatus);
        ProgressPercent = 18;
    }

    private async Task RunStep3BatteryAsync()
    {
        CurrentStep = 3;
        Steps[2].Status = "Running";
        StatusText = L("quickTest.status.checkingBattery");
        ProgressPercent = 20;
        await Task.Delay(500);
        
        var battery = await Task.Run(() => _batteryService.GetBatteryInfoAsync());
        HasBattery = battery.DesignCapacityMWh > 0;
        BatteryHealth = HasBattery ? (int)battery.HealthPercent : 0;
        BatteryCapacity = HasBattery ? $"{battery.FullChargeCapacityMWh / 1000.0:F1} / {battery.DesignCapacityMWh / 1000.0:F1} Wh" : L("quickTest.battery.noBattery");
        
        if (!HasBattery) { BatteryStatus = "Skipped"; BatteryResult = L("quickTest.battery.noBattery"); }
        else if (BatteryHealth < 0) { BatteryStatus = "Warning"; BatteryResult = L("quickTest.battery.unknownHealth"); }
        else if (BatteryHealth >= 80) { BatteryStatus = "Passed"; BatteryResult = $"{L("quickTest.battery.good")} ({BatteryHealth}%)"; }
        else if (BatteryHealth >= 50) { BatteryStatus = "Warning"; BatteryResult = $"{L("quickTest.battery.degraded")} ({BatteryHealth}%)"; }
        else { BatteryStatus = "Failed"; BatteryResult = $"{L("quickTest.battery.weak")} ({BatteryHealth}%)"; }
        
        Steps[2].Status = BatteryStatus;
        UpdateRunningScore(BatteryStatus);
        ProgressPercent = 28;
        await Task.Delay(500);
    }

    private async Task RunStep4DisplayAsync()
    {
        CurrentStep = 4;
        Steps[3].Status = "Running";
        StatusText = L("quickTest.status.checkingDisplay");
        ProgressPercent = 30;

        {
            WaitingForDisplayConfirm = true;
            _userInputTask = new TaskCompletionSource<bool>();
            
            // Wait for user confirmation or 60s timeout
            await Task.WhenAny(_userInputTask.Task, Task.Delay(TimeSpan.FromSeconds(60)));
            
            WaitingForDisplayConfirm = false;
            if (!DisplayConfirmed) { DisplayStatus = "Skipped"; DisplayResult = L("quickTest.timeout"); }
        }
        
        Steps[3].Status = DisplayStatus;
        UpdateRunningScore(DisplayStatus);
        ProgressPercent = 38;
    }

    [RelayCommand] private void ConfirmDisplayOk() { DisplayConfirmed = true; DisplayStatus = "Passed"; DisplayResult = L("quickTest.display.good"); _userInputTask?.TrySetResult(true); }
    [RelayCommand] private void ConfirmDisplayBad() { DisplayConfirmed = true; DisplayStatus = "Failed"; DisplayResult = L("quickTest.hasIssue"); _userInputTask?.TrySetResult(true); }
    [RelayCommand] private void SkipDisplayTest() { DisplayConfirmed = true; DisplayStatus = "Skipped"; DisplayResult = L("quickTest.skipped"); _userInputTask?.TrySetResult(true); }

    private CancellationTokenSource? _keyboardCts;
    
    private async Task RunStep5KeyboardAsync()
    {
        CurrentStep = 5;
        Steps[4].Status = "Running";
        StatusText = L("quickTest.status.checkingKeyboard");
        ProgressPercent = 42;

        // Reset keyboard service state for fresh metrics
        if (_keyboardTestService != null)
        {
            _keyboardCts = new CancellationTokenSource();
            // Start test in background (installs hook for Fn lock detection)
            _ = Task.Run(() => _keyboardTestService.StartTestAsync(_keyboardCts.Token));
            await Task.Delay(100); // Let hook install
        }

        {
            WaitingForKeyboardTest = true;
            StatusText = L("quickTest.status.pressKeysToTest");
            _userInputTask = new TaskCompletionSource<bool>();
            
            await Task.WhenAny(_userInputTask.Task, Task.Delay(TimeSpan.FromSeconds(120)));
            
            WaitingForKeyboardTest = false;
            if (KeyboardStatus == "Pending") { KeyboardStatus = "Skipped"; KeyboardResult = L("quickTest.timeout"); }
        }

        // Stop keyboard hook
        _keyboardCts?.Cancel();
        
        // Capture final metrics from keyboard service
        if (_keyboardTestService != null)
        {
            await Task.Delay(50); // Let hook cleanup
            var finalReport = _keyboardTestService.GetCurrentReport();
            MaxSimultaneousKeys = finalReport.MaxSimultaneousKeys;
            FnLockWarning = finalReport.FnLockWarning;
        }
        
        Steps[4].Status = KeyboardStatus;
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

    private async Task RunStep6TouchpadAsync()
    {
        CurrentStep = 6;
        Steps[5].Status = "Running";
        StatusText = L("quickTest.status.checkingTouchpad");
        ProgressPercent = 54;

        {
            WaitingForTouchpadConfirm = true;
            StatusText = L("quickTest.status.moveTouchpad");
            _userInputTask = new TaskCompletionSource<bool>();
            
            await Task.WhenAny(_userInputTask.Task, Task.Delay(TimeSpan.FromSeconds(120)));
            
            WaitingForTouchpadConfirm = false;
            if (TouchpadStatus == "Pending") { TouchpadStatus = "Skipped"; TouchpadResult = L("quickTest.timeout"); }
        }
        
        Steps[5].Status = TouchpadStatus;
        UpdateRunningScore(TouchpadStatus);
        ProgressPercent = 62;
    }

    [RelayCommand] private void ConfirmTouchpadOk() { TouchpadStatus = "Passed"; TouchpadResult = L("quickTest.touchpad.good"); _userInputTask?.TrySetResult(true); }
    [RelayCommand] private void ConfirmTouchpadBad() { TouchpadStatus = "Failed"; TouchpadResult = L("quickTest.hasIssue"); _userInputTask?.TrySetResult(true); }
    [RelayCommand] private void SkipTouchpadTest() { TouchpadStatus = "Skipped"; TouchpadResult = L("quickTest.skipped"); _userInputTask?.TrySetResult(true); }

    private async Task RunStep7SpeakerAsync()
    {
        CurrentStep = 7;
        Steps[6].Status = "Running";
        StatusText = L("quickTest.status.checkingSpeaker");
        ProgressPercent = 66;

        {
            WaitingForSpeakerConfirm = true;
            StatusText = L("quickTest.status.setVolume");
            _userInputTask = new TaskCompletionSource<bool>();
            
            // Start playing in background (Infinite Loop until Stop)
            // Duration -1 triggers infinite loop in service
            IsSpeakerPlaying = true;
            SpeakerButtonIcon = "\xE71A"; // Stop
            SpeakerButtonText = L("quickTest.speaker.stop");
            var playTask = _speakerService?.PlayStereoTestAsync(-1, _cts?.Token ?? CancellationToken.None);
            
            await Task.WhenAny(_userInputTask.Task, Task.Delay(TimeSpan.FromSeconds(60)));
            
            // Stop audio if user confirmed early
            _speakerService?.Stop();
            
            WaitingForSpeakerConfirm = false;
            if (SpeakerStatus == "Pending") { SpeakerStatus = "Skipped"; SpeakerResult = L("quickTest.timeout"); }
        }
        
        Steps[6].Status = SpeakerStatus;
        UpdateRunningScore(SpeakerStatus);
        ProgressPercent = 74;
    }

    [RelayCommand] private void ConfirmSpeakerOk() { SpeakerStatus = "Passed"; SpeakerResult = L("quickTest.speaker.good"); _userInputTask?.TrySetResult(true); }
    [RelayCommand] private void ConfirmSpeakerBad() { SpeakerStatus = "Failed"; SpeakerResult = L("quickTest.hasIssue"); _userInputTask?.TrySetResult(true); }
    [RelayCommand] private void SkipSpeakerTest() { SpeakerStatus = "Skipped"; SpeakerResult = L("quickTest.skipped"); _userInputTask?.TrySetResult(true); }

    private async Task RunStep8MicrophoneAsync()
    {
        CurrentStep = 8;
        Steps[7].Status = "Running";
        StatusText = L("quickTest.status.checkingMicrophone");
        ProgressPercent = 76;
        
        if (_microphoneService != null)
        {
            try
            {
                // Subscribe to level changes
                _microphoneService.InputLevelChanged += OnMicrophoneLevelChanged;
                
                StatusText = L("quickTest.status.speakToMic");
                WaitingForMicrophoneConfirm = true;
                _userInputTask = new TaskCompletionSource<bool>();
                
                // Start recording
                var recordingTask = _microphoneService.StartRecordingAsync(_cts?.Token ?? CancellationToken.None);
                
                // Wait for user confirmation or timeout
                await Task.WhenAny(_userInputTask.Task, Task.Delay(TimeSpan.FromSeconds(30)));
                
                // Stop recording
                _microphoneService.StopRecording();
                _microphoneService.InputLevelChanged -= OnMicrophoneLevelChanged;
                
                // Calculate SNR from recorded data
                try
                {
                    var recordedData = _microphoneService.GetRecordedData();
                    if (recordedData != null && recordedData.Length > 0 && _microphoneService is MicrophoneTestService micService)
                    {
                        // Use a noise floor estimate (ambient noise ~0.002 RMS for typical environments)
                        MicrophoneSNR = micService.CalculateSNR(recordedData, 0.002);
                    }
                }
                catch (Exception ex) { Serilog.Log.Debug(ex, "[QuickTest] SNR calculation failed"); }
                
                WaitingForMicrophoneConfirm = false;
                if (MicrophoneStatus == "Pending") { MicrophoneStatus = "Skipped"; MicrophoneResult = L("quickTest.timeout"); }
            }
            catch
            {
                MicrophoneStatus = "Warning";
                MicrophoneResult = L("quickTest.microphone.testError");
            }
        }
        else
        {
            WaitingForMicrophoneConfirm = true;
            StatusText = L("quickTest.status.manualMicTest");
            _userInputTask = new TaskCompletionSource<bool>();
            
            await Task.WhenAny(_userInputTask.Task, Task.Delay(TimeSpan.FromSeconds(60)));
            
            WaitingForMicrophoneConfirm = false;
            if (MicrophoneStatus == "Pending") { MicrophoneStatus = "Skipped"; MicrophoneResult = L("quickTest.skipped"); }
        }
        
        Steps[7].Status = MicrophoneStatus;
        UpdateRunningScore(MicrophoneStatus);
        ProgressPercent = 80;
    }
    
    private void OnMicrophoneLevelChanged(object? sender, double level)
    {
        MicrophoneLevel = level;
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

    private async Task RunStep9CameraAsync()
    {
        CurrentStep = 9;
        Steps[8].Status = "Running";
        StatusText = L("quickTest.status.checkingCamera");
        ProgressPercent = 84;
        
        {
            WaitingForCameraConfirm = true;
            StatusText = L("quickTest.status.cameraPreview");
            _userInputTask = new TaskCompletionSource<bool>();
            
            await Task.WhenAny(_userInputTask.Task, Task.Delay(TimeSpan.FromSeconds(120)));
            
            WaitingForCameraConfirm = false;
            if (CameraStatus == "Pending") { CameraStatus = "Skipped"; CameraResult = L("quickTest.timeout"); }
        }
        
        Steps[8].Status = CameraStatus;
        UpdateRunningScore(CameraStatus);
        ProgressPercent = 90;
    }

    [RelayCommand] private void ConfirmCameraOk() { CameraStatus = "Passed"; CameraResult = L("quickTest.camera.good"); _userInputTask?.TrySetResult(true); }
    [RelayCommand] private void ConfirmCameraBad() { CameraStatus = "Failed"; CameraResult = L("quickTest.hasIssue"); _userInputTask?.TrySetResult(true); }
    [RelayCommand] private void SkipCameraTest() { CameraStatus = "Skipped"; CameraResult = L("quickTest.skipped"); _userInputTask?.TrySetResult(true); }

    private async Task RunStep10SummaryAsync()
    {
        CurrentStep = 10;
        Steps[9].Status = "Running";
        StatusText = L("quickTest.status.summarizing");
        ProgressPercent = 94;
        
        // Use QuickTestScoreEngine for consistent scoring
        var testStatuses = GetCurrentTestStatuses();
        var scoreResult = _scoreEngine.Calculate(testStatuses);
        
        OverallScore = scoreResult.TotalScore;
        OverallVerdict = L(scoreResult.Verdict);
        VerdictColor = scoreResult.VerdictColor;
        
        // Update deductions for UI display, resolving localization keys
        ScoreDeductions.Clear();
        foreach (var deduction in scoreResult.Deductions)
        {
            // Resolve pipe-delimited reason: "evaluation.deduction.warning|Hardware|7"
            var parts = deduction.Reason.Split('|');
            if (parts.Length == 3)
            {
                var formatKey = parts[0];
                var testName = L($"evaluation.testName.{parts[1].ToLowerInvariant()}");
                var points = parts[2];
                deduction.Reason = string.Format(L(formatKey), testName, points);
            }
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
            OverallResult = string.Join(", ", scoreResult.Deductions.Select(d => d.TestName));
        }
        else
        {
            OverallStatus = "Failed";
            OverallResult = string.Join(", ", scoreResult.Deductions.Select(d => d.TestName));
        }
        
        Steps[9].Status = OverallStatus;
        ProgressPercent = 100;
        
        // Save results to TestResultsStore for Report
        SaveResultsToStore();
        
        // Save session to History
        SaveSessionToHistory();
        
        await Task.Delay(500);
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
    
    private void SaveResultsToStore()
    {
        // Convert status string to TestStatus enum
        TestStatus ToTestStatus(string status) => status switch
        {
            "Passed" => TestStatus.Passed,
            "Warning" => TestStatus.Warning,
            "Failed" => TestStatus.Failed,
            "Skipped" => TestStatus.Skipped,
            _ => TestStatus.NotStarted
        };
        
        // Tag all results with QuickTest source for filtering
        _resultsStore.UpdateResult(TestNames.Hardware, ToTestStatus(HardwareStatus), HardwareResult, TestSource.QuickTest);
        _resultsStore.UpdateResult(TestNames.Storage, ToTestStatus(StorageStatus), StorageResult, TestSource.QuickTest);
        _resultsStore.UpdateResult(TestNames.Battery, ToTestStatus(BatteryStatus), BatteryResult, TestSource.QuickTest);
        _resultsStore.UpdateResult(TestNames.Display, ToTestStatus(DisplayStatus), DisplayResult, TestSource.QuickTest);
        _resultsStore.UpdateResult(TestNames.Keyboard, ToTestStatus(KeyboardStatus), KeyboardResult, TestSource.QuickTest);
        _resultsStore.UpdateResult(TestNames.Touchpad, ToTestStatus(TouchpadStatus), TouchpadResult, TestSource.QuickTest);
        _resultsStore.UpdateResult(TestNames.Speaker, ToTestStatus(SpeakerStatus), SpeakerResult, TestSource.QuickTest);
        _resultsStore.UpdateResult(TestNames.Microphone, ToTestStatus(MicrophoneStatus), MicrophoneResult, TestSource.QuickTest);
        _resultsStore.UpdateResult(TestNames.Camera, ToTestStatus(CameraStatus), CameraResult, TestSource.QuickTest);
    }
    
    private void SaveSessionToHistory()
    {
        if (_historyService == null) return;
        
        var session = new TestSession
        {
            Date = DateTime.Now,
            MachineName = Environment.MachineName,
            MachineModel = CpuName,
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
        _userInputTask?.TrySetCanceled();
        _keyboardCts?.Cancel();
        _keyboardCts?.Dispose();
        _keyboardCts = null;
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        CurrentStep = 0; IsComplete = false; ProgressPercent = 0;
        StatusText = L("quickTest.ready"); _hasAutoStarted = false;
        RunningScore = 0; VerdictColor = VerdictBands.ColorGood;
        ScoreDeductions.Clear();
        HardwareStatus = BatteryStatus = DisplayStatus = KeyboardStatus = TouchpadStatus = SpeakerStatus = MicrophoneStatus = CameraStatus = StorageStatus = OverallStatus = "Pending";
        HardwareResult = BatteryResult = DisplayResult = KeyboardResult = TouchpadResult = SpeakerResult = MicrophoneResult = CameraResult = StorageResult = OverallResult = "";
        CpuName = RamInfo = StorageInfo = StorageType = StorageHealthStatus = GpuName = BatteryCapacity = OverallVerdict = "";
        StorageHealth = BatteryHealth = OverallScore = 0;
        DisplayConfirmed = false;
        FnLockWarning = false; MaxSimultaneousKeys = 0;
        MicrophoneSNR = 0;
        foreach (var step in Steps) step.Status = "Pending";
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
        if (_speakerService == null) return Task.CompletedTask;

        if (IsSpeakerPlaying)
        {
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
            
            // Don't await the infinite loop here, otherwise the Command stays "Running" 
            // and might disable the button depending on RelayCommand settings.
            // Fire and forget, but handle exceptions/finally in the task.
            _ = Task.Run(async () => 
            {
                try
                {
                    await _speakerService.PlayStereoTestAsync(-1, _cts?.Token ?? CancellationToken.None);
                }
                catch (OperationCanceledException) { /* Expected when stopped */ }
                catch (Exception ex)
                {
                    Serilog.Log.Warning(ex, "[QuickTest] Speaker play error");
                }
                finally 
                {
                     // Update UI back to Play state if stopped externally or naturally
                     System.Windows.Application.Current?.Dispatcher?.Invoke(() => 
                     {
                         if (IsSpeakerPlaying && (_cts?.IsCancellationRequested ?? true))
                         {
                             IsSpeakerPlaying = false;
                             SpeakerButtonIcon = "\xE768";
                             SpeakerButtonText = L("quickTest.speaker.playAgain");
                         }
                     });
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
            FileName = $"QuickTest_{DateTime.Now:yyyyMMdd_HHmmss}.pdf"
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                StatusText = L("quickTest.export.exportingPdf");
                var session = CreateQuickTestSession();
                await _reportService.GenerateQuickReportPdfAsync(session, dialog.FileName, false, maskSensitive);
                StatusText = L("quickTest.export.pdfSuccess");
                
                // Open the file
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = dialog.FileName,
                    UseShellExecute = true
                });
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
            FileName = $"QuickTest_{DateTime.Now:yyyyMMdd_HHmmss}.html"
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                StatusText = L("quickTest.export.exportingHtml");
                var session = CreateQuickTestSession();
                await _reportService.GenerateQuickReportHtmlAsync(session, dialog.FileName, false, maskSensitive);
                StatusText = L("quickTest.export.htmlSuccess");
                
                // Open the file
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = dialog.FileName,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                StatusText = $"{L("quickTest.export.htmlError")}{ex.Message}";
            }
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
            Deductions = scoreResult.Deductions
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
}
