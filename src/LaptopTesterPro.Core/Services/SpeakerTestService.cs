using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace LaptopTesterPro.Core.Services;

public enum SpeakerRenderEndpointKind
{
    Unknown = 0,
    BuiltIn = 1,
    Bluetooth = 2,
    Hdmi = 3,
    Usb = 4,
    Virtual = 5
}

public class SpeakerTestService : ISpeakerTestService, IDisposable
{
    private CancellationTokenSource? _cts;
    private WaveOutEvent? _waveOut;
    private readonly object _playbackLock = new();
    private volatile bool _disposed;
    public MissingDriverDevice? LastMissingDriver { get; private set; }
    public SpeakerRenderEndpointKind LastRenderEndpointKind { get; private set; }
    public string? LastPlaybackError { get; private set; }

    public event EventHandler<double>? LeftLevelChanged;
    public event EventHandler<double>? RightLevelChanged;

    [DllImport("winmm.dll")]
    private static extern int waveOutGetNumDevs();

    [DllImport("winmm.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern uint waveOutGetDevCaps(uint deviceId, ref WAVEOUTCAPS caps, uint size);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct WAVEOUTCAPS
    {
        public ushort wMid;
        public ushort wPid;
        public uint vDriverVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szPname;
        public uint dwFormats;
        public ushort wChannels;
        public ushort wReserved1;
        public uint dwSupport;
    }

    public static bool IsVirtualRenderEndpoint(string? friendlyName) =>
        ClassifyRenderEndpoint(friendlyName) == SpeakerRenderEndpointKind.Virtual;

    public static SpeakerRenderEndpointKind ClassifyRenderEndpoint(string? friendlyName)
    {
        if (string.IsNullOrWhiteSpace(friendlyName) ||
            string.Equals(friendlyName, "None", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(friendlyName, "Unknown", StringComparison.OrdinalIgnoreCase))
        {
            return SpeakerRenderEndpointKind.Unknown;
        }

        if (friendlyName.Contains("NVIDIA Broadcast", StringComparison.OrdinalIgnoreCase) ||
            friendlyName.Contains("VB-Audio", StringComparison.OrdinalIgnoreCase) ||
            friendlyName.Contains("VB-Cable", StringComparison.OrdinalIgnoreCase) ||
            friendlyName.Contains("CABLE Input", StringComparison.OrdinalIgnoreCase) ||
            friendlyName.Contains("CABLE Output", StringComparison.OrdinalIgnoreCase) ||
            friendlyName.Contains("Steam Streaming", StringComparison.OrdinalIgnoreCase) ||
            friendlyName.Contains("Voicemeeter", StringComparison.OrdinalIgnoreCase) ||
            friendlyName.Contains("Virtual Audio", StringComparison.OrdinalIgnoreCase) ||
            friendlyName.Contains("Virtual Cable", StringComparison.OrdinalIgnoreCase) ||
            friendlyName.Contains("BlackHole", StringComparison.OrdinalIgnoreCase) ||
            friendlyName.Contains("Nahimic", StringComparison.OrdinalIgnoreCase) ||
            friendlyName.Contains("Sonic Studio Virtual", StringComparison.OrdinalIgnoreCase) ||
            friendlyName.Contains("SteelSeries Sonar", StringComparison.OrdinalIgnoreCase))
        {
            return SpeakerRenderEndpointKind.Virtual;
        }

        if (friendlyName.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase) ||
            friendlyName.Contains("Hands-Free", StringComparison.OrdinalIgnoreCase) ||
            friendlyName.Contains("A2DP", StringComparison.OrdinalIgnoreCase))
        {
            return SpeakerRenderEndpointKind.Bluetooth;
        }

        if (friendlyName.Contains("HDMI", StringComparison.OrdinalIgnoreCase) ||
            friendlyName.Contains("DisplayPort", StringComparison.OrdinalIgnoreCase) ||
            friendlyName.Contains("Display Audio", StringComparison.OrdinalIgnoreCase) ||
            friendlyName.Contains("NVIDIA High Definition Audio", StringComparison.OrdinalIgnoreCase) ||
            friendlyName.Contains("AMD High Definition Audio", StringComparison.OrdinalIgnoreCase))
        {
            return SpeakerRenderEndpointKind.Hdmi;
        }

        if (friendlyName.Contains("USB", StringComparison.OrdinalIgnoreCase))
            return SpeakerRenderEndpointKind.Usb;

        return SpeakerRenderEndpointKind.BuiltIn;
    }

    public async Task<SpeakerInfo> GetSpeakerInfoAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        LastMissingDriver = null;
        return await Task.Run(() =>
        {
            try
            {
                var info = ResolveSpeakerInfoWithProbes(
                    ProbeCoreAudio,
                    ProbeWmiAudio,
                    ProbeWaveOutAudio);
                if (!info.IsDefault || info.SampleRate <= 0 ||
                    string.Equals(info.DeviceName, "None", StringComparison.OrdinalIgnoreCase))
                {
                    LastMissingDriver = PnpDriverProbe.FindMissingDriver(PnpDeviceCategory.Audio);
                    LastRenderEndpointKind = SpeakerRenderEndpointKind.Unknown;
                }
                else
                {
                    LastRenderEndpointKind = ClassifyRenderEndpoint(info.DeviceName);
                }
                return info;
            }
            catch
            {
                LastMissingDriver = PnpDriverProbe.FindMissingDriver(PnpDeviceCategory.Audio);
                LastRenderEndpointKind = SpeakerRenderEndpointKind.Unknown;
                return new SpeakerInfo("None", 0, 0, false);
            }
        }, cancellationToken);
    }

    internal static SpeakerInfo ResolveSpeakerInfoWithProbes(
        Func<SpeakerInfo?> coreAudioProbe,
        Func<SpeakerInfo?> wmiProbe,
        Func<SpeakerInfo?> waveOutProbe)
    {
        var core = coreAudioProbe();
        if (core != null) return core;

        var wmi = wmiProbe();
        if (wmi != null) return wmi;

        var wave = waveOutProbe();
        if (wave != null) return wave;

        return new SpeakerInfo("None", 0, 0, false);
    }

    private static SpeakerInfo? ProbeCoreAudio()
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            if (device != null)
            {
                var name = device.FriendlyName ?? "Unknown";
                var channels = device.AudioClient?.MixFormat?.Channels ?? 2;
                var sampleRate = device.AudioClient?.MixFormat?.SampleRate ?? 48000;
                return new SpeakerInfo(name, sampleRate, channels, true);
            }
        }
        catch
        {
            // Core Audio not available, try next layer
        }
        return null;
    }

    private static SpeakerInfo? ProbeWmiAudio()
    {
        try
        {
            foreach (var device in NativeWmiClient.Query("SELECT * FROM Win32_SoundDevice WHERE Status = 'OK'"))
            {
                var name = device.GetValueOrDefault("Name")?.ToString() ?? "Unknown";
                if (!name.Contains("Microphone", StringComparison.OrdinalIgnoreCase))
                {
                    return new SpeakerInfo(name, 48000, 2, true);
                }
            }
        }
        catch
        {
            // WMI failed, try next layer
        }
        return null;
    }

    private static SpeakerInfo? ProbeWaveOutAudio()
    {
        try
        {
            int numDevs = waveOutGetNumDevs();
            if (numDevs > 0)
            {
                var caps = new WAVEOUTCAPS();
                waveOutGetDevCaps(0, ref caps, (uint)Marshal.SizeOf(caps));
                return new SpeakerInfo(caps.szPname, 48000, caps.wChannels, true);
            }
        }
        catch
        {
            // waveOut failed
        }
        return null;
    }

    private CancellationTokenSource? BeginPlaybackSession(CancellationToken externalCt)
    {
        Stop();
        lock (_playbackLock)
        {
            if (_disposed || externalCt.IsCancellationRequested)
                return null;
            LastPlaybackError = null;
            var cts = CancellationTokenSource.CreateLinkedTokenSource(externalCt);
            _cts = cts;
            return cts;
        }
    }

    private bool TryAttachWaveOut(WaveOutEvent waveOut, CancellationTokenSource cts)
    {
        lock (_playbackLock)
        {
            if (_disposed || cts.IsCancellationRequested || !ReferenceEquals(_cts, cts))
                return false;
            _waveOut = waveOut;
            return true;
        }
    }

    private void ReleaseWaveOut(WaveOutEvent? waveOut)
    {
        if (waveOut != null && ReferenceEquals(Interlocked.CompareExchange(ref _waveOut, null, waveOut), waveOut))
        {
            try { waveOut.Stop(); } catch { }
            try { waveOut.Dispose(); } catch { }
        }
        else if (waveOut != null)
        {
            // Already exchanged by Stop(); ensure local instance is disposed if never attached
            try { waveOut.Dispose(); } catch { }
        }
    }

    private void EndPlaybackSession(CancellationTokenSource cts, WaveOutEvent? waveOut)
    {
        ReleaseWaveOut(waveOut);
        bool wasActiveSession;
        lock (_playbackLock)
        {
            wasActiveSession = ReferenceEquals(_cts, cts);
            if (wasActiveSession)
                _cts = null;
        }
        if (wasActiveSession)
        {
            LeftLevelChanged?.Invoke(this, 0);
            RightLevelChanged?.Invoke(this, 0);
        }
        try { cts.Dispose(); } catch (ObjectDisposedException) { }
    }

    public async Task PlayTestToneAsync(AudioChannel channel, int durationMs = 10000, CancellationToken ct = default)
    {
        var cts = BeginPlaybackSession(ct);
        if (cts == null) return;
        var token = cts.Token;

        // Infinite loop if duration is < 0
        bool isInfinite = durationMs < 0;
        int effectiveDuration = isInfinite ? 15000 : durationMs;
        WaveOutEvent? activeWaveOut = null;

        try
        {
            while (!token.IsCancellationRequested)
            {
                // Try to find a specific channel file first
                string? specificFile = null;
                if (channel == AudioChannel.Left) specificFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "test_left.wav");
                else if (channel == AudioChannel.Right) specificFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "test_right.wav");
                else if (channel == AudioChannel.Both) specificFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "test_both.wav");

                if (specificFile != null && File.Exists(specificFile))
                {
                    WaveOutEvent? waveOut = null;
                    bool playedFromFile = false;
                    try
                    {
                        using var reader = new AudioFileReader(specificFile);
                        ISampleProvider monoSource = reader.WaveFormat.Channels == 1 ? reader : reader.ToMono();
                        var panned = new PanningSampleProvider(monoSource);
                        panned.Pan = channel switch
                        {
                            AudioChannel.Left => -1.0f,
                            AudioChannel.Right => 1.0f,
                            _ => 0.0f
                        };

                        waveOut = new WaveOutEvent();
                        waveOut.Init(panned.ToWaveProvider());
                        if (!TryAttachWaveOut(waveOut, cts))
                        {
                            waveOut.Dispose();
                            return;
                        }
                        activeWaveOut = waveOut;
                        waveOut.Play();

                        // Stabilization delay
                        await Task.Delay(200, token);

                        var elapsed = 0;
                        var stepMs = 50;
                        var rnd = new Random();

                        while ((isInfinite || elapsed < effectiveDuration) && !token.IsCancellationRequested)
                        {
                            if (waveOut.PlaybackState == PlaybackState.Stopped)
                            {
                                reader.Position = 0;
                                waveOut.Play();
                                await Task.Delay(200, token);
                            }

                            var active = 0.3 + 0.4 * rnd.NextDouble();
                            switch (channel)
                            {
                                case AudioChannel.Left: LeftLevelChanged?.Invoke(this, active); RightLevelChanged?.Invoke(this, 0); break;
                                case AudioChannel.Right: LeftLevelChanged?.Invoke(this, 0); RightLevelChanged?.Invoke(this, active); break;
                                case AudioChannel.Both: LeftLevelChanged?.Invoke(this, active); RightLevelChanged?.Invoke(this, active); break;
                            }

                            await Task.Delay(stepMs, token);
                            elapsed += stepMs;
                        }
                        playedFromFile = true;
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex) when (ex is IOException or InvalidDataException or FormatException)
                    {
                        // Corrupt or unreadable asset falls back to synthesized tone below
                    }
                    catch (Exception ex)
                    {
                        LastPlaybackError = ex.Message;
                        throw;
                    }
                    finally
                    {
                        ReleaseWaveOut(waveOut);
                        if (ReferenceEquals(activeWaveOut, waveOut)) activeWaveOut = null;
                    }

                    if (playedFromFile)
                    {
                        if (!isInfinite) break;
                        await Task.Delay(500, token);
                        continue;
                    }
                }

                // Fallback: Technical Synth Tone (Mono Sine Wave panned to target channel)
                {
                    WaveOutEvent? waveOut = null;
                    try
                    {
                        var freq = 440; // Technical standard A4
                        var sineWave = new SignalGenerator(44100, 1)
                        {
                            Gain = 0.4,
                            Frequency = freq,
                            Type = SignalGeneratorType.Sin
                        };
                        var panned = new PanningSampleProvider(sineWave)
                        {
                            Pan = channel switch
                            {
                                AudioChannel.Left => -1.0f,
                                AudioChannel.Right => 1.0f,
                                _ => 0.0f
                            }
                        };

                        waveOut = new WaveOutEvent();
                        waveOut.Init(panned);
                        if (!TryAttachWaveOut(waveOut, cts))
                        {
                            waveOut.Dispose();
                            return;
                        }
                        activeWaveOut = waveOut;
                        waveOut.Play();

                        await Task.Delay(200, token);

                        var elapsed = 0;
                        var stepMs = 50;
                        while ((isInfinite || elapsed < effectiveDuration) && !token.IsCancellationRequested)
                        {
                            var active = 0.4 + 0.1 * Math.Sin(elapsed * 0.01);
                            switch (channel)
                            {
                                case AudioChannel.Left: LeftLevelChanged?.Invoke(this, active); RightLevelChanged?.Invoke(this, 0); sineWave.Frequency = freq; break;
                                case AudioChannel.Right: LeftLevelChanged?.Invoke(this, 0); RightLevelChanged?.Invoke(this, active); sineWave.Frequency = freq; break;
                                case AudioChannel.Both: LeftLevelChanged?.Invoke(this, active); RightLevelChanged?.Invoke(this, active); sineWave.Frequency = freq; break;
                            }

                            await Task.Delay(stepMs, token);
                            elapsed += stepMs;
                        }
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        LastPlaybackError = ex.Message;
                        throw;
                    }
                    finally
                    {
                        ReleaseWaveOut(waveOut);
                        if (ReferenceEquals(activeWaveOut, waveOut)) activeWaveOut = null;
                    }
                }

                if (!isInfinite) break;

                // Small pause between loops
                await Task.Delay(500, token);
            }
        }
        catch (OperationCanceledException) { /* Stopped or cancelled */ }
        finally
        {
            EndPlaybackSession(cts, activeWaveOut);
        }
    }

    public async Task PlayFrequencySweepAsync(int startHz, int endHz, int durationMs, CancellationToken ct = default)
    {
        var cts = BeginPlaybackSession(ct);
        if (cts == null) return;
        var token = cts.Token;
        WaveOutEvent? waveOut = null;

        try
        {
            var sampleRate = 44100;
            var steps = 40; // Smoother
            var stepDuration = durationMs / steps;
            var freqStep = (double)(endHz - startHz) / steps;

            // Initialize Signal Generator ONCE
            var sineWave = new SignalGenerator(sampleRate, 2)
            {
                Gain = 0.4,
                Frequency = startHz,
                Type = SignalGeneratorType.Sin
            };

            waveOut = new WaveOutEvent();
            waveOut.Init(sineWave);
            if (!TryAttachWaveOut(waveOut, cts))
            {
                waveOut.Dispose();
                waveOut = null;
                return;
            }
            waveOut.Play();
            
            // Stabilization delay
            await Task.Delay(200, token);

            for (int i = 0; i < steps && !token.IsCancellationRequested; i++)
            {
                var freq = startHz + (int)(freqStep * i);
                var level = 0.5 + 0.3 * Math.Sin(i * 0.5);

                // Update Frequency dynamically
                sineWave.Frequency = freq;

                LeftLevelChanged?.Invoke(this, level);
                RightLevelChanged?.Invoke(this, level);

                await Task.Delay(stepDuration, token);
            }
        }
        catch (OperationCanceledException) {
            // Intentionally empty - cancellation exits sweep cleanly
        }
        catch (Exception ex)
        {
            LastPlaybackError = ex.Message;
            System.Diagnostics.Debug.WriteLine($"Sweep Error: {ex.Message}");
            throw;
        }
        finally
        {
            EndPlaybackSession(cts, waveOut);
        }
    }

    public async Task PlayBassTestAsync(int durationMs = 3000, CancellationToken ct = default)
    {
        // Bass test: 60Hz - 250Hz range
        await PlayFrequencySweepAsync(60, 250, durationMs, ct);
    }

    public async Task PlayTrebleTestAsync(int durationMs = 3000, CancellationToken ct = default)
    {
        // Treble test: 2000Hz - 8000Hz range
        await PlayFrequencySweepAsync(2000, 8000, durationMs, ct);
    }

    public async Task PlayPinkNoiseAsync(int durationMs = 3000, CancellationToken ct = default)
    {
        var cts = BeginPlaybackSession(ct);
        if (cts == null) return;
        var token = cts.Token;
        WaveOutEvent? waveOut = null;

        try
        {
            var sampleRate = 44100;
            var pinkNoise = new SignalGenerator(sampleRate, 2)
            {
                Gain = 0.3,
                Type = SignalGeneratorType.Pink
            };

            waveOut = new WaveOutEvent();
            waveOut.Init(pinkNoise);
            if (!TryAttachWaveOut(waveOut, cts))
            {
                waveOut.Dispose();
                waveOut = null;
                return;
            }
            waveOut.Play();
            
            // Stabilization delay
            await Task.Delay(200, token);

            var elapsed = 0;
            var stepMs = 50;
            while (elapsed < durationMs && !token.IsCancellationRequested && waveOut.PlaybackState == PlaybackState.Playing)
            {
                var level = 0.4 + 0.2 * Math.Sin(elapsed * 0.005);
                LeftLevelChanged?.Invoke(this, level);
                RightLevelChanged?.Invoke(this, level);
                await Task.Delay(stepMs, token);
                elapsed += stepMs;
            }
        }
        catch (OperationCanceledException) {
            // Intentionally empty - cancellation exits pink noise cleanly
        }
        catch (Exception ex) {
            LastPlaybackError = ex.Message;
            throw;
        }
        finally
        {
            EndPlaybackSession(cts, waveOut);
        }
    }

    public async Task PlayStereoTestAsync(int durationMs = 15000, CancellationToken ct = default)
    {
        var cts = BeginPlaybackSession(ct);
        if (cts == null) return;
        var token = cts.Token;

        bool isInfinite = durationMs < 0;
        int effectiveDuration = isInfinite ? 15000 : durationMs;
        WaveOutEvent? activeWaveOut = null;

        try
        {
            while (!token.IsCancellationRequested)
            {
                var partTime = TimeSpan.FromMilliseconds(effectiveDuration / 3);
                var readers = new List<AudioFileReader>();
                WaveOutEvent? waveOut = null;

                try
                {
                    // Helper to create panned provider
                    ISampleProvider CreatePart(string filename, float pan)
                    {
                        var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", filename);
                        if (!File.Exists(path)) path = GetMusicFilePath()!; // Fallback

                        if (path == null || !File.Exists(path)) throw new FileNotFoundException("No audio file found");

                        var reader = new AudioFileReader(path);
                        readers.Add(reader);

                        // Limit duration
                        var trimmed = new OffsetSampleProvider(reader) { Take = partTime };
                        ISampleProvider mono = trimmed.WaveFormat.Channels == 1 ? trimmed : trimmed.ToMono();
                        return new PanningSampleProvider(mono) { Pan = pan };
                    }

                    var playlist = new ConcatenatingSampleProvider(new[] {
                        CreatePart("test_left.wav", -1.0f),
                        CreatePart("test_right.wav", 1.0f),
                        CreatePart("test_both.wav", 0.0f)
                    });

                    waveOut = new WaveOutEvent();
                    waveOut.Init(playlist);
                    if (!TryAttachWaveOut(waveOut, cts))
                    {
                        waveOut.Dispose();
                        return;
                    }
                    activeWaveOut = waveOut;
                    waveOut.Play();

                    // Notify UI of activity (simplified)
                    var t = 0;
                    while ((isInfinite || t * 100 < effectiveDuration) && waveOut.PlaybackState == PlaybackState.Playing && !token.IsCancellationRequested)
                    {
                        // Fake visualization based on current segment
                        var totalMs = t * 100;
                        var segment = totalMs / (effectiveDuration / 3);
                        var level = 0.5 + 0.2 * new Random().NextDouble();

                        if (segment == 0) // Left
                        {
                            LeftLevelChanged?.Invoke(this, level);
                            RightLevelChanged?.Invoke(this, 0);
                        }
                        else if (segment == 1) // Right
                        {
                            LeftLevelChanged?.Invoke(this, 0);
                            RightLevelChanged?.Invoke(this, level);
                        }
                        else // Both
                        {
                            LeftLevelChanged?.Invoke(this, level);
                            RightLevelChanged?.Invoke(this, level);
                        }

                        await Task.Delay(100, token);
                        t++;
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) when (ex is FileNotFoundException or IOException or InvalidDataException)
                {
                    // Fallback to synthesized L/R/Both sweep when WAV assets are missing/unreadable
                    WaveOutEvent? synthWaveOut = null;
                    try
                    {
                        var sine = new SignalGenerator(44100, 1) { Gain = 0.4, Frequency = 440, Type = SignalGeneratorType.Sin };
                        var panned = new PanningSampleProvider(sine) { Pan = -1.0f };
                        synthWaveOut = new WaveOutEvent();
                        synthWaveOut.Init(panned);
                        if (!TryAttachWaveOut(synthWaveOut, cts))
                        {
                            synthWaveOut.Dispose();
                            return;
                        }
                        activeWaveOut = synthWaveOut;
                        synthWaveOut.Play();

                        var t = 0;
                        while ((isInfinite || t * 100 < effectiveDuration) && !token.IsCancellationRequested)
                        {
                            var segment = (t * 100) / Math.Max(1, effectiveDuration / 3);
                            var level = 0.5;
                            if (segment == 0)
                            {
                                panned.Pan = -1.0f;
                                LeftLevelChanged?.Invoke(this, level);
                                RightLevelChanged?.Invoke(this, 0);
                            }
                            else if (segment == 1)
                            {
                                panned.Pan = 1.0f;
                                LeftLevelChanged?.Invoke(this, 0);
                                RightLevelChanged?.Invoke(this, level);
                            }
                            else
                            {
                                panned.Pan = 0.0f;
                                LeftLevelChanged?.Invoke(this, level);
                                RightLevelChanged?.Invoke(this, level);
                            }
                            await Task.Delay(100, token);
                            t++;
                        }
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception synthEx)
                    {
                        LastPlaybackError = synthEx.Message;
                        throw;
                    }
                    finally
                    {
                        ReleaseWaveOut(synthWaveOut);
                        if (ReferenceEquals(activeWaveOut, synthWaveOut)) activeWaveOut = null;
                    }
                }
                catch (Exception ex)
                {
                    LastPlaybackError = ex.Message;
                    throw;
                }
                finally
                {
                    ReleaseWaveOut(waveOut);
                    if (ReferenceEquals(activeWaveOut, waveOut)) activeWaveOut = null;
                    foreach (var reader in readers)
                    {
                        try { reader.Dispose(); } catch { }
                    }
                }

                if (!isInfinite) break;
                await Task.Delay(500, token);
            }
        }
        catch (OperationCanceledException) { /* Stopped */ }
        finally
        {
            EndPlaybackSession(cts, activeWaveOut);
        }
    }

    public async Task PlayDemoMusicAsync(int durationMs = 30000, CancellationToken ct = default)
    {
        var cts = BeginPlaybackSession(ct);
        if (cts == null) return;
        var token = cts.Token;
        WaveOutEvent? activeWaveOut = null;

        try
        {
            // Try to find a music file
            var musicFile = GetMusicFilePath();
            bool playedFile = false;

            if (musicFile != null)
            {
                WaveOutEvent? fileWaveOut = null;
                try
                {
                    // For demo music, we play in stereo (no panning)
                    using var reader = new AudioFileReader(musicFile);
                    fileWaveOut = new WaveOutEvent();
                    fileWaveOut.Init(reader);
                    if (!TryAttachWaveOut(fileWaveOut, cts))
                    {
                        fileWaveOut.Dispose();
                        return;
                    }
                    activeWaveOut = fileWaveOut;
                    fileWaveOut.Play();

                    // Stabilization delay to avoid race condition where PlaybackState is not yet 'Playing'
                    await Task.Delay(200, token);

                    var elapsed = 0;
                    var stepMs = 50;
                    var rnd = new Random();

                    while (elapsed < durationMs && !token.IsCancellationRequested)
                    {
                        // If file playback stopped (EOF), loop it if we still have time
                        if (fileWaveOut.PlaybackState == PlaybackState.Stopped)
                        {
                            reader.Position = 0;
                            fileWaveOut.Play();
                            await Task.Delay(200, token);
                        }

                        var active = 0.3 + 0.4 * rnd.NextDouble();
                        LeftLevelChanged?.Invoke(this, active);
                        RightLevelChanged?.Invoke(this, active);

                        await Task.Delay(stepMs, token);
                        elapsed += stepMs;
                    }

                    playedFile = true;
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception)
                {
                    // Fallback to synth if music fails
                }
                finally
                {
                    ReleaseWaveOut(fileWaveOut);
                    if (ReferenceEquals(activeWaveOut, fileWaveOut)) activeWaveOut = null;
                }
            }

            if (playedFile || token.IsCancellationRequested)
                return;

            var sampleRate = 44100;
            var synthElapsed = 0;

            // Play a sequence of pleasant tones simulating music
            var notes = new[]
            {
                (freq: 262, dur: 500),  // C4
                (freq: 294, dur: 500),  // D4
                (freq: 330, dur: 500),  // E4
                (freq: 349, dur: 500),  // F4
                (freq: 392, dur: 1000), // G4
                (freq: 440, dur: 500),  // A4
                (freq: 494, dur: 500),  // B4
                (freq: 523, dur: 1000), // C5
            };

            // Init WaveOut ONCE for Synth Fallback
            var sineWave = new SignalGenerator(sampleRate, 2) { Gain = 0.4, Frequency = 262, Type = SignalGeneratorType.Sin };
            var synthWaveOut = new WaveOutEvent();
            synthWaveOut.Init(sineWave);
            if (!TryAttachWaveOut(synthWaveOut, cts))
            {
                synthWaveOut.Dispose();
                return;
            }
            activeWaveOut = synthWaveOut;
            synthWaveOut.Play();

            while (synthElapsed < durationMs && !token.IsCancellationRequested)
            {
                foreach (var (freq, dur) in notes)
                {
                    if (token.IsCancellationRequested || synthElapsed >= durationMs) break;

                    var actualDur = Math.Min(dur, durationMs - synthElapsed);
                    if (actualDur <= 0) break;

                    // Update Frequency
                    sineWave.Frequency = freq;

                    var level = 0.5 + 0.3 * Math.Sin(freq * 0.01);
                    LeftLevelChanged?.Invoke(this, level); RightLevelChanged?.Invoke(this, level);

                    await Task.Delay(actualDur, token);
                    synthElapsed += actualDur;
                }
            }
        }
        catch (OperationCanceledException) {
            // Intentionally empty - cancellation exits demo cleanly
        }
        catch (Exception ex) {
            LastPlaybackError = ex.Message;
            throw;
        }
        finally
        {
            EndPlaybackSession(cts, activeWaveOut);
        }
    }

    private string? GetMusicFilePath()
    {
        // Priority: Custom file in app dir -> Bundled Asset -> Windows Ringtone -> Windows Alarm -> Windows Login
        var musicFiles = new[]
        {
            // Custom WAV overrides everything
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "music.wav"),
            // Synthesized Speech Test
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "speech_test.wav"),
            // Music MP3
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "music.mp3"),
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "Beethoven5.mp3"),
            @"C:\Windows\Media\Ring06.wav",
            @"C:\Windows\Media\Alarm01.wav",
            @"C:\Windows\Media\Windows Logon.wav",
            @"C:\Windows\Media\tada.wav"
        };
        
        return musicFiles.FirstOrDefault(File.Exists);
    }

    public void Stop()
    {
        lock (_playbackLock)
        {
            try { _cts?.Cancel(); } catch (ObjectDisposedException) { }
        }
        var waveOut = Interlocked.Exchange(ref _waveOut, null);
        if (waveOut != null)
        {
            try { waveOut.Stop(); } catch { }
            try { waveOut.Dispose(); } catch { }
        }
        LeftLevelChanged?.Invoke(this, 0);
        RightLevelChanged?.Invoke(this, 0);
    }

    public void Dispose()
    {
        lock (_playbackLock)
        {
            if (_disposed) return;
            _disposed = true;
        }
        Stop();
        CancellationTokenSource? cts;
        lock (_playbackLock)
        {
            cts = _cts;
            _cts = null;
        }
        try { cts?.Dispose(); } catch (ObjectDisposedException) { }
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Detect audio jack connection status by enumerating audio endpoints
    /// and checking for headphone/line-out devices in plugged/unplugged state.
    /// </summary>
    public static AudioJackStatus DetectAudioJackStatus()
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            
            // Get ALL render devices including unplugged ones
            var allDevices = enumerator.EnumerateAudioEndPoints(DataFlow.Render,
                DeviceState.Active | DeviceState.Unplugged | DeviceState.Disabled);
            
            bool jackFound = false;
            bool isPlugged = false;
            string deviceName = "No audio jack";
            
            try
            {
                foreach (var device in allDevices)
                {
                    using (device)
                    {
                        try
                        {
                            var name = device.FriendlyName?.ToUpperInvariant() ?? "";
                            
                            // Look for headphone/jack-related device names
                            bool isJackDevice = name.Contains("HEADPHONE") || 
                                                name.Contains("HEADSET") ||
                                                name.Contains("LINE OUT") ||
                                                name.Contains("HEADPHONES") ||
                                                name.Contains("JACK") ||
                                                name.Contains("3.5MM") ||
                                                name.Contains("AUDIO JACK") ||
                                                name.Contains("HP OUT") ||
                                                (name.Contains("SPEAKER") && name.Contains("HEAD")); // "Speakers/Headphones"
                            
                            if (isJackDevice)
                            {
                                jackFound = true;
                                deviceName = device.FriendlyName ?? "Audio Jack";
                                isPlugged = device.State == DeviceState.Active;
                                break;
                            }
                            
                            // Some Realtek drivers show "Speakers / Headphones" as a combo device
                            if (name.Contains("REALTEK") || name.Contains("HIGH DEFINITION AUDIO"))
                            {
                                // Check the endpoint form factor property if available
                                try
                                {
                                    var formFactor = device.Properties[
                                        new PropertyKey(new Guid("1da5d803-d492-4edd-8c23-e0c0ffee7f0e"), 0)];
                                    // EndpointFormFactor: 0=RemoteNetworkDevice, 1=Speakers, 3=LineLevel, 4=Headphones, 5=Headset
                                    if (formFactor?.Value is uint ff && (ff == 4 || ff == 5))
                                    {
                                        jackFound = true;
                                        deviceName = device.FriendlyName ?? "Audio Jack";
                                        isPlugged = device.State == DeviceState.Active;
                                        break;
                                    }
                                }
                                catch { /* Property not available */ }
                            }
                        }
                        catch { /* Skip device */ }
                    }
                }
            }
            finally
            {
                // NAudio 2.2.1 MMDeviceCollection does not implement IDisposable at compile time;
                // dispose defensively if a collection implementation supports it.
                (allDevices as IDisposable)?.Dispose();
            }
            
            string? warning = null;
            if (!jackFound)
                warning = "ℹ️ No separate audio jack detected — may use USB-C audio or built-in only";
            else if (!isPlugged)
                warning = "ℹ️ Audio jack detected but nothing plugged in — plug headphones to test";
            
            return new AudioJackStatus(jackFound, isPlugged, deviceName, warning);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Audio] Jack detection error: {ex.Message}");
            return new AudioJackStatus(false, false, "Detection failed", 
                $"⚠️ Audio jack detection failed: {ex.Message}");
        }
    }
}
