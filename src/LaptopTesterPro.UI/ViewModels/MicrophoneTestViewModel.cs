using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;

namespace LaptopTesterPro.UI.ViewModels;

public partial class MicrophoneTestViewModel : ObservableObject, IDisposable
{
    private readonly IMicrophoneTestService? _microphoneService;
    private readonly ILocalizationService? _localization;
    private CancellationTokenSource? _cts;
    private DateTime _recordingStartTime;
    private volatile bool _aborted;
    private bool _disposed;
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
    private bool _isRecording;

    [ObservableProperty]
    private bool _isPlaying;

    [ObservableProperty]
    private double _inputLevel;

    [ObservableProperty]
    private string _microphoneName = "";

    [ObservableProperty]
    private string _sampleRate = "---";

    [ObservableProperty]
    private string _bitDepth = "16-bit";

    [ObservableProperty]
    private string _channels = "---";

    [ObservableProperty]
    private string _microphoneInterface = "---";

    [ObservableProperty]
    private string _statusMessage = "";

    [ObservableProperty]
    private bool _hasRecording;

    [ObservableProperty]
    private double _recordingDuration;

    [ObservableProperty]
    private int _maxRecordingDuration = 60;

    [ObservableProperty]
    private double _peakLevel;

    [ObservableProperty]
    private bool _microphoneWorking;

    [ObservableProperty]
    private double _noiseFloorDb;

    [ObservableProperty]
    private double _signalToNoiseRatio;

    [ObservableProperty]
    private MicrophoneMuteState _muteState = MicrophoneMuteState.Unmuted;

    [ObservableProperty]
    private bool _isMicBlockedOrMuted;

    [ObservableProperty]
    private bool _canTryUnmute;

    [ObservableProperty]
    private string _muteWarningTitle = "";

    [ObservableProperty]
    private string _muteWarningMessage = "";

    [ObservableProperty]
    private bool _isVirtualDevice;

    [ObservableProperty]
    private string _virtualDeviceWarning = "";

    public MicrophoneTestViewModel() : this(null, null) { }

    public MicrophoneTestViewModel(IMicrophoneTestService? microphoneService, ILocalizationService? localization = null)
    {
        _microphoneService = microphoneService;
        _localization = localization;

        MicrophoneName = L("microphone.loading");
        StatusMessage = L("microphone.startPrompt");

        if (_microphoneService != null)
        {
            _microphoneService.InputLevelChanged += OnInputLevelChanged;
            _microphoneService.StatusChanged += OnStatusChanged;
        }

        _ = LoadMicrophoneInfoAsync();
    }

