using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;

namespace LaptopTesterPro.UI.ViewModels;

public partial class SpeakerTestViewModel : ObservableObject, IDisposable
{
    private readonly ISpeakerTestService? _speakerService;
    private readonly ILocalizationService? _localization;
    private readonly IQuickTestNavigationService? _quickTestNav;
    private CancellationTokenSource? _cts;

    private string L(string key) => _localization?.Get(key) ?? key;

    [ObservableProperty]
    private bool _isPlaying;

    [ObservableProperty]
    private string _currentTest = "";

    [ObservableProperty]
    private bool _leftSpeakerOk;

    [ObservableProperty]
    private bool _rightSpeakerOk;

    [ObservableProperty]
    private int _volume = 50;

    [ObservableProperty]
    private string _speakerInfo = "";

    [ObservableProperty]
    private string _sampleRate = "---";

    [ObservableProperty]
    private string _channels = "---";

    [ObservableProperty]
    private string _audioInterface = "---";

    [ObservableProperty]
    private string _bitDepth = "---";

    [ObservableProperty]
    private double _leftLevel;

    [ObservableProperty]
    private double _rightLevel;

    [ObservableProperty]
    private string _statusMessage = "";

    [ObservableProperty]
    private int _testFrequency = 440;

    [ObservableProperty]
    private string _leftButtonText = "";
    [ObservableProperty]
    private string _leftButtonIcon = "\xE768"; // Play

    [ObservableProperty]
    private string _rightButtonText = "";
    [ObservableProperty]
    private string _rightButtonIcon = "\xE768";

    [ObservableProperty]
    private string _bothButtonText = "";
    [ObservableProperty]
    private string _bothButtonIcon = "\xE768";

    [ObservableProperty]
    private string _stereoButtonText = "";
    [ObservableProperty]
    private string _stereoButtonIcon = "\xE768";

    [ObservableProperty]
    private string _demoButtonText = "";
    [ObservableProperty]
    private string _demoButtonIcon = "\xE768";

    [ObservableProperty]
    private string _pinkNoiseButtonText = "";
    [ObservableProperty]
    private string _pinkNoiseButtonIcon = "\xE768";

    [ObservableProperty]
    private string _sweepButtonText = "";
    [ObservableProperty]
    private string _sweepButtonIcon = "\xE768";

    [ObservableProperty]
    private int _testDuration = 15000;

    // Audio jack detection
    [ObservableProperty]
    private string _audioJackStatus = "";

    [ObservableProperty]
    private bool _audioJackDetected;

    [ObservableProperty]
    private string _audioJackWarning = "";

    // Quick Test Mode
    public bool IsInQuickTestMode => _quickTestNav?.IsInQuickTestMode == true && _quickTestNav?.CurrentTestType == QuickTestType.Speaker;

    public SpeakerTestViewModel() : this(null, null, null) { }

    public SpeakerTestViewModel(ISpeakerTestService? speakerService, ILocalizationService? localization = null, IQuickTestNavigationService? quickTestNav = null)
    {
        _speakerService = speakerService;
        _localization = localization;
        _quickTestNav = quickTestNav;
        CurrentTest = L("speaker.notTested");
        StatusMessage = L("speaker.clickToTest");
        SpeakerInfo = L("common.loading");

        // Initialize Button Text
        ResetButtonLabels();
        
        if (_speakerService != null)
        {
            _speakerService.LeftLevelChanged += (_, level) => 
                System.Windows.Application.Current?.Dispatcher?.Invoke(() => LeftLevel = level);
            _speakerService.RightLevelChanged += (_, level) => 
                System.Windows.Application.Current?.Dispatcher?.Invoke(() => RightLevel = level);
        }

        _ = LoadSpeakerInfoAsync();
        OnPropertyChanged(nameof(IsInQuickTestMode));
    }

