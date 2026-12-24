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
    private long _playbackGeneration;
    private string? _activeChannelKey;
    private bool _disposed;
    private bool _hasSpeakerDevice;
    private bool _explicitFailure;
    internal Func<MissingDriverDevice?>? MissingDriverLookup { get; set; }

    private string L(string key) => _localization?.Get(key) ?? key;

    private string LOr(string key, string fallback)
    {
        var value = _localization?.Get(key);
        return !string.IsNullOrEmpty(value) && !string.Equals(value, key, StringComparison.Ordinal)
            ? value
            : fallback;
    }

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

    [ObservableProperty]
    private SpeakerRenderEndpointKind _renderEndpointKind;

    [ObservableProperty]
    private bool _isVirtualEndpoint;

    [ObservableProperty]
    private string _endpointWarning = "";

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
            _speakerService.LeftLevelChanged += OnLeftLevelChanged;
            _speakerService.RightLevelChanged += OnRightLevelChanged;
        }

        _ = LoadSpeakerInfoAsync();
        OnPropertyChanged(nameof(IsInQuickTestMode));
    }

    private static void CancelSafe(CancellationTokenSource? cts)
    {
        if (cts == null) return;
        try { cts.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    private void OnLeftLevelChanged(object? sender, double level)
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
                if (!_disposed) LeftLevel = level;
            });
        }
        else if (dispatcher == null || dispatcher.CheckAccess())
        {
            LeftLevel = level;
        }
    }

    private void OnRightLevelChanged(object? sender, double level)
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
                if (!_disposed) RightLevel = level;
            });
        }
        else if (dispatcher == null || dispatcher.CheckAccess())
        {
            RightLevel = level;
        }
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
            _hasSpeakerDevice = false;
            RenderEndpointKind = SpeakerRenderEndpointKind.Unknown;
            IsVirtualEndpoint = false;
            EndpointWarning = "";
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
            if (info == null)
            {
                _hasSpeakerDevice = false;
                return;
            }
            bool speakerUnavailable = !info.IsDefault || info.SampleRate <= 0 ||
                string.Equals(info.DeviceName, "None", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(info.DeviceName, "Unknown", StringComparison.OrdinalIgnoreCase);
            if (speakerUnavailable)
            {
                _hasSpeakerDevice = false;
                RenderEndpointKind = SpeakerRenderEndpointKind.Unknown;
                IsVirtualEndpoint = false;
                EndpointWarning = "";
                var missing = MissingDriverLookup?.Invoke() ?? (_speakerService as SpeakerTestService)?.LastMissingDriver;
                if (missing != null)
                {
                    SpeakerInfo = $"{missing.DeviceName} ({L("common.noDriver")})";
                    AudioInterface = L("common.noDriver");
                    StatusMessage = $"⚠ {string.Format(L("speaker.noDriverWarning"), missing.DeviceName, missing.ErrorCode)}";
                }
                else
                {
                    SpeakerInfo = L("speaker.noSpeakerOrDriver");
                    AudioInterface = L("common.noDriver");
                    StatusMessage = $"⚠ {L("speaker.noSpeakerOrDriver")}";
                }
                SampleRate = "---";
                Channels = "---";
                BitDepth = "---";
                return;
            }
            _hasSpeakerDevice = true;
            SpeakerInfo = info.DeviceName;
            SampleRate = FormatSampleRate(info.SampleRate);
            Channels = info.Channels == 1 ? "Mono" : info.Channels == 2 ? "Stereo" : $"{info.Channels}.1 Surround";
            AudioInterface = DetectAudioInterface(info.DeviceName);
            BitDepth = DetectBitDepth(info.DeviceName, info.SampleRate);

            RenderEndpointKind = (_speakerService as SpeakerTestService)?.LastRenderEndpointKind ??
                                 SpeakerTestService.ClassifyRenderEndpoint(info.DeviceName);
            IsVirtualEndpoint = RenderEndpointKind == SpeakerRenderEndpointKind.Virtual;
            EndpointWarning = IsVirtualEndpoint
                ? LOr("audio.virtualDeviceWarning", "Virtual audio device active — test may not reflect built-in hardware")
                : "";
            if (IsVirtualEndpoint)
                StatusMessage = $"⚠ {EndpointWarning}";
            
            // Audio jack detection
            var jackStatus = SpeakerTestService.DetectAudioJackStatus();
            AudioJackDetected = jackStatus.JackDetected;
            AudioJackStatus = jackStatus.IsPlugged 
                ? $"✓ {jackStatus.DeviceName} (Plugged in)" 
                : jackStatus.JackDetected 
                    ? $"○ {jackStatus.DeviceName} (Not plugged)" 
                    : "No audio jack";
            AudioJackWarning = !string.IsNullOrEmpty(EndpointWarning) ? EndpointWarning : (jackStatus.Warning ?? "");
        }
        catch (Exception ex)
        {
            _hasSpeakerDevice = false;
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

    private async Task StartChannelPlaybackAsync(
        string channelKey,
        Action setButtonActive,
        string currentTestText,
        string statusText,
        Func<CancellationToken, Task>? playAction)
    {
        if (_disposed) return;

        if (IsPlaying && string.Equals(_activeChannelKey, channelKey, StringComparison.Ordinal))
        {
            await StopAsync();
            return;
        }

        await StopAsync();
        if (_disposed) return;

        var gen = Interlocked.Increment(ref _playbackGeneration);
        var cts = new CancellationTokenSource();
        var oldCts = Interlocked.Exchange(ref _cts, cts);
        CancelSafe(oldCts);
        var token = cts.Token;

        _activeChannelKey = channelKey;
        IsPlaying = true;
        setButtonActive();
        CurrentTest = currentTestText;
        StatusMessage = statusText;

        TaskHelpers.SafeFireAndForget(Task.Run(async () =>
        {
            try
            {
                if (playAction != null)
                    await playAction(token);
            }
            catch (OperationCanceledException)
            {
                // Expected on channel switch or stop
            }
            catch (Exception ex)
            {
                Serilog.Log.Warning(ex, "[Speaker] Audio playback failed");
                if (!_disposed && Interlocked.Read(ref _playbackGeneration) == gen)
                {
                    var spkVer = BuildSpeakerVerification();
                    var playbackStatus = spkVer.DowngradedToNeedsVerification ? TestStatus.Warning : TestStatus.Failed;
                    TestResultsStore.Instance.UpdateResult(TestNames.Speaker, playbackStatus, ex.Message, TestSource.Manual, spkVer);
                    await RunOnUiAsync(() => StatusMessage = $"⚠ {L("common.error")}: {ex.Message}");
                }
            }
            finally
            {
                Interlocked.CompareExchange(ref _cts, null, cts);
                cts.Dispose();

                if (!token.IsCancellationRequested && !_disposed && Interlocked.Read(ref _playbackGeneration) == gen)
                {
                    await StopForGenerationAsync(gen);
                }
            }
        }), $"Speaker.{channelKey}");
    }

    [RelayCommand]
    private Task PlayLeftChannelAsync() => StartChannelPlaybackAsync(
        "left",
        () =>
        {
            LeftButtonIcon = "\xE71A";
            LeftButtonText = L("btn.stop");
        },
        $"{L("speaker.playingLeft")} (Click to Stop)",
        L("speaker.testingLeft"),
        _speakerService == null ? null : ct => _speakerService.PlayTestToneAsync(AudioChannel.Left, -1, ct));

    [RelayCommand]
    private Task PlayRightChannelAsync() => StartChannelPlaybackAsync(
        "right",
        () =>
        {
            RightButtonIcon = "\xE71A";
            RightButtonText = L("btn.stop");
        },
        $"{L("speaker.playingRight")} (Click to Stop)",
        L("speaker.testingRight"),
        _speakerService == null ? null : ct => _speakerService.PlayTestToneAsync(AudioChannel.Right, -1, ct));

    [RelayCommand]
    private Task PlayBothChannelsAsync() => StartChannelPlaybackAsync(
        "both",
        () =>
        {
            BothButtonIcon = "\xE71A";
            BothButtonText = L("btn.stop");
        },
        $"{L("speaker.playingBoth")} (Click to Stop)",
        L("speaker.testingBoth"),
        _speakerService == null ? null : ct => _speakerService.PlayTestToneAsync(AudioChannel.Both, -1, ct));

    [RelayCommand]
    private Task PlayStereoTestAsync() => StartChannelPlaybackAsync(
        "stereo",
        () =>
        {
            StereoButtonIcon = "\xE71A";
            StereoButtonText = L("btn.stop");
        },
        $"{L("speaker.testingStereoLR")} (Click to Stop)",
        L("speaker.stereoLRHint"),
        _speakerService == null ? null : ct => _speakerService.PlayStereoTestAsync(-1, ct));

    [RelayCommand]
    private Task PlayFrequencySweepAsync() => StartChannelPlaybackAsync(
        "sweep",
        () =>
        {
            SweepButtonIcon = "\xE71A";
            SweepButtonText = L("btn.stop");
        },
        L("speaker.testingSweep"),
        L("speaker.sweepHint"),
        _speakerService == null ? null : ct => _speakerService.PlayFrequencySweepAsync(20, 20000, 10000, ct));

    [RelayCommand]
    private Task PlayPinkNoiseAsync() => StartChannelPlaybackAsync(
        "pink",
        () =>
        {
            PinkNoiseButtonIcon = "\xE71A";
            PinkNoiseButtonText = L("btn.stop");
        },
        L("speaker.testingPinkNoise"),
        L("speaker.pinkNoiseHint"),
        _speakerService == null ? null : ct => _speakerService.PlayPinkNoiseAsync(10000, ct));

    [RelayCommand]
    private Task PlayDemoMusicAsync() => StartChannelPlaybackAsync(
        "demo",
        () =>
        {
            DemoButtonIcon = "\xE71A";
            DemoButtonText = L("btn.stop");
        },
        L("speaker.testingMusic"),
        L("speaker.musicHint"),
        _speakerService == null ? null : ct => _speakerService.PlayDemoMusicAsync(30000, ct));

    private Task StopForGenerationAsync(long expectedGeneration)
    {
        if (Interlocked.Read(ref _playbackGeneration) != expectedGeneration)
            return Task.CompletedTask;
        return StopAsync();
    }

    [RelayCommand]
    public Task StopAsync()
    {
        Interlocked.Increment(ref _playbackGeneration);
        _activeChannelKey = null;
        var cts = Interlocked.Exchange(ref _cts, null);
        CancelSafe(cts);
        _speakerService?.Stop();
        return RunOnUiAsync(ResetPlaybackUi);
    }

    private void ResetPlaybackUi()
    {
        if (_disposed) return;
        IsPlaying = false;
        LeftLevel = 0;
        RightLevel = 0;
        CurrentTest = L("speaker.notTested");
        ResetButtonLabels();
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

    [RelayCommand]
    private void MarkLeftOk()
    {
        _explicitFailure = false;
        LeftSpeakerOk = true;
        UpdateStatus();
    }

    [RelayCommand]
    private void MarkRightOk()
    {
        _explicitFailure = false;
        RightSpeakerOk = true;
        UpdateStatus();
    }

    [RelayCommand]
    private void MarkFailed()
    {
        _explicitFailure = true;
        LeftSpeakerOk = false;
        RightSpeakerOk = false;
        UpdateStatus();
    }

    [RelayCommand]
    private void ResetTest()
    {
        _ = StopAsync();
        _explicitFailure = false;
        LeftSpeakerOk = false;
        RightSpeakerOk = false;
        CurrentTest = L("speaker.notTested");
        StatusMessage = !string.IsNullOrEmpty(EndpointWarning) ? $"⚠ {EndpointWarning}" : L("speaker.clickToTest");
    }
    
    [RelayCommand]
    private void ConfirmPassed()
    {
        var msg = L("quickTest.speakerGood");
        var spkVer = BuildSpeakerVerification();
        var status = IsVirtualEndpoint ? TestStatus.Warning : TestStatus.Passed;
        var details = IsVirtualEndpoint ? $"{EndpointWarning} | {msg}" : msg;
        TestResultsStore.Instance.UpdateResult(TestNames.Speaker, status, details, TestSource.Manual, spkVer);
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Speaker,
            Passed = true,
            Message = msg
        });
    }
    
    [RelayCommand]
    private void ConfirmFailed()
    {
        var msg = !LeftSpeakerOk && !RightSpeakerOk ? L("quickTest.noSound") :
              !LeftSpeakerOk ? L("quickTest.leftSpeakerFailed") :
              !RightSpeakerOk ? L("quickTest.rightSpeakerFailed") : L("quickTest.hasIssue");
        var spkVer = BuildSpeakerVerification();
        var status = spkVer.DowngradedToNeedsVerification ? TestStatus.Warning : TestStatus.Failed;
        TestResultsStore.Instance.UpdateResult(TestNames.Speaker, status, msg, TestSource.Manual, spkVer);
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
        var msg = L("quickTest.skip");
        TestResultsStore.Instance.UpdateResult(TestNames.Speaker, TestStatus.Skipped, msg, TestSource.Manual);
        _quickTestNav?.ReportTestResult(new QuickTestResult
        {
            TestType = QuickTestType.Speaker,
            Skipped = true,
            Message = msg
        });
    }

    private CrossVerificationResult BuildSpeakerVerification()
    {
        var (muted, vol, _) = WindowsAudioEndpointProbe.TryGetDefaultRenderMuteAndVolume();
        TestResultsStore.Instance.UpdateContext(ctx =>
        {
            ctx.SpeakerEndpointMuted = muted;
            ctx.SpeakerVolumeScalar = vol;
        });
        var missing = MissingDriverLookup?.Invoke() ?? (_speakerService as SpeakerTestService)?.LastMissingDriver;
        return PerTestCrossVerifier.VerifySpeaker(
            deviceDetected: _hasSpeakerDevice,
            endpointMuted: muted,
            volumeScalar: vol,
            missingDriver: missing);
    }

    private void UpdateStatus()
    {
        var spkVer = BuildSpeakerVerification();

        if (_explicitFailure)
        {
            var failMsg = L("quickTest.noSound");
            StatusMessage = $"⚠ {failMsg}";
            var status = spkVer.DowngradedToNeedsVerification ? TestStatus.Warning : TestStatus.Failed;
            TestResultsStore.Instance.UpdateResult(TestNames.Speaker, status, failMsg, TestSource.Manual, spkVer);
        }
        else if (LeftSpeakerOk && RightSpeakerOk)
        {
            if (IsVirtualEndpoint)
            {
                StatusMessage = $"⚠ {EndpointWarning}";
                TestResultsStore.Instance.UpdateResult(TestNames.Speaker, TestStatus.Warning,
                    $"{EndpointWarning} | {L("speaker.result.stereoOk")}", TestSource.Manual, spkVer);
            }
            else
            {
                StatusMessage = L("speaker.bothWorking");
                TestResultsStore.Instance.UpdateResult(TestNames.Speaker, TestStatus.Passed, L("speaker.result.stereoOk"), TestSource.Manual, spkVer);
            }
        }
        else if (LeftSpeakerOk)
        {
            StatusMessage = L("speaker.leftOkTestRight");
            TestResultsStore.Instance.UpdateResult(TestNames.Speaker, TestStatus.Warning, L("speaker.result.onlyLeftOk"), TestSource.Manual, spkVer);
        }
        else if (RightSpeakerOk)
        {
            StatusMessage = L("speaker.rightOkTestLeft");
            TestResultsStore.Instance.UpdateResult(TestNames.Speaker, TestStatus.Warning, L("speaker.result.onlyRightOk"), TestSource.Manual, spkVer);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Interlocked.Increment(ref _playbackGeneration);
        _activeChannelKey = null;
        var cts = Interlocked.Exchange(ref _cts, null);
        CancelSafe(cts);
        if (_speakerService != null)
        {
            _speakerService.LeftLevelChanged -= OnLeftLevelChanged;
            _speakerService.RightLevelChanged -= OnRightLevelChanged;
            // Stop playback only — DI owns the Singleton ISpeakerTestService lifetime
            _speakerService.Stop();
        }
        GC.SuppressFinalize(this);
    }
}
