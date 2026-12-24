using System.Globalization;
using Microsoft.Win32;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace LaptopTesterPro.Core.Services;

public class MicrophoneTestService : IMicrophoneTestService, IDisposable
{
    private const int DefaultSampleRate = 44100;
    private const int MinDigitalSilenceSamplesForLiveWarning = 66150; // ~1.5s @ 44.1 kHz
    private const int MinDigitalSilenceSamplesForStop = 22050;        // ~0.5s @ 44.1 kHz
    private const int QuantizationNoiseFloorAbs = 16;                 // ~ -66 dBFS

    private WaveInEvent? _waveIn;
    private WaveFileWriter? _writer;
    private WaveOutEvent? _waveOut;
    private MMDeviceEnumerator? _monitoredEnumerator;
    private MMDevice? _monitoredDevice;
    private CancellationTokenSource? _cts;
    private CancellationTokenSource? _playbackCts;
    private string? _recordingPath;
    private readonly List<byte> _recordingBuffer = new();
    private readonly object _bufferLock = new();
    private readonly object _stateLock = new();
    private volatile bool _isRecording;
    private volatile bool _disposed;
    private volatile bool _lastRecordingWasDigitalSilence;
    private long _totalSamplesRecorded;
    private long _consecutiveZeroSamples;
    private int _maxRawSampleAbs;
    private int _nonTransientActiveChunks;
    private int _recordingChannels = 1;
    private int _recordingSampleRate = DefaultSampleRate;
    private bool _suspectedHwMuteNotified;
    private byte[]? _recordedData;
    public byte[]? LastRecordedData => _recordedData;
    public MissingDriverDevice? LastMissingDriver { get; private set; }
    public bool LastRecordingWasDigitalSilence => _lastRecordingWasDigitalSilence;
    public bool IsVirtualDevice { get; private set; }

    public event EventHandler<double>? InputLevelChanged;
    public event EventHandler<MicrophoneStatusSnapshot>? StatusChanged;

    internal static MicrophoneMuteState ClassifyMicrophoneState(
        bool deviceFound,
        bool deviceDisabled,
        bool isPrivacyBlocked,
        bool isEndpointMuted,
        float volumeScalar,
        bool recordedDigitalSilence = false)
    {
        if (!deviceFound && deviceDisabled) return MicrophoneMuteState.DeviceDisabled;
        if (!deviceFound) return MicrophoneMuteState.Unavailable;
        if (isPrivacyBlocked) return MicrophoneMuteState.PrivacyBlocked;
        if (isEndpointMuted) return MicrophoneMuteState.EndpointMuted;
        if (volumeScalar >= 0f && volumeScalar <= 0.01f) return MicrophoneMuteState.VolumeZero;
        if (recordedDigitalSilence) return MicrophoneMuteState.SuspectedHardwareMute;
        return MicrophoneMuteState.Unmuted;
    }

    internal static bool IsPrivacyValueDenied(
        string? hkcuRoot,
        string? hkcuNonPackaged,
        string? hklmRoot,
        string? hklmNonPackaged,
        int? policyLetAppsAccessMic)
    {
        if (policyLetAppsAccessMic == 2)
            return true;

        return IsDeny(hkcuRoot) || IsDeny(hkcuNonPackaged) || IsDeny(hklmRoot) || IsDeny(hklmNonPackaged);

        static bool IsDeny(string? value) =>
            !string.IsNullOrWhiteSpace(value) &&
            string.Equals(value.Trim(), "Deny", StringComparison.OrdinalIgnoreCase);
    }

    private static readonly string[] VirtualAudioKeywords =
    {
        "NVIDIA Broadcast",
        "Stereo Mix",
        "VB-Audio",
        "VB-Cable",
        "CABLE Output",
        "CABLE Input",
        "Steam Streaming",
        "Voicemeeter",
        "Virtual Audio",
        "Virtual Cable",
        "BlackHole",
        "Nahimic",
        "Sonic Studio Virtual",
        "SteelSeries Sonar"
    };

