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
                return;
            }
            MicrophoneName = info.DeviceName;
            SampleRate = FormatSampleRate(info.SampleRate);
            Channels = info.Channels == 1 ? "Mono" : info.Channels == 2 ? "Stereo" : $"{info.Channels} channels";
            MicrophoneInterface = DetectMicrophoneInterface(info.DeviceName);
        }
        catch (Exception ex)
        {
            MicrophoneName = $"Error: {ex.Message}";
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

        IsRecording = true;
        HasRecording = false;
        RecordingDuration = 0;
        PeakLevel = 0;
        StatusMessage = L("microphone.recording");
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
            StatusMessage = $"{L("common.error")}: {ex.Message}";
            TestResultsStore.Instance.UpdateResult(TestNames.Microphone, TestStatus.Failed, ex.Message);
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
                MicrophoneWorking = PeakLevel > 0.05;

                if (HasRecording && _microphoneService is MicrophoneTestService micService)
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

                if (!_disposed)
                {
                    StatusMessage = HasRecording
                        ? MicrophoneWorking
                            ? L("microphone.recordingComplete")
                            : $"⚠ {L("microphone.noSound")}"
                        : L("microphone.tooShort");

                    if (HasRecording)
                    {
                        var status = MicrophoneWorking ? TestStatus.Passed : TestStatus.Warning;
                        var details = MicrophoneWorking
                            ? $"Peak: {PeakLevel:P0} | {RecordingDuration:F1}s" +
                              (SignalToNoiseRatio > 0 ? $" | SNR: {SignalToNoiseRatio:F0}dB" : "")
                            : L("microphone.noSoundDetected");
                        TestResultsStore.Instance.UpdateResult(TestNames.Microphone, status, details);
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
            // Stop capture only — DI owns the Singleton IMicrophoneTestService lifetime
            _microphoneService.StopRecording();
        }
        GC.SuppressFinalize(this);
    }
}