    private static void CancelSafe(CancellationTokenSource? cts)
    {
        if (cts == null) return;
        try { cts.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    private void OnInputLevelChanged(object? sender, double level)
    {
        if (_disposed) return;

        void Apply()
        {
            if (_disposed) return;
            InputLevel = level;
            if (level > PeakLevel) PeakLevel = level;
        }

        var dispatcher = System.Windows.Application.Current?.Dispatcher;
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

    private void OnStatusChanged(object? sender, MicrophoneStatusSnapshot snapshot)
    {
        if (_disposed || snapshot == null) return;

        void Apply()
        {
            if (_disposed) return;
            ApplyMuteStatus(snapshot);
        }

        var dispatcher = System.Windows.Application.Current?.Dispatcher;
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

    private MicrophoneStatusSnapshot? _lastStatus;

    private void ApplyMuteStatus(MicrophoneStatusSnapshot? status)
    {
        _lastStatus = status;
        TestResultsStore.Instance.UpdateContext(ctx => ctx.MicrophoneStatus = status);
        if (status == null)
        {
            MuteState = MicrophoneMuteState.Unmuted;
            IsMicBlockedOrMuted = false;
            CanTryUnmute = false;
            MuteWarningTitle = "";
            MuteWarningMessage = "";
            return;
        }

        MuteState = status.MuteState;
        switch (status.MuteState)
        {
            case MicrophoneMuteState.EndpointMuted:
                IsMicBlockedOrMuted = true;
                CanTryUnmute = true;
                MuteWarningTitle = L("microphone.mute.endpointTitle");
                MuteWarningMessage = L("microphone.mute.endpointMessage");
                break;
            case MicrophoneMuteState.VolumeZero:
                IsMicBlockedOrMuted = true;
                CanTryUnmute = true;
                MuteWarningTitle = L("microphone.mute.volumeZeroTitle");
                MuteWarningMessage = L("microphone.mute.volumeZeroMessage");
                break;
            case MicrophoneMuteState.PrivacyBlocked:
                IsMicBlockedOrMuted = true;
                CanTryUnmute = false;
                MuteWarningTitle = L("microphone.mute.privacyTitle");
                MuteWarningMessage = L("microphone.mute.privacyMessage");
                break;
            case MicrophoneMuteState.DeviceDisabled:
                IsMicBlockedOrMuted = true;
                CanTryUnmute = false;
                MuteWarningTitle = L("microphone.mute.disabledTitle");
                MuteWarningMessage = L("microphone.mute.disabledMessage");
                break;
            case MicrophoneMuteState.Unavailable:
                IsMicBlockedOrMuted = true;
                CanTryUnmute = false;
                MuteWarningTitle = L("microphone.mute.unavailableTitle");
                MuteWarningMessage = L("microphone.mute.unavailableMessage");
                break;
            case MicrophoneMuteState.SuspectedHardwareMute:
                IsMicBlockedOrMuted = true;
                CanTryUnmute = false;
                MuteWarningTitle = L("microphone.mute.suspectedHwTitle");
                MuteWarningMessage = L("microphone.mute.suspectedHwMessage");
                break;
            default:
                IsMicBlockedOrMuted = false;
                CanTryUnmute = false;
                MuteWarningTitle = "";
                MuteWarningMessage = "";
                break;
        }
    }

    private async Task LoadMicrophoneInfoAsync()
    {
        if (_microphoneService == null)
        {
            MicrophoneName = string.Format(L("common.serviceUnavailable"), "Microphone");
            SampleRate = "---";
            Channels = "---";
            MicrophoneInterface = "---";
            return;
        }

        try
        {
            var info = await _microphoneService.GetMicrophoneInfoAsync();
            if (_disposed || info == null) return;
            bool micUnavailable = !info.IsDefault || info.SampleRate <= 0 ||
                string.Equals(info.DeviceName, "None", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(info.DeviceName, "Unknown", StringComparison.OrdinalIgnoreCase);
            if (micUnavailable)
            {
                var missing = MissingDriverLookup?.Invoke() ?? (_microphoneService as MicrophoneTestService)?.LastMissingDriver;
                if (missing != null)
                {
                    MicrophoneName = $"{missing.DeviceName} ({L("common.noDriver")})";
                    MicrophoneInterface = L("common.noDriver");
                    StatusMessage = $"⚠ {string.Format(L("microphone.noDriverWarning"), missing.DeviceName, missing.ErrorCode)}";
                }
                else
                {
                    MicrophoneName = L("microphone.noMicOrDriver");
                    MicrophoneInterface = L("common.noDriver");
                    StatusMessage = $"⚠ {L("microphone.noMicOrDriver")}";
                }
                SampleRate = "---";
                Channels = "---";
                var unavailStatus = info.Status ?? await _microphoneService.GetMicrophoneStatusAsync();
                if (!_disposed && unavailStatus != null)
                    ApplyMuteStatus(unavailStatus);
                return;
            }
            MicrophoneName = info.DeviceName;
            SampleRate = FormatSampleRate(info.SampleRate);
            Channels = info.Channels == 1 ? "Mono" : info.Channels == 2 ? "Stereo" : $"{info.Channels} channels";
            MicrophoneInterface = DetectMicrophoneInterface(info.DeviceName);
            IsVirtualDevice = (_microphoneService as MicrophoneTestService)?.IsVirtualDevice == true ||
                              MicrophoneTestService.IsVirtualAudioDevice(info.DeviceName);
            VirtualDeviceWarning = IsVirtualDevice
                ? LOr("audio.virtualDeviceWarning", "Virtual audio device active — test may not reflect built-in hardware")
                : "";
            if (IsVirtualDevice)
                StatusMessage = $"⚠ {VirtualDeviceWarning}";

            var status = info.Status ?? await _microphoneService.GetMicrophoneStatusAsync();
            if (!_disposed && status != null)
                ApplyMuteStatus(status);
        }
        catch (Exception ex)
        {
            MicrophoneName = $"Error: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task RefreshStatusAsync()
    {
        if (_disposed || _microphoneService == null) return;
        try
        {
            var info = await _microphoneService.GetMicrophoneInfoAsync();
            if (_disposed || info == null) return;
            bool micUnavailable = !info.IsDefault || info.SampleRate <= 0 ||
                string.Equals(info.DeviceName, "None", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(info.DeviceName, "Unknown", StringComparison.OrdinalIgnoreCase);
            if (micUnavailable)
            {
                var missing = MissingDriverLookup?.Invoke() ?? (_microphoneService as MicrophoneTestService)?.LastMissingDriver;
                if (missing != null)
                {
                    MicrophoneName = $"{missing.DeviceName} ({L("common.noDriver")})";
                    MicrophoneInterface = L("common.noDriver");
                    StatusMessage = $"⚠ {string.Format(L("microphone.noDriverWarning"), missing.DeviceName, missing.ErrorCode)}";
                }
                else
                {
                    MicrophoneName = L("microphone.noMicOrDriver");
                    MicrophoneInterface = L("common.noDriver");
                    StatusMessage = $"⚠ {L("microphone.noMicOrDriver")}";
                }
                SampleRate = "---";
                Channels = "---";
                var unavailStatus = await _microphoneService.GetMicrophoneStatusAsync() ?? info.Status;
                if (!_disposed && unavailStatus != null)
                    ApplyMuteStatus(unavailStatus);
                return;
            }
            MicrophoneName = info.DeviceName;
            SampleRate = FormatSampleRate(info.SampleRate);
            Channels = info.Channels == 1 ? "Mono" : info.Channels == 2 ? "Stereo" : $"{info.Channels} channels";
            MicrophoneInterface = DetectMicrophoneInterface(info.DeviceName);
            IsVirtualDevice = (_microphoneService as MicrophoneTestService)?.IsVirtualDevice == true ||
                              MicrophoneTestService.IsVirtualAudioDevice(info.DeviceName);
            VirtualDeviceWarning = IsVirtualDevice
                ? LOr("audio.virtualDeviceWarning", "Virtual audio device active — test may not reflect built-in hardware")
                : "";
            if (IsVirtualDevice)
                StatusMessage = $"⚠ {VirtualDeviceWarning}";

            var status = await _microphoneService.GetMicrophoneStatusAsync() ?? info.Status;
            if (!_disposed)
                ApplyMuteStatus(status);
        }
        catch (Exception ex)
        {
            Serilog.Log.Debug(ex, "[Microphone] Refresh status failed");
        }
    }

    [RelayCommand]
    private async Task TryUnmuteAsync()
    {
        if (_disposed || _microphoneService == null) return;
        try
        {
            bool unmuted = _microphoneService.TryUnmuteEndpoint();
            if (unmuted)
            {
                var status = await _microphoneService.GetMicrophoneStatusAsync();
                if (!_disposed)
                {
                    ApplyMuteStatus(status);
                    if (!IsMicBlockedOrMuted)
                        StatusMessage = L("microphone.mute.unmutedOk");
                }
            }
            else
            {
                IsMicBlockedOrMuted = true;
                CanTryUnmute = true;
                MuteWarningTitle = L("microphone.mute.endpointTitle");
                MuteWarningMessage = L("microphone.mute.unmuteFailedHw");
                StatusMessage = L("microphone.mute.unmuteFailedHw");
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Debug(ex, "[Microphone] TryUnmute failed");
            MuteWarningMessage = L("microphone.mute.unmuteFailedHw");
        }
    }

    private static string FormatSampleRate(int sampleRate)
    {
        return sampleRate switch
        {
            >= 96000 => $"{sampleRate / 1000.0:F1} kHz (Hi-Res)",
            >= 48000 => $"{sampleRate / 1000.0:F1} kHz (Studio)",
            >= 44100 => $"{sampleRate / 1000.0:F1} kHz (CD)",
            _ => $"{sampleRate / 1000.0:F1} kHz"
        };
    }

    private static string DetectMicrophoneInterface(string name)
    {
        var upperName = name.ToUpperInvariant();
        if (upperName.Contains("USB")) return "USB";
        if (upperName.Contains("BLUETOOTH") || upperName.Contains("BT")) return "Bluetooth";
        if (upperName.Contains("REALTEK") || upperName.Contains("INTEGRATED") || upperName.Contains("ARRAY")) return "Integrated";
        if (upperName.Contains("HDMI")) return "HDMI";
        return "Analog";
    }

    [RelayCommand]
    private Task StartRecordingAsync() => StartRecordingInternalAsync(MaxRecordingDuration);

    private async Task StartRecordingInternalAsync(int durationSeconds)
    {
        if (_disposed || IsRecording) return;

        if (_microphoneService == null)
        {
            StatusMessage = string.Format(L("common.serviceUnavailable"), "Microphone");
            return;
        }

        _aborted = false;
        var cts = new CancellationTokenSource();
        var oldCts = Interlocked.Exchange(ref _cts, cts);
        CancelSafe(oldCts);

        // Refresh status right before recording starts
        try
        {
            var preStatus = await _microphoneService.GetMicrophoneStatusAsync(cts.Token);
            if (!_disposed && preStatus != null)
                ApplyMuteStatus(preStatus);
        }
        catch { /* Non-fatal pre-check */ }

        IsRecording = true;
        HasRecording = false;
        RecordingDuration = 0;
        PeakLevel = 0;
        StatusMessage = IsMicBlockedOrMuted
            ? $"⚠ {MuteWarningTitle}"
            : L("microphone.recording");
        _recordingStartTime = DateTime.Now;

        // Start duration timer
        _ = UpdateRecordingDurationAsync(durationSeconds, cts.Token);

        var failed = false;
        try
        {
            await _microphoneService.StartRecordingAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            // Stopped by user, timer, or navigation
        }
        catch (Exception ex)
        {
            failed = true;
            Serilog.Log.Warning(ex, "[Microphone] Recording failed");
            var privacyBlocked = _lastStatus?.IsPrivacyBlocked == true || WindowsPrivacyProbe.IsMicrophonePrivacyBlocked();
            var missing = MissingDriverLookup?.Invoke() ?? (_microphoneService as MicrophoneTestService)?.LastMissingDriver;
            var errStatus = _lastStatus ?? new MicrophoneStatusSnapshot(
                privacyBlocked ? MicrophoneMuteState.PrivacyBlocked : MicrophoneMuteState.Unavailable,
                IsEndpointMuted: false,
                VolumeScalar: -1f,
                IsPrivacyBlocked: privacyBlocked,
                HasHardwareMuteSupport: false,
                IsHardwareMuteReadable: privacyBlocked,
                DeviceName: MicrophoneName,
                DiagnosticNote: ex.Message);
            if (privacyBlocked)
                ApplyMuteStatus(errStatus);
            var micVer = PerTestCrossVerifier.VerifyMicrophone(errStatus, missing, _microphoneService.LastRecordingWasDigitalSilence);
            if (privacyBlocked)
            {
                StatusMessage = $"⚠ {L("microphone.mute.privacyTitle")}";
                TestResultsStore.Instance.UpdateResult(TestNames.Microphone, TestStatus.Warning, L("microphone.mute.privacyTitle"), TestSource.Manual, micVer);
            }
            else
            {
                StatusMessage = $"{L("common.error")}: {ex.Message}";
                TestResultsStore.Instance.UpdateResult(TestNames.Microphone, TestStatus.Failed, ex.Message, TestSource.Manual, micVer);
            }
        }
        finally
        {
            var cleared = Interlocked.CompareExchange(ref _cts, null, cts) == cts;
            cts.Dispose();
            if (cleared)
            {
                IsRecording = false;
                InputLevel = 0;
            }

            var cancelledOrDisposed = _aborted || _disposed || failed;
            if (!cancelledOrDisposed)
            {
                HasRecording = RecordingDuration > 0.5;

                // Skip 2s ambient noise floor measurement when endpoint is muted or recording was pure silence
                if (HasRecording && PeakLevel > 0.0001 && !IsMicBlockedOrMuted &&
                    !_microphoneService.LastRecordingWasDigitalSilence &&
                    _microphoneService is MicrophoneTestService micService)
                {
                    try
                    {
                        var (noiseRms, noiseFloorDb) = await micService.MeasureNoiseFloorAsync();
                        if (!_disposed)
                        {
                            NoiseFloorDb = noiseFloorDb;
                            SignalToNoiseRatio = micService.CalculateSNR(micService.LastRecordedData, noiseRms);
                        }
                    }
                    catch (Exception ex) { Serilog.Log.Debug(ex, "[Microphone] Noise floor measurement failed"); }
                }

                MicrophoneWorking = !_microphoneService.LastRecordingWasDigitalSilence &&
                                    (PeakLevel > 0.05 || (PeakLevel > 0.01 && SignalToNoiseRatio >= 15.0));

                // Re-probe mute status if no sound was picked up or recording failed to produce usable audio
                if (!HasRecording || !MicrophoneWorking)
                {
                    try
                    {
                        var postStatus = await _microphoneService.GetMicrophoneStatusAsync();
                        if (!_disposed && postStatus != null)
                            ApplyMuteStatus(postStatus);
                    }
                    catch { /* Non-fatal post-check */ }

                    if (!_disposed && HasRecording && MuteState == MicrophoneMuteState.Unmuted && _microphoneService.LastRecordingWasDigitalSilence)
                    {
                        ApplyMuteStatus(new MicrophoneStatusSnapshot(
                            MicrophoneMuteState.SuspectedHardwareMute,
                            IsEndpointMuted: false,
                            VolumeScalar: -1f,
                            IsPrivacyBlocked: false,
                            HasHardwareMuteSupport: false,
                            IsHardwareMuteReadable: false,
                            DeviceName: MicrophoneName));
                    }
                }

                if (!_disposed)
                {
                    var missing = MissingDriverLookup?.Invoke() ?? (_microphoneService as MicrophoneTestService)?.LastMissingDriver;
                    var micVer = _lastStatus != null
                        ? PerTestCrossVerifier.VerifyMicrophone(_lastStatus, missing, _microphoneService.LastRecordingWasDigitalSilence)
                        : null;
                    if (!HasRecording)
                    {
                        if (_lastStatus?.IsPrivacyBlocked == true || MuteState == MicrophoneMuteState.PrivacyBlocked)
                        {
                            StatusMessage = $"⚠ {MuteWarningTitle}";
                            TestResultsStore.Instance.UpdateResult(TestNames.Microphone, TestStatus.Warning, MuteWarningTitle, TestSource.Manual, micVer);
                        }
                        else if (MuteState is MicrophoneMuteState.Unavailable or MicrophoneMuteState.DeviceDisabled || missing != null)
                        {
                            var shortStatus = missing != null ? TestStatus.Warning : TestStatus.Failed;
                            var shortDetail = missing != null
                                ? $"{missing.DeviceName} (Code {missing.ErrorCode})"
                                : (_lastStatus?.DiagnosticNote ?? L("microphone.noMicOrDriver"));
                            StatusMessage = $"⚠ {shortDetail}";
                            TestResultsStore.Instance.UpdateResult(TestNames.Microphone, shortStatus, shortDetail, TestSource.Manual, micVer);
                        }
                        else if (IsMicBlockedOrMuted)
                        {
                            StatusMessage = $"⚠ {MuteWarningTitle}";
                            TestResultsStore.Instance.UpdateResult(TestNames.Microphone, TestStatus.Warning, MuteWarningTitle, TestSource.Manual, micVer);
                        }
                        else
                        {
                            StatusMessage = L("microphone.tooShort");
                            TestResultsStore.Instance.UpdateResult(TestNames.Microphone, TestStatus.Warning, L("microphone.tooShort"), TestSource.Manual, micVer);
                        }
                    }
                    else if (MicrophoneWorking)
                    {
                        if (IsVirtualDevice)
                        {
                            StatusMessage = $"⚠ {VirtualDeviceWarning}";
                            var details = $"{VirtualDeviceWarning} | Peak: {PeakLevel:P0} | {RecordingDuration:F1}s";
                            TestResultsStore.Instance.UpdateResult(TestNames.Microphone, TestStatus.Warning, details, TestSource.Manual, micVer);
                        }
                        else
                        {
                            StatusMessage = L("microphone.recordingComplete");
                            var details = $"Peak: {PeakLevel:P0} | {RecordingDuration:F1}s" +
                                          (SignalToNoiseRatio > 0 ? $" | SNR: {SignalToNoiseRatio:F0}dB" : "");
                            TestResultsStore.Instance.UpdateResult(TestNames.Microphone, TestStatus.Passed, details, TestSource.Manual, micVer);
                        }
                    }
                    else if (IsMicBlockedOrMuted)
                    {
                        // Do NOT mark Failed when muted by OS/privacy/suspected hardware kill switch
                        StatusMessage = $"⚠ {MuteWarningTitle}";
                        TestResultsStore.Instance.UpdateResult(TestNames.Microphone, TestStatus.Warning, MuteWarningTitle, TestSource.Manual, micVer);
                    }
                    else
                    {
                        // Quiet-room capture reports Warning (consistent with v5.0.2)
                        StatusMessage = $"⚠ {L("microphone.noSound")}";
                        TestResultsStore.Instance.UpdateResult(TestNames.Microphone, TestStatus.Warning, L("microphone.noSoundDetected"), TestSource.Manual, micVer);
                    }
                }
            }
        }
    }

    private async Task UpdateRecordingDurationAsync(int maxDurationSeconds, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested && IsRecording && !_disposed)
            {
                RecordingDuration = (DateTime.Now - _recordingStartTime).TotalSeconds;

                if (RecordingDuration >= maxDurationSeconds)
                {
                    StopRecording();
                    break;
                }

                await Task.Delay(100, ct);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected when recording stops or cancels
        }
    }

    [RelayCommand]
    private void StopRecording()
    {
        CancelSafe(Volatile.Read(ref _cts));
        _microphoneService?.StopRecording();
    }

    public void Deactivate()
    {
        _aborted = true;
        CancelSafe(Volatile.Read(ref _cts));
        _microphoneService?.StopRecording();
    }

    [RelayCommand]
    private async Task PlayRecordingAsync()
    {
        if (_disposed || _aborted || !HasRecording || IsPlaying) return;

        IsPlaying = true;
        StatusMessage = L("microphone.playing");

        var succeeded = false;
        try
        {
            if (_microphoneService == null)
            {
                StatusMessage = L("common.noRecording");
                return;
            }

            await _microphoneService.PlayRecordingAsync();
            succeeded = !_disposed && !_aborted;
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "[Microphone] Playback failed");
            StatusMessage = $"{L("common.error")}: {ex.Message}";
        }
        finally
        {
            IsPlaying = false;
            if (succeeded)
                StatusMessage = L("microphone.playbackComplete");
        }
    }

    [RelayCommand]
    private void ClearRecording()
    {
        HasRecording = false;
        RecordingDuration = 0;
        PeakLevel = 0;
        MicrophoneWorking = false;
        StatusMessage = L("microphone.startPrompt");
    }

    [RelayCommand]
    private async Task QuickTestAsync()
    {
        // Quick 3-second test without mutating MaxRecordingDuration
        await StartRecordingInternalAsync(3);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _aborted = true;
        var cts = Interlocked.Exchange(ref _cts, null);
        cts?.Cancel();
        cts?.Dispose();
        if (_microphoneService != null)
        {
            _microphoneService.InputLevelChanged -= OnInputLevelChanged;
            _microphoneService.StatusChanged -= OnStatusChanged;
            // Stop capture only — DI owns the Singleton IMicrophoneTestService lifetime
            _microphoneService.StopRecording();
        }
        GC.SuppressFinalize(this);
    }
}
