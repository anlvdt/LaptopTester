using System.Management;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace LaptopTesterPro.Core.Services;

public class MicrophoneTestService : IMicrophoneTestService, IDisposable
{
    private WaveInEvent? _waveIn;
    private WaveFileWriter? _writer;
    private WaveOutEvent? _waveOut;
    private CancellationTokenSource? _cts;
    private CancellationTokenSource? _playbackCts;
    private string? _recordingPath;
    private readonly List<byte> _recordingBuffer = new();
    private readonly object _bufferLock = new();
    private readonly object _stateLock = new();
    private volatile bool _isRecording;
    private volatile bool _disposed;
    private byte[]? _recordedData;
    public byte[]? LastRecordedData => _recordedData;

    public event EventHandler<double>? InputLevelChanged;

    public async Task<MicrophoneInfo> GetMicrophoneInfoAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await Task.Run(() =>
        {
            try
            {
                // === Layer 1: Core Audio MMDeviceEnumerator (modern Windows audio API) ===
                try
                {
                    using var enumerator = new MMDeviceEnumerator();
                    using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
                    if (device != null)
                    {
                        var name = device.FriendlyName ?? "Default Microphone";
                        var channels = device.AudioClient?.MixFormat?.Channels ?? 1;
                        var sampleRate = device.AudioClient?.MixFormat?.SampleRate ?? 44100;
                        return new MicrophoneInfo(name, sampleRate, channels, true);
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
                        using var searcher = new ManagementObjectSearcher(
                            "SELECT Name FROM Win32_PnPEntity WHERE PNPClass = 'AudioEndpoint' OR PNPClass = 'MEDIA' " +
                            "OR Name LIKE '%Microphone%' OR Name LIKE '%Audio%Input%' " +
                            "OR Name LIKE '%Mic Array%' OR Name LIKE '%Recording%'");
                        using var results = searcher.Get();
                        
                        var shortName = caps.ProductName.TrimEnd();
                        foreach (ManagementObject device in results)
                        {
                            using (device)
                            {
                                var name = device["Name"]?.ToString() ?? "";
                                // Check if WMI name starts with NAudio's truncated name
                                if (!string.IsNullOrEmpty(name) && name.StartsWith(shortName.Substring(0, Math.Min(shortName.Length, 28)), StringComparison.OrdinalIgnoreCase))
                                {
                                    fullName = name;
                                    break;
                                }
                            }
                        }
                        
                        // If not found, try Win32_SoundDevice
                        if (fullName == caps.ProductName)
                        {
                            using var searcher2 = new ManagementObjectSearcher(
                                "SELECT Name FROM Win32_SoundDevice");
                            using var results2 = searcher2.Get();
                            foreach (ManagementObject device in results2)
                            {
                                using (device)
                                {
                                    var name = device["Name"]?.ToString() ?? "";
                                    if (!string.IsNullOrEmpty(name) && name.StartsWith(shortName.Substring(0, Math.Min(shortName.Length, 28)), StringComparison.OrdinalIgnoreCase))
                                    {
                                        fullName = name;
                                        break;
                                    }
                                }
                            }
                        }
                    }
                    catch { /* Keep NAudio name if WMI fails */ }
                    
                    return new MicrophoneInfo(
                        fullName,
                        44100,
                        caps.Channels,
                        true
                    );
                }

                // Fallback: WMI with broader matching for all brands
                using var searcher3 = new ManagementObjectSearcher(
                    "SELECT Name FROM Win32_SoundDevice WHERE Status = 'OK'");
                using var results3 = searcher3.Get();

                foreach (ManagementObject device in results3)
                {
                    using (device)
                    {
                        var name = device["Name"]?.ToString() ?? "Unknown";
                        var nameUpper = name.ToUpperInvariant();
                        
                        // Match any audio device that could be a microphone
                        if (nameUpper.Contains("MICROPHONE") ||
                            nameUpper.Contains("RECORDING") ||
                            nameUpper.Contains("MIC ARRAY") ||
                            nameUpper.Contains("AUDIO INPUT") ||
                            nameUpper.Contains("CAPTURE"))
                        {
                            return new MicrophoneInfo(name, 44100, 1, true);
                        }
                    }
                }

                // If no explicit mic found but sound devices exist, the first one likely has mic capability
                // (integrated audio codecs like Realtek/Intel combine speaker+mic)
                return new MicrophoneInfo("Default Microphone", 44100, 1, deviceCount > 0);
            }
            catch
            {
                return new MicrophoneInfo("Unknown", 44100, 1, false);
            }
        });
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
        }
        DeleteTempRecordingFile();

        try
        {
            var path = Path.Combine(Path.GetTempPath(), $"mic_test_{DateTime.Now:yyyyMMddHHmmss}_{Guid.NewGuid():N}.wav");
            _recordingPath = path;

            var waveIn = new WaveInEvent
            {
                WaveFormat = new WaveFormat(44100, 16, 1),
                BufferMilliseconds = 100
            };

            var writer = new WaveFileWriter(path, waveIn.WaveFormat);
            lock (_bufferLock)
            {
                _writer = writer;
            }

            waveIn.DataAvailable += (s, e) =>
            {
                double? levelToNotify = null;
                lock (_bufferLock)
                {
                    if (_writer != null && _isRecording && e.BytesRecorded > 0)
                    {
                        _writer.Write(e.Buffer, 0, e.BytesRecorded);
                        for (int i = 0; i < e.BytesRecorded; i++)
                            _recordingBuffer.Add(e.Buffer[i]);

                        // Calculate input level
                        levelToNotify = CalculateLevel(e.Buffer, e.BytesRecorded);
                    }
                }
                if (levelToNotify is double level)
                    InputLevelChanged?.Invoke(this, level);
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

            // Save recorded data
            _recordedData = _recordingBuffer.Count > 0 ? _recordingBuffer.ToArray() : null;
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