    public static bool IsVirtualAudioDevice(string? deviceName)
    {
        if (string.IsNullOrWhiteSpace(deviceName))
            return false;

        foreach (var keyword in VirtualAudioKeywords)
        {
            if (deviceName.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    internal static bool IsAllZeroDigitalSilence(byte[]? pcm16Buffer, int bytesRecorded, int minSamples = 4410)
    {
        if (pcm16Buffer == null || bytesRecorded <= 0 || bytesRecorded > pcm16Buffer.Length)
            return false;

        int sampleCount = bytesRecorded / 2;
        if (sampleCount < minSamples)
            return false;

        for (int i = 0; i + 1 < bytesRecorded; i += 2)
        {
            short sample = (short)(pcm16Buffer[i] | (pcm16Buffer[i + 1] << 8));
            if (sample != 0)
                return false;
        }
        return true;
    }

    /// <summary>
    /// Detects true digital silence while ignoring brief (&lt; 5 ms) transient click pops
    /// anywhere in the buffer and quantization noise &lt;= 16 (~ -66 dBFS).
    /// Requires sustained signal (&gt;= 2 active 50 ms windows OR a single active window
    /// spanning &gt;= 5 ms of frames above the noise floor) to classify as real audio.
    /// </summary>
    internal static bool IsSustainedDigitalSilenceOrTransientClick(
        byte[]? pcm16Buffer,
        int bytesRecorded,
        int sampleRate = DefaultSampleRate,
        int minSamples = MinDigitalSilenceSamplesForStop,
        int channels = 1)
    {
        if (pcm16Buffer == null || bytesRecorded <= 0 || bytesRecorded > pcm16Buffer.Length)
            return false;

        int ch = Math.Max(1, channels);
        int bytesPerFrame = 2 * ch;
        int totalFrames = bytesRecorded / bytesPerFrame;
        if (totalFrames < minSamples)
            return false;

        if (IsAllZeroDigitalSilence(pcm16Buffer, totalFrames * bytesPerFrame, minSamples * ch))
            return true;

        int effectiveSampleRate = Math.Max(1000, sampleRate);
        int windowFrames = Math.Max(1, effectiveSampleRate / 20);          // 50 ms window
        int minSustainedFrames = Math.Max(16, effectiveSampleRate / 200);  // 5 ms sustained span
        int windowCount = (totalFrames + windowFrames - 1) / windowFrames;

        int activeWindows = 0;
        int sustainedWindows = 0;

        for (int w = 0; w < windowCount; w++)
        {
            int startFrame = w * windowFrames;
            int endFrame = Math.Min(totalFrames, startFrame + windowFrames);
            int frameCount = endFrame - startFrame;
            if (frameCount <= 0) continue;

            double sumSq = 0;
            int activeFramesInWindow = 0;

            for (int f = startFrame; f < endFrame; f++)
            {
                bool frameActive = false;
                int frameByteBase = f * bytesPerFrame;
                for (int c = 0; c < ch; c++)
                {
                    int byteIdx = frameByteBase + c * 2;
                    short sample = (short)(pcm16Buffer[byteIdx] | (pcm16Buffer[byteIdx + 1] << 8));
                    int abs = sample == short.MinValue ? 32768 : Math.Abs((int)sample);
                    if (abs > QuantizationNoiseFloorAbs)
                    {
                        frameActive = true;
                        sumSq += (double)sample * sample;
                    }
                }
                if (frameActive)
                    activeFramesInWindow++;
            }

            double rmsNorm = Math.Sqrt(sumSq / ((double)frameCount * ch)) / 32768.0;
            if (rmsNorm >= 0.0005 && activeFramesInWindow >= 16)
            {
                activeWindows++;
                if (activeFramesInWindow >= minSustainedFrames)
                    sustainedWindows++;
            }
        }

        return activeWindows < 2 && sustainedWindows == 0;
    }

    private static bool CheckWindowsMicrophonePrivacyBlocked()
    {
        if (!OperatingSystem.IsWindows())
            return false;

        try
        {
            const string consentRoot = @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";
            const string consentNonPackaged = consentRoot + @"\NonPackaged";
            const string policyPath = @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy";

            string? hkcuRoot = ReadRegistryString(Registry.CurrentUser, consentRoot, "Value");
            string? hkcuNonPackaged = ReadRegistryString(Registry.CurrentUser, consentNonPackaged, "Value");
            string? hklmRoot = ReadRegistryString(Registry.LocalMachine, consentRoot, "Value");
            string? hklmNonPackaged = ReadRegistryString(Registry.LocalMachine, consentNonPackaged, "Value");
            int? policyValue = ReadRegistryInt(Registry.LocalMachine, policyPath, "LetAppsAccessMicrophone");

            return IsPrivacyValueDenied(hkcuRoot, hkcuNonPackaged, hklmRoot, hklmNonPackaged, policyValue);
        }
        catch
        {
            return false;
        }
    }

    private static string? ReadRegistryString(RegistryKey root, string subKey, string valueName)
    {
        try
        {
            using var key = root.OpenSubKey(subKey);
            return key?.GetValue(valueName)?.ToString();
        }
        catch
        {
            return null;
        }
    }

    private static int? ReadRegistryInt(RegistryKey root, string subKey, string valueName)
    {
        try
        {
            using var key = root.OpenSubKey(subKey);
            var raw = key?.GetValue(valueName);
            return raw is int i ? i : (raw != null && int.TryParse(raw.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : null);
        }
        catch
        {
            return null;
        }
    }

    private void AttachVolumeMonitor(MMDevice? device, MMDeviceEnumerator? enumerator)
    {
        if (!OperatingSystem.IsWindows() || _disposed)
        {
            try { device?.Dispose(); } catch { }
            try { enumerator?.Dispose(); } catch { }
            return;
        }

        lock (_stateLock)
        {
            if (_disposed)
            {
                try { device?.Dispose(); } catch { }
                try { enumerator?.Dispose(); } catch { }
                return;
            }

            string? newId = null;
            string? oldId = null;
            try { newId = device?.ID; } catch { }
            try { oldId = _monitoredDevice?.ID; } catch { }

            if (!string.IsNullOrEmpty(newId) && string.Equals(newId, oldId, StringComparison.OrdinalIgnoreCase))
            {
                try { device?.Dispose(); } catch { }
                try { enumerator?.Dispose(); } catch { }
                return;
            }

            DetachVolumeMonitorLocked();

            if (device == null)
            {
                try { enumerator?.Dispose(); } catch { }
                return;
            }

            try
            {
                device.AudioEndpointVolume.OnVolumeNotification += OnEndpointVolumeNotification;
                _monitoredDevice = device;
                _monitoredEnumerator = enumerator;
            }
            catch
            {
                try { device.Dispose(); } catch { }
                try { enumerator?.Dispose(); } catch { }
            }
        }
    }

    private void DetachVolumeMonitorLocked()
    {
        var dev = _monitoredDevice;
        var en = _monitoredEnumerator;
        _monitoredDevice = null;
        _monitoredEnumerator = null;

        if (dev != null)
        {
            try { dev.AudioEndpointVolume.OnVolumeNotification -= OnEndpointVolumeNotification; } catch { }
            try { dev.Dispose(); } catch { }
        }
        if (en != null)
        {
            try { en.Dispose(); } catch { }
        }
    }

    private void OnEndpointVolumeNotification(AudioVolumeNotificationData data)
    {
        if (_disposed) return;
        try
        {
            var privacyBlocked = CheckWindowsMicrophonePrivacyBlocked();
            string? deviceName = null;
            bool hasHwMute = false;
            lock (_stateLock)
            {
                try { deviceName = _monitoredDevice?.FriendlyName; } catch { }
                try
                {
                    if (_monitoredDevice != null)
                        hasHwMute = (_monitoredDevice.AudioEndpointVolume.HardwareSupport & EEndpointHardwareSupport.Mute) != 0;
                }
                catch { }
            }

            var muteState = ClassifyMicrophoneState(
                deviceFound: true,
                deviceDisabled: false,
                isPrivacyBlocked: privacyBlocked,
                isEndpointMuted: data.Muted,
                volumeScalar: data.MasterVolume,
                recordedDigitalSilence: false);

            var osDetected = muteState is MicrophoneMuteState.PrivacyBlocked
                or MicrophoneMuteState.EndpointMuted
                or MicrophoneMuteState.VolumeZero;

            var snapshot = new MicrophoneStatusSnapshot(
                MuteState: muteState,
                IsEndpointMuted: data.Muted,
                VolumeScalar: data.MasterVolume,
                IsPrivacyBlocked: privacyBlocked,
                HasHardwareMuteSupport: hasHwMute,
                IsHardwareMuteReadable: osDetected,
                DeviceName: deviceName,
                DiagnosticNote: osDetected
                    ? $"OS audio state reported: {muteState}"
                    : "Hardware/EC mic mute switches below Windows cannot be verified directly.");

            StatusChanged?.Invoke(this, snapshot);
        }
        catch { /* Non-fatal live monitor notification */ }
    }

    private MicrophoneStatusSnapshot ProbeMicrophoneStatus(bool recordedDigitalSilence = false, bool attachMonitor = false)
    {
        if (!OperatingSystem.IsWindows())
        {
            return new MicrophoneStatusSnapshot(
                MicrophoneMuteState.Unavailable,
                IsEndpointMuted: false,
                VolumeScalar: -1f,
                IsPrivacyBlocked: false,
                HasHardwareMuteSupport: false,
                IsHardwareMuteReadable: false,
                DiagnosticNote: "Non-Windows platform");
        }

        bool isPrivacyBlocked = CheckWindowsMicrophonePrivacyBlocked();
        bool deviceFound = false;
        bool deviceDisabled = false;
        bool isEndpointMuted = false;
        float volumeScalar = -1f;
        bool hasHwMuteSupport = false;
        string? deviceName = null;
        MMDeviceEnumerator? keepEnum = null;
        MMDevice? keepDevice = null;

        try
        {
            var enumerator = new MMDeviceEnumerator();
            MMDevice? primary = null;
            try
            {
                primary = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Console);
            }
            catch { }

            if (primary == null)
            {
                try
                {
                    primary = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
                }
                catch { }
            }

            if (primary != null)
            {
                deviceFound = true;
                try { deviceName = primary.FriendlyName; } catch { }
                try
                {
                    var vol = primary.AudioEndpointVolume;
                    isEndpointMuted = vol.Mute;
                    volumeScalar = vol.MasterVolumeLevelScalar;
                    hasHwMuteSupport = (vol.HardwareSupport & EEndpointHardwareSupport.Mute) != 0;
                }
                catch { }

                // Also check Communications endpoint if it exists and is muted while Console appears active
                if (!isEndpointMuted)
                {
                    try
                    {
                        using var comm = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
                        if (comm != null && string.Equals(comm.ID, primary.ID, StringComparison.OrdinalIgnoreCase))
                        {
                            isEndpointMuted = comm.AudioEndpointVolume.Mute;
                        }
                    }
                    catch { }
                }

                if (attachMonitor)
                {
                    keepEnum = enumerator;
                    keepDevice = primary;
                }
                else
                {
                    try { primary.Dispose(); } catch { }
                    try { enumerator.Dispose(); } catch { }
                }
            }
            else
            {
                try
                {
                    var disabled = enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Disabled | DeviceState.Unplugged);
                    if (disabled != null && disabled.Count > 0)
                    {
                        deviceDisabled = true;
                        try { deviceName = disabled[0].FriendlyName; } catch { }
                        foreach (var d in disabled)
                        {
                            try { d.Dispose(); } catch { }
                        }
                    }
                }
                catch { }
                try { enumerator.Dispose(); } catch { }
            }
        }
        catch
        {
            // Core Audio unavailable; fall back to WaveIn device count
            try { deviceFound = WaveIn.DeviceCount > 0; } catch { }
        }

        if (attachMonitor && keepDevice != null && keepEnum != null)
        {
            AttachVolumeMonitor(keepDevice, keepEnum);
        }

        var muteState = ClassifyMicrophoneState(
            deviceFound,
            deviceDisabled,
            isPrivacyBlocked,
            isEndpointMuted,
            volumeScalar,
            recordedDigitalSilence);

        // Windows cannot reliably read firmware/EC-level physical mic mute switches when OS reports Unmuted.
        bool isHwMuteReadable = muteState is MicrophoneMuteState.PrivacyBlocked
            or MicrophoneMuteState.EndpointMuted
            or MicrophoneMuteState.VolumeZero
            or MicrophoneMuteState.DeviceDisabled;

        string diagnosticNote = muteState switch
        {
            MicrophoneMuteState.PrivacyBlocked => "Blocked by Windows microphone privacy policy/settings.",
            MicrophoneMuteState.EndpointMuted => "Capture endpoint is muted in Windows Core Audio.",
            MicrophoneMuteState.VolumeZero => $"Capture volume is near zero ({volumeScalar:P0}).",
            MicrophoneMuteState.DeviceDisabled => "No active capture device; disabled or unplugged microphone endpoint found.",
            MicrophoneMuteState.Unavailable => "No capture endpoint detected by Windows.",
            MicrophoneMuteState.SuspectedHardwareMute => "Recorded stream is 100% digital zero silence — likely hardware/EC mute switch or driver mute.",
            _ => "OS reports unmuted; firmware/EC physical mic mute switches with LEDs cannot be verified directly by Windows."
        };

        return new MicrophoneStatusSnapshot(
            MuteState: muteState,
            IsEndpointMuted: isEndpointMuted,
            VolumeScalar: volumeScalar,
            IsPrivacyBlocked: isPrivacyBlocked,
            HasHardwareMuteSupport: hasHwMuteSupport,
            IsHardwareMuteReadable: isHwMuteReadable,
            DeviceName: deviceName,
            DiagnosticNote: diagnosticNote);
    }

    public Task<MicrophoneStatusSnapshot> GetMicrophoneStatusAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.Run(() => ProbeMicrophoneStatus(recordedDigitalSilence: _lastRecordingWasDigitalSilence, attachMonitor: true), cancellationToken);
    }

    public bool TryUnmuteEndpoint()
    {
        if (!OperatingSystem.IsWindows() || _disposed)
            return false;

        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Console);
            if (device == null)
                return false;

            var vol = device.AudioEndpointVolume;
            vol.Mute = false;
            if (vol.MasterVolumeLevelScalar <= 0.01f)
                vol.MasterVolumeLevelScalar = 0.8f;

            // Wait briefly: firmware/EC-latched mute switches often immediately re-mute the endpoint.
            Thread.Sleep(80);
            bool stillMuted = vol.Mute;
            var updated = ProbeMicrophoneStatus(recordedDigitalSilence: false, attachMonitor: true);
            StatusChanged?.Invoke(this, updated);
            return !stillMuted && updated.MuteState != MicrophoneMuteState.PrivacyBlocked;
        }
        catch
        {
            return false;
        }
    }

    public async Task<MicrophoneInfo> GetMicrophoneInfoAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        LastMissingDriver = null;
        return await Task.Run(() =>
        {
            var status = ProbeMicrophoneStatus(recordedDigitalSilence: false, attachMonitor: true);
            try
            {
                // === Layer 1: Core Audio MMDeviceEnumerator (Console matches WaveInEvent; fallback Communications) ===
                try
                {
                    using var enumerator = new MMDeviceEnumerator();
                    MMDevice? device = null;
                    try { device = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Console); } catch { }
                    if (device == null)
                    {
                        try { device = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications); } catch { }
                    }
                    if (device != null)
                    {
                        using (device)
                        {
                            var name = device.FriendlyName ?? "Default Microphone";
                            var channels = device.AudioClient?.MixFormat?.Channels ?? 1;
                            var sampleRate = device.AudioClient?.MixFormat?.SampleRate ?? DefaultSampleRate;
                            IsVirtualDevice = IsVirtualAudioDevice(name);
                            return new MicrophoneInfo(name, sampleRate, channels, true, status);
                        }
                    }
                }
                catch { /* Core Audio not available, try next layer */ }

                // === Layer 2: NAudio WaveIn (brand-agnostic audio API) ===
                var deviceCount = WaveIn.DeviceCount;
                if (deviceCount > 0)
                {
                    var caps = WaveIn.GetCapabilities(0);
                    
                    // NAudio ProductName is limited to 32 chars, get full name from WMI
                    string fullName = caps.ProductName;
                    try
                    {
                        // Broad query: any PnP audio input device (covers Realtek, Intel, Conexant, etc.)
                        var results = NativeWmiClient.Query(
                            "SELECT Name FROM Win32_PnPEntity WHERE PNPClass = 'AudioEndpoint' OR PNPClass = 'MEDIA' " +
                            "OR Name LIKE '%Microphone%' OR Name LIKE '%Audio%Input%' " +
                            "OR Name LIKE '%Mic Array%' OR Name LIKE '%Recording%'");

                        var shortName = caps.ProductName.TrimEnd();
                        foreach (var device in results)
                        {
                            var name = device.GetValueOrDefault("Name")?.ToString() ?? "";
                            // Check if WMI name starts with NAudio's truncated name
                            if (!string.IsNullOrEmpty(name) && name.StartsWith(shortName.Substring(0, Math.Min(shortName.Length, 28)), StringComparison.OrdinalIgnoreCase))
                            {
                                fullName = name;
                                break;
                            }
                        }

                        // If not found, try Win32_SoundDevice
                        if (fullName == caps.ProductName)
                        {
                            foreach (var device in NativeWmiClient.Query("SELECT Name FROM Win32_SoundDevice"))
                            {
                                var name = device.GetValueOrDefault("Name")?.ToString() ?? "";
                                if (!string.IsNullOrEmpty(name) && name.StartsWith(shortName.Substring(0, Math.Min(shortName.Length, 28)), StringComparison.OrdinalIgnoreCase))
                                {
                                    fullName = name;
                                    break;
                                }
                            }
                        }
                    }
                    catch { /* Keep NAudio name if WMI fails */ }

                    IsVirtualDevice = IsVirtualAudioDevice(fullName);
                    return new MicrophoneInfo(
                        fullName,
                        DefaultSampleRate,
                        caps.Channels,
                        true,
                        status
                    );
                }

                // Fallback: WMI with broader matching for all brands
                foreach (var device in NativeWmiClient.Query("SELECT Name FROM Win32_SoundDevice WHERE Status = 'OK'"))
                {
                    var name = device.GetValueOrDefault("Name")?.ToString() ?? "Unknown";
                    var nameUpper = name.ToUpperInvariant();

                    // Match any audio device that could be a microphone
                    if (nameUpper.Contains("MICROPHONE") ||
                        nameUpper.Contains("RECORDING") ||
                        nameUpper.Contains("MIC ARRAY") ||
                        nameUpper.Contains("AUDIO INPUT") ||
                        nameUpper.Contains("CAPTURE"))
                    {
                        IsVirtualDevice = IsVirtualAudioDevice(name);
                        return new MicrophoneInfo(name, DefaultSampleRate, 1, true, status);
                    }
                }

                // If no explicit mic found but sound devices exist, the first one likely has mic capability
                // (integrated audio codecs like Realtek/Intel combine speaker+mic)
                bool available = deviceCount > 0;
                if (!available)
                {
                    LastMissingDriver = PnpDriverProbe.FindMissingDriver(PnpDeviceCategory.Audio);
                }
                IsVirtualDevice = false;
                return new MicrophoneInfo("Default Microphone", DefaultSampleRate, 1, available, status);
            }
            catch
            {
                LastMissingDriver = PnpDriverProbe.FindMissingDriver(PnpDeviceCategory.Audio);
                IsVirtualDevice = false;
                return new MicrophoneInfo("Unknown", DefaultSampleRate, 1, false, status);
            }
        }, cancellationToken);
    }

    public async Task StartRecordingAsync(CancellationToken ct = default)
    {
        CancellationTokenSource? cts = null;
        CancellationTokenSource? oldCts = null;
        lock (_stateLock)
        {
            if (_disposed || _isRecording) return;
            _isRecording = true;
            oldCts = _cts;
            cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            _cts = cts;
        }
        try { oldCts?.Dispose(); } catch { }

        var token = cts.Token;
        lock (_bufferLock)
        {
            _recordingBuffer.Clear();
            _totalSamplesRecorded = 0;
            _consecutiveZeroSamples = 0;
            _maxRawSampleAbs = 0;
            _nonTransientActiveChunks = 0;
            _suspectedHwMuteNotified = false;
            _lastRecordingWasDigitalSilence = false;
        }
        DeleteTempRecordingFile();

        try
        {
            if (WaveIn.DeviceCount == 0)
            {
                LastMissingDriver = PnpDriverProbe.FindMissingDriver(PnpDeviceCategory.Audio);
                var status = ProbeMicrophoneStatus(recordedDigitalSilence: false);
                StatusChanged?.Invoke(this, status);
                return;
            }

            var path = Path.Combine(Path.GetTempPath(), $"mic_test_{DateTime.Now:yyyyMMddHHmmss}_{Guid.NewGuid():N}.wav");
            _recordingPath = path;

            var waveIn = new WaveInEvent
            {
                WaveFormat = new WaveFormat(DefaultSampleRate, 16, 1),
                BufferMilliseconds = 100
            };

            var writer = new WaveFileWriter(path, waveIn.WaveFormat);
            lock (_bufferLock)
            {
                _writer = writer;
                _recordingChannels = Math.Max(1, waveIn.WaveFormat.Channels);
                _recordingSampleRate = Math.Max(1000, waveIn.WaveFormat.SampleRate);
            }

            waveIn.DataAvailable += (s, e) =>
            {
                double? levelToNotify = null;
                bool notifySuspectedHwMute = false;
                lock (_bufferLock)
                {
                    if (_writer != null && _isRecording && e.BytesRecorded > 0)
                    {
                        _writer.Write(e.Buffer, 0, e.BytesRecorded);
                        for (int i = 0; i < e.BytesRecorded; i++)
                            _recordingBuffer.Add(e.Buffer[i]);

                        // Track exact digital silence & ignore < 5 ms transient clicks and noise <= 16
                        int ch = Math.Max(1, _recordingChannels);
                        int bytesPerFrame = 2 * ch;
                        int frameCount = e.BytesRecorded / bytesPerFrame;
                        int activeFramesInChunk = 0;
                        double sumSq = 0;

                        for (int f = 0; f < frameCount; f++)
                        {
                            bool frameActive = false;
                            int frameByteBase = f * bytesPerFrame;
                            for (int c = 0; c < ch; c++)
                            {
                                int byteIdx = frameByteBase + c * 2;
                                short sample = (short)(e.Buffer[byteIdx] | (e.Buffer[byteIdx + 1] << 8));
                                if (sample != 0)
                                {
                                    int abs = sample == short.MinValue ? 32768 : Math.Abs((int)sample);
                                    if (abs > _maxRawSampleAbs)
                                        _maxRawSampleAbs = abs;
                                    if (abs > QuantizationNoiseFloorAbs)
                                    {
                                        frameActive = true;
                                        sumSq += (double)sample * sample;
                                    }
                                }
                            }
                            if (frameActive)
                                activeFramesInChunk++;
                        }

                        int minSustainedFrames = Math.Max(16, _recordingSampleRate / 200); // 5 ms
                        double chunkRms = frameCount > 0 ? Math.Sqrt(sumSq / ((double)frameCount * ch)) / 32768.0 : 0;
                        bool hasSubstantialAudio = chunkRms >= 0.0005 && activeFramesInChunk >= minSustainedFrames;

                        _totalSamplesRecorded += frameCount;
                        if (!hasSubstantialAudio)
                            _consecutiveZeroSamples += frameCount;
                        else
                        {
                            _consecutiveZeroSamples = 0;
                            _nonTransientActiveChunks++;
                        }

                        if (!_suspectedHwMuteNotified &&
                            _nonTransientActiveChunks == 0 &&
                            _consecutiveZeroSamples >= MinDigitalSilenceSamplesForLiveWarning)
                        {
                            _suspectedHwMuteNotified = true;
                            notifySuspectedHwMute = true;
                        }

                        // Calculate input level
                        levelToNotify = CalculateLevel(e.Buffer, e.BytesRecorded);
                    }
                }
                if (levelToNotify is double level)
                    InputLevelChanged?.Invoke(this, level);
                if (notifySuspectedHwMute)
                {
                    var snapshot = ProbeMicrophoneStatus(recordedDigitalSilence: true);
                    StatusChanged?.Invoke(this, snapshot);
                }
            };

            lock (_stateLock)
            {
                if (_disposed || token.IsCancellationRequested || !_isRecording)
                {
                    waveIn.Dispose();
                    return;
                }
                _waveIn = waveIn;
            }

            waveIn.StartRecording();

            // Wait for cancellation or max duration
            var maxDuration = TimeSpan.FromSeconds(30);
            var startTime = DateTime.Now;

            while (!token.IsCancellationRequested && 
                   DateTime.Now - startTime < maxDuration)
            {
                await Task.Delay(100, token);
            }
        }
        catch (OperationCanceledException) {
            // Intentionally empty - cancellation exits recording loop cleanly
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Recording error: {ex.Message}");
        }
        finally
        {
            StopRecording();
            lock (_stateLock)
            {
                if (ReferenceEquals(_cts, cts))
                    _cts = null;
            }
            try { cts.Dispose(); } catch { }
        }
    }

    public void StopRecording()
    {
        lock (_stateLock)
        {
            _isRecording = false;
            try { _cts?.Cancel(); } catch (ObjectDisposedException) { }
        }

        var waveIn = Interlocked.Exchange(ref _waveIn, null);
        if (waveIn != null)
        {
            try { waveIn.StopRecording(); } catch { }
            try { waveIn.Dispose(); } catch { }
        }

        lock (_bufferLock)
        {
            _writer?.Dispose();
            _writer = null;

            // Save recorded data and finalize digital silence detection (click-transient immune)
            _recordedData = _recordingBuffer.Count > 0 ? _recordingBuffer.ToArray() : null;
            _lastRecordingWasDigitalSilence = _totalSamplesRecorded >= MinDigitalSilenceSamplesForStop &&
                (_maxRawSampleAbs == 0 || IsSustainedDigitalSilenceOrTransientClick(
                    _recordedData,
                    _recordedData?.Length ?? 0,
                    _recordingSampleRate,
                    MinDigitalSilenceSamplesForStop,
                    _recordingChannels));
        }

        InputLevelChanged?.Invoke(this, 0);
    }

    public async Task PlayRecordingAsync(CancellationToken ct = default)
    {
        var path = _recordingPath;
        if (_disposed || string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return;
        }

        StopPlayback();

        CancellationTokenSource? playbackCts = null;
        CancellationTokenSource? oldPlaybackCts = null;
        lock (_stateLock)
        {
            if (_disposed || ct.IsCancellationRequested) return;
            oldPlaybackCts = _playbackCts;
            playbackCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            _playbackCts = playbackCts;
        }
        try { oldPlaybackCts?.Dispose(); } catch { }

        var token = playbackCts.Token;
        WaveOutEvent? waveOut = null;
        try
        {
            using var audioFile = new AudioFileReader(path);
            waveOut = new WaveOutEvent();
            waveOut.Init(audioFile);

            lock (_stateLock)
            {
                if (_disposed || token.IsCancellationRequested || !ReferenceEquals(_playbackCts, playbackCts))
                {
                    waveOut.Dispose();
                    waveOut = null;
                    return;
                }
                _waveOut = waveOut;
            }

            waveOut.Play();

            while (waveOut.PlaybackState == PlaybackState.Playing && !token.IsCancellationRequested)
            {
                await Task.Delay(100, token);
            }
        }
        catch (OperationCanceledException) {
            // Intentionally empty - cancellation stops playback cleanly
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Playback error: {ex.Message}");
        }
        finally
        {
            lock (_stateLock)
            {
                if (ReferenceEquals(_playbackCts, playbackCts))
                    _playbackCts = null;
            }
            if (waveOut != null && ReferenceEquals(Interlocked.CompareExchange(ref _waveOut, null, waveOut), waveOut))
            {
                try { waveOut.Stop(); } catch { }
                try { waveOut.Dispose(); } catch { }
            }
            try { playbackCts.Dispose(); } catch { }
        }
    }

    public byte[]? GetRecordedData()
    {
        return _recordedData;
    }

    public void StopPlayback()
    {
        lock (_stateLock)
        {
            try { _playbackCts?.Cancel(); } catch (ObjectDisposedException) { }
        }

        var waveOut = Interlocked.Exchange(ref _waveOut, null);
        if (waveOut != null)
        {
            try { waveOut.Stop(); } catch { }
            try { waveOut.Dispose(); } catch { }
        }
    }

    internal static double CalculateLevel(byte[] buffer, int bytesRecorded)
    {
        // Calculate RMS level from 16-bit samples
        int sampleCount = bytesRecorded / 2;
        if (sampleCount <= 0 || buffer == null || bytesRecorded > buffer.Length)
            return 0;

        double sum = 0;
        for (int i = 0; i + 1 < bytesRecorded; i += 2)
        {
            short sample = (short)(buffer[i] | (buffer[i + 1] << 8));
            sum += sample * sample;
        }

        double rms = Math.Sqrt(sum / sampleCount);
        return Math.Min(1.0, rms / 32768.0 * 3); // Normalize and amplify
    }

    /// <summary>
    /// Measures ambient noise floor by recording 2 seconds of silence.
    /// Returns RMS noise level (0.0-1.0) and noise floor in dB.
    /// </summary>
    public async Task<(double NoiseRms, double NoiseFloorDb)> MeasureNoiseFloorAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var noiseBuffer = new List<byte>();
        var noiseLock = new object();
        try
        {
            using var waveIn = new WaveInEvent
            {
                WaveFormat = new WaveFormat(44100, 16, 1),
                BufferMilliseconds = 100
            };

            waveIn.DataAvailable += (s, e) =>
            {
                if (e.BytesRecorded <= 0) return;
                lock (noiseLock)
                {
                    for (int i = 0; i < e.BytesRecorded; i++)
                        noiseBuffer.Add(e.Buffer[i]);
                }
            };

            waveIn.StartRecording();
            try
            {
                await Task.Delay(2000, ct); // Record 2 seconds of ambient noise
            }
            finally
            {
                try { waveIn.StopRecording(); } catch { }
            }

            byte[] samples;
            lock (noiseLock)
            {
                samples = noiseBuffer.ToArray();
            }

            if (samples.Length < 4) return (0, -60);

            // Calculate noise RMS
            double sum = 0;
            int sampleCount = samples.Length / 2;
            if (sampleCount <= 0) return (0, -60);
            for (int i = 0; i < samples.Length - 1; i += 2)
            {
                short sample = (short)(samples[i] | (samples[i + 1] << 8));
                sum += sample * sample;
            }
            double noiseRms = Math.Sqrt(sum / sampleCount);
            double noiseDb = noiseRms > 0 ? 20 * Math.Log10(noiseRms / 32768.0) : -96;

            return (noiseRms / 32768.0, Math.Round(noiseDb, 1));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return (0, -60);
        }
    }

    /// <summary>
    /// Calculates SNR (Signal-to-Noise Ratio) from recorded audio data and a noise floor measurement.
    /// Returns SNR in dB. Higher is better (>40dB is good, >60dB is excellent).
    /// </summary>
    public double CalculateSNR(byte[]? recordedData, double noiseRms)
    {
        if (recordedData == null || recordedData.Length < 4 || noiseRms <= 0) return 0;

        // Calculate signal RMS from recorded data
        double sum = 0;
        int sampleCount = recordedData.Length / 2;
        if (sampleCount <= 0) return 0;
        for (int i = 0; i < recordedData.Length - 1; i += 2)
        {
            short sample = (short)(recordedData[i] | (recordedData[i + 1] << 8));
            sum += sample * sample;
        }
        double signalRms = Math.Sqrt(sum / sampleCount) / 32768.0;

        if (signalRms <= noiseRms) return 0;
        return Math.Round(20 * Math.Log10(signalRms / noiseRms), 1);
    }

    private void DeleteTempRecordingFile()
    {
        var path = _recordingPath;
        _recordingPath = null;
        if (!string.IsNullOrEmpty(path) && File.Exists(path))
        {
            try { File.Delete(path); } catch {
                    // Intentionally empty - exception swallowed
                }
        }
    }

    public void Dispose()
    {
        lock (_stateLock)
        {
            if (_disposed) return;
            _disposed = true;
        }

        StopRecording();
        StopPlayback();

        CancellationTokenSource? recCts;
        CancellationTokenSource? playCts;
        lock (_stateLock)
        {
            DetachVolumeMonitorLocked();
            recCts = _cts;
            _cts = null;
            playCts = _playbackCts;
            _playbackCts = null;
        }
        try { recCts?.Dispose(); } catch { }
        try { playCts?.Dispose(); } catch { }

        // Clean up temp file
        DeleteTempRecordingFile();

        GC.SuppressFinalize(this);
    }
}