    private void ResetButtonLabels()
    {
        LeftButtonText = L("speaker.playLeft");
        LeftButtonIcon = "\xE768"; // Play

        RightButtonText = L("speaker.playRight");
        RightButtonIcon = "\xE768";

        BothButtonText = L("speaker.playBoth");
        BothButtonIcon = "\xE768"; 

        StereoButtonText = L("speaker.stereoTest");
        StereoButtonIcon = "\xE768";

        DemoButtonText = L("speaker.playDemo");
        DemoButtonIcon = "\xE768";

        PinkNoiseButtonText = L("speaker.playPinkNoise");
        PinkNoiseButtonIcon = "\xE768";

        SweepButtonText = L("speaker.testingFrequencySweep");
        SweepButtonIcon = "\xE768";

        // Fallback
        if (string.IsNullOrEmpty(LeftButtonText) || LeftButtonText == "speaker.playLeft") LeftButtonText = "Play Left";
        if (string.IsNullOrEmpty(RightButtonText) || RightButtonText == "speaker.playRight") RightButtonText = "Play Right";
        if (string.IsNullOrEmpty(BothButtonText) || BothButtonText == "speaker.playBoth") BothButtonText = "Both Channels";
        if (string.IsNullOrEmpty(StereoButtonText) || StereoButtonText == "speaker.stereoTest") StereoButtonText = "Stereo Test";
        if (string.IsNullOrEmpty(DemoButtonText) || DemoButtonText == "speaker.playDemo") DemoButtonText = "Demo Music";
        if (string.IsNullOrEmpty(PinkNoiseButtonText) || PinkNoiseButtonText == "speaker.playPinkNoise") PinkNoiseButtonText = "Pink Noise";
        if (string.IsNullOrEmpty(SweepButtonText) || SweepButtonText == "speaker.testingFrequencySweep") SweepButtonText = "Freq Sweep";
    }

    private async Task LoadSpeakerInfoAsync()
    {
        if (_speakerService == null)
        {
            SpeakerInfo = L("speaker.serviceError");
            SampleRate = "---";
            Channels = "---";
            AudioInterface = "---";
            BitDepth = "---";
            return;
        }

        try
        {
            var info = await _speakerService.GetSpeakerInfoAsync();
            SpeakerInfo = info.DeviceName;
            SampleRate = FormatSampleRate(info.SampleRate);
            Channels = info.Channels == 1 ? "Mono" : info.Channels == 2 ? "Stereo" : $"{info.Channels}.1 Surround";
            AudioInterface = DetectAudioInterface(info.DeviceName);
            BitDepth = DetectBitDepth(info.DeviceName, info.SampleRate);
            
            // Audio jack detection
            var jackStatus = SpeakerTestService.DetectAudioJackStatus();
            AudioJackDetected = jackStatus.JackDetected;
            AudioJackStatus = jackStatus.IsPlugged 
                ? $"✓ {jackStatus.DeviceName} (Plugged in)" 
                : jackStatus.JackDetected 
                    ? $"○ {jackStatus.DeviceName} (Not plugged)" 
                    : "No audio jack";
            AudioJackWarning = jackStatus.Warning ?? "";
        }
        catch (Exception ex)
        {
            SpeakerInfo = $"Error: {ex.Message}";
        }
    }

    private static string FormatSampleRate(int sampleRate)
    {
        return sampleRate switch
        {
            >= 192000 => $"{sampleRate / 1000} kHz (Hi-Res)",
            >= 96000 => $"{sampleRate / 1000} kHz (Hi-Res)",
            >= 48000 => $"{sampleRate / 1000} kHz (DVD)",
            >= 44100 => $"{sampleRate / 1000.0:F1} kHz (CD)",
            _ => $"{sampleRate / 1000.0:F1} kHz"
        };
    }

    private static string DetectAudioInterface(string name)
    {
        var upperName = name.ToUpperInvariant();
        if (upperName.Contains("HDMI")) return "HDMI";
        if (upperName.Contains("DISPLAYPORT") || upperName.Contains("DP")) return "DisplayPort";
        if (upperName.Contains("USB")) return "USB Audio";
        if (upperName.Contains("BLUETOOTH") || upperName.Contains("BT")) return "Bluetooth";
        if (upperName.Contains("REALTEK") || upperName.Contains("CONEXANT") || upperName.Contains("CIRRUS")) return "Integrated";
        return "Analog";
    }

    private static string DetectBitDepth(string name, int sampleRate)
    {
        // Higher sample rates typically support higher bit depths
        if (sampleRate >= 96000) return "32-bit";
        if (sampleRate >= 48000) return "24-bit";
        return "16-bit";
    }

    [RelayCommand]
    private async Task PlayLeftChannelAsync()
    {
        if (IsPlaying && CurrentTest.Contains(L("speaker.playingLeft"))) { await StopAsync(); return; }
        await StopAsync();
        
        _cts = new CancellationTokenSource();
        IsPlaying = true;
        LeftButtonIcon = "\xE71A"; // Stop
        LeftButtonText = L("btn.stop");
        CurrentTest = $"{L("speaker.playingLeft")} (Click to Stop)";
        StatusMessage = L("speaker.testingLeft");

        TaskHelpers.SafeFireAndForget(Task.Run(async () =>
        {
            try { if (_speakerService != null) await _speakerService.PlayTestToneAsync(AudioChannel.Left, -1, _cts.Token); }
            catch (Exception ex) { Serilog.Log.Warning(ex, "[Speaker] Audio playback failed"); }
            finally { 
                 if (!_cts.Token.IsCancellationRequested) await StopAsync(); 
            }
        }), "Speaker.PlayLeft");
    }

    [RelayCommand]
    private async Task PlayRightChannelAsync()
    {
        if (IsPlaying && CurrentTest.Contains(L("speaker.playingRight"))) { await StopAsync(); return; }
        await StopAsync();
        
        _cts = new CancellationTokenSource();
        IsPlaying = true;
        RightButtonIcon = "\xE71A"; // Stop
        RightButtonText = L("btn.stop");
        CurrentTest = $"{L("speaker.playingRight")} (Click to Stop)";
        StatusMessage = L("speaker.testingRight");

        TaskHelpers.SafeFireAndForget(Task.Run(async () => {
            try { if (_speakerService != null) await _speakerService.PlayTestToneAsync(AudioChannel.Right, -1, _cts.Token); }
            catch (Exception ex) { Serilog.Log.Warning(ex, "[Speaker] Audio playback failed"); }
            finally { if (!_cts.Token.IsCancellationRequested) await StopAsync(); }
        }), "Speaker.Playback");
    }

    [RelayCommand]
    private async Task PlayBothChannelsAsync()
    {
        if (IsPlaying && CurrentTest.Contains(L("speaker.playingBoth"))) { await StopAsync(); return; }
        await StopAsync();
        
        _cts = new CancellationTokenSource();
        IsPlaying = true;
        BothButtonIcon = "\xE71A"; // Stop
        BothButtonText = L("btn.stop");
        CurrentTest = $"{L("speaker.playingBoth")} (Click to Stop)";
        StatusMessage = L("speaker.testingBoth");

        TaskHelpers.SafeFireAndForget(Task.Run(async () => {
            try { if (_speakerService != null) await _speakerService.PlayTestToneAsync(AudioChannel.Both, -1, _cts.Token); }
            catch (Exception ex) { Serilog.Log.Warning(ex, "[Speaker] Audio playback failed"); }
            finally { if (!_cts.Token.IsCancellationRequested) await StopAsync(); }
        }), "Speaker.Playback");
    }
    
    // ... skipping sweeps ...

    [RelayCommand]
    private async Task PlayStereoTestAsync()
    {
        if (IsPlaying && CurrentTest.Contains(L("speaker.testingStereoLR"))) { await StopAsync(); return; }
        await StopAsync();
        
        _cts = new CancellationTokenSource();
        IsPlaying = true;
        StereoButtonIcon = "\xE71A"; // Stop
        StereoButtonText = L("btn.stop");
        CurrentTest = $"{L("speaker.testingStereoLR")} (Click to Stop)";
        StatusMessage = L("speaker.stereoLRHint");

        TaskHelpers.SafeFireAndForget(Task.Run(async () => {
            try { if (_speakerService != null) await _speakerService.PlayStereoTestAsync(-1, _cts.Token); }
            catch (Exception ex) { Serilog.Log.Warning(ex, "[Speaker] Audio playback failed"); }
            finally { if (!_cts.Token.IsCancellationRequested) await StopAsync(); }
        }), "Speaker.Playback");
    }

    [RelayCommand]
    private async Task PlayFrequencySweepAsync()
    {
        if (IsPlaying) { await StopAsync(); return; }
        await StopAsync();
        
        IsPlaying = true;
        SweepButtonIcon = "\xE71A"; // Stop
        SweepButtonText = L("btn.stop");
        CurrentTest = L("speaker.testingSweep"); 
        StatusMessage = L("speaker.sweepHint");

        _cts = new CancellationTokenSource();
        TaskHelpers.SafeFireAndForget(Task.Run(async () => {
            try { if (_speakerService != null) await _speakerService.PlayFrequencySweepAsync(20, 20000, 10000, _cts.Token); }
            catch (Exception ex) { Serilog.Log.Warning(ex, "[Speaker] Audio playback failed"); }
            finally { if (!_cts.Token.IsCancellationRequested) await StopAsync(); }
        }), "Speaker.Playback");
    }

    [RelayCommand]
    private async Task PlayPinkNoiseAsync()
    {
        if (IsPlaying) { await StopAsync(); return; }
        await StopAsync();

        IsPlaying = true;
        PinkNoiseButtonIcon = "\xE71A"; // Stop
        PinkNoiseButtonText = L("btn.stop");
        CurrentTest = L("speaker.testingPinkNoise");
        StatusMessage = L("speaker.pinkNoiseHint");

        _cts = new CancellationTokenSource();
        TaskHelpers.SafeFireAndForget(Task.Run(async () => {
            try { if (_speakerService != null) await _speakerService.PlayPinkNoiseAsync(10000, _cts.Token); }
            catch (Exception ex) { Serilog.Log.Warning(ex, "[Speaker] Audio playback failed"); }
            finally { if (!_cts.Token.IsCancellationRequested) await StopAsync(); }
        }), "Speaker.Playback");
    }

    [RelayCommand]
    private async Task PlayDemoMusicAsync()
    {
        if (IsPlaying) { await StopAsync(); return; }
        await StopAsync();
        
        IsPlaying = true;
        DemoButtonIcon = "\xE71A"; // Stop
        DemoButtonText = L("btn.stop");
        CurrentTest = L("speaker.testingMusic");
        StatusMessage = L("speaker.musicHint");

        _cts = new CancellationTokenSource();
        TaskHelpers.SafeFireAndForget(Task.Run(async () => {
            try { if (_speakerService != null) await _speakerService.PlayDemoMusicAsync(30000, _cts.Token); }
            catch (Exception ex) { Serilog.Log.Warning(ex, "[Speaker] Audio playback failed"); }
            finally { if (!_cts.Token.IsCancellationRequested) await StopAsync(); }
        }), "Speaker.Playback");
    }

    // ...

    [RelayCommand]
    private Task StopAsync()
    {
        _cts?.Cancel();
        _speakerService?.Stop();
        return RunOnUiAsync(ResetPlaybackUi);
    }

    private void ResetPlaybackUi()
    {
        IsPlaying = false;
        LeftLevel = 0;
        RightLevel = 0;
        ResetButtonLabels();
    }

    private static Task RunOnUiAsync(Action action)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.CheckAccess())
        {
            action();
            return Task.CompletedTask;
        }

        return dispatcher.InvokeAsync(action).Task;
    }

    [RelayCommand]
    private void MarkLeftOk()
    {
        LeftSpeakerOk = true;
        UpdateStatus();
    }

    [RelayCommand]
    private void MarkRightOk()
    {
        RightSpeakerOk = true;
        UpdateStatus();
    }

    [RelayCommand]
    private void ResetTest()
    {
        _ = StopAsync();
        LeftSpeakerOk = false;
        RightSpeakerOk = false;
        CurrentTest = L("speaker.notTested");
        StatusMessage = L("speaker.clickToTest");
    }
    
    [RelayCommand]
    private void ConfirmPassed()
    {
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Speaker,
            Passed = true,
            Message = L("quickTest.speakerGood")
        });
    }
    
    [RelayCommand]
    private void ConfirmFailed()
    {
        var msg = !LeftSpeakerOk && !RightSpeakerOk ? L("quickTest.noSound") :
              !LeftSpeakerOk ? L("quickTest.leftSpeakerFailed") :
              !RightSpeakerOk ? L("quickTest.rightSpeakerFailed") : L("quickTest.hasIssue");
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Speaker,
            Passed = false,
            Message = msg
        });
    }
    
    [RelayCommand]
    private void SkipTest()
    {
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Speaker,
            Skipped = true,
            Message = L("quickTest.skip")
        });
    }

    private void UpdateStatus()
    {
        if (LeftSpeakerOk && RightSpeakerOk)
        {
            StatusMessage = L("speaker.bothWorking");
            TestResultsStore.Instance.UpdateResult(TestNames.Speaker, TestStatus.Passed, L("speaker.result.stereoOk"));
        }
        else if (LeftSpeakerOk)
        {
            StatusMessage = L("speaker.leftOkTestRight");
            TestResultsStore.Instance.UpdateResult(TestNames.Speaker, TestStatus.Warning, L("speaker.result.onlyLeftOk"));
        }
        else if (RightSpeakerOk)
        {
            StatusMessage = L("speaker.rightOkTestLeft");
            TestResultsStore.Instance.UpdateResult(TestNames.Speaker, TestStatus.Warning, L("speaker.result.onlyRightOk"));
        }
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        // Stop playback only — DI owns the Singleton ISpeakerTestService lifetime
        _speakerService?.Stop();
        GC.SuppressFinalize(this);
    }
}
