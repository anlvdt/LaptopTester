using System.Management;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace LaptopTesterPro.Core.Services;

public class SpeakerTestService : ISpeakerTestService, IDisposable
{
    private CancellationTokenSource? _cts;
    private WaveOutEvent? _waveOut;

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

    public async Task<SpeakerInfo> GetSpeakerInfoAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await Task.Run(() =>
        {
            try
            {
                // === Layer 1: Core Audio MMDeviceEnumerator (modern Windows API) ===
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
                catch { /* Core Audio not available, try next layer */ }

                // === Layer 2: WMI ===
                try
                {
                    using var searcher = new ManagementObjectSearcher(
                        "SELECT * FROM Win32_SoundDevice WHERE Status = 'OK'");

                    foreach (var device in searcher.Get().Cast<ManagementObject>())
                    {
                        var name = device["Name"]?.ToString() ?? "Unknown";
                        if (!name.Contains("Microphone", StringComparison.OrdinalIgnoreCase))
                        {
                            return new SpeakerInfo(name, 48000, 2, true);
                        }
                    }
                }
                catch { /* WMI failed, try next layer */ }

                // === Layer 3: waveOut API ===
                int numDevs = waveOutGetNumDevs();
                if (numDevs > 0)
                {
                    var caps = new WAVEOUTCAPS();
                    waveOutGetDevCaps(0, ref caps, (uint)Marshal.SizeOf(caps));
                    return new SpeakerInfo(caps.szPname, 48000, caps.wChannels, true);
                }

                return new SpeakerInfo("Default Audio Device", 48000, 2, true);
            }
            catch
            {
                return new SpeakerInfo("Unknown", 48000, 2, false);
            }
        });
    }

    public async Task PlayTestToneAsync(AudioChannel channel, int durationMs = 10000, CancellationToken ct = default)
    {
        Stop();
        var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _cts = cts;
        var token = cts.Token;

        // Infinite loop if duration is < 0
        bool isInfinite = durationMs < 0;
        int effectiveDuration = isInfinite ? 15000 : durationMs;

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

                        _waveOut = new WaveOutEvent();
                        _waveOut.Init(panned.ToWaveProvider());
                        _waveOut.Play();

                        // Stabilization delay
                        await Task.Delay(200, token);

                        var elapsed = 0;
                        var stepMs = 50;
                        var rnd = new Random();

                        while ((isInfinite || elapsed < effectiveDuration) && _waveOut.PlaybackState == PlaybackState.Playing && !token.IsCancellationRequested)
                        {
                            if (_waveOut.PlaybackState == PlaybackState.Stopped)
                            {
                                reader.Position = 0;
                                _waveOut.Play();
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
                        
                        _waveOut.Stop();
                        _waveOut.Dispose();
                        _waveOut = null;
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception) { _waveOut?.Dispose(); _waveOut = null; }
                }
                else
                {
                    // Fallback: Technical Synth Tone (Mono Sine Wave panned to target channel)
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

                        _waveOut = new WaveOutEvent();
                        _waveOut.Init(panned);
                        _waveOut.Play();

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
                        _waveOut.Stop();
                        _waveOut.Dispose();
                        _waveOut = null;
                    }
                    catch (OperationCanceledException) { throw; }
                    catch { _waveOut?.Dispose(); _waveOut = null; }
                }

                if (!isInfinite) break;

                // Small pause between loops
                if (isInfinite) await Task.Delay(500, token);
            }
        }
        catch (OperationCanceledException) { /* Stopped or cancelled */ }
        finally
        {
            Stop();
            if (ReferenceEquals(_cts, cts)) _cts = null;
            cts.Dispose();
        }
    }

    public async Task PlayFrequencySweepAsync(int startHz, int endHz, int durationMs, CancellationToken ct = default)
    {
        Stop();
        var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _cts = cts;
        var token = cts.Token;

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

            _waveOut = new WaveOutEvent();
            _waveOut.Init(sineWave);
            _waveOut.Play();
            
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
                    // Intentionally empty - exception swallowed
                }
        catch (Exception ex)
        {
             System.Diagnostics.Debug.WriteLine($"Sweep Error: {ex.Message}");
        }
        finally
        {
            Stop();
            if (ReferenceEquals(_cts, cts)) _cts = null;
            cts.Dispose();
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
        Stop();
        var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _cts = cts;
        var token = cts.Token;

        try
        {
            var sampleRate = 44100;
            var pinkNoise = new SignalGenerator(sampleRate, 2)
            {
                Gain = 0.3,
                Type = SignalGeneratorType.Pink
            };

            _waveOut = new WaveOutEvent();
            _waveOut.Init(pinkNoise);
            _waveOut.Play();
            
            // Stabilization delay
            await Task.Delay(200, token);

            var elapsed = 0;
            var stepMs = 50;
            while (elapsed < durationMs && !token.IsCancellationRequested && _waveOut.PlaybackState == PlaybackState.Playing)
            {
                var level = 0.4 + 0.2 * Math.Sin(elapsed * 0.005);
                LeftLevelChanged?.Invoke(this, level);
                RightLevelChanged?.Invoke(this, level);
                await Task.Delay(stepMs, token);
                elapsed += stepMs;
            }
        }
        catch (OperationCanceledException) {
                    // Intentionally empty - exception swallowed
                }
        catch {
                    // Intentionally empty - exception swallowed
                }
        finally
        {
            Stop();
            if (ReferenceEquals(_cts, cts)) _cts = null;
            cts.Dispose();
        }
    }

    public async Task PlayStereoTestAsync(int durationMs = 15000, CancellationToken ct = default)
    {
        Stop();
        var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _cts = cts;
        var token = cts.Token;

        bool isInfinite = durationMs < 0;
        int effectiveDuration = isInfinite ? 15000 : durationMs;

        try
        {
            while (!token.IsCancellationRequested)
            {
                var partTime = TimeSpan.FromMilliseconds(effectiveDuration / 3);
                var readers = new List<AudioFileReader>();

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

                    _waveOut = new WaveOutEvent();
                    _waveOut.Init(playlist);
                    _waveOut.Play();

                    // Notify UI of activity (simplified)
                    var t = 0;
                    while ((isInfinite || t * 100 < effectiveDuration) && _waveOut.PlaybackState == PlaybackState.Playing && !token.IsCancellationRequested)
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
                catch (Exception)
                {
                    // Intentionally empty - exception swallowed
                }
                finally
                {
                    Stop(); // Stops WaveOut (and disposes via Stop)
                    foreach (var reader in readers)
                    {
                        try { reader.Dispose(); } catch {
                        // Intentionally empty - exception swallowed
                    }
                    }
                }

                if (!isInfinite) break;
                if (isInfinite) await Task.Delay(500, token);
            }
        }
        catch (OperationCanceledException) { /* Stopped */ }
        finally
        {
            if (ReferenceEquals(_cts, cts)) _cts = null;
            cts.Dispose();
        }
    }

    public async Task PlayDemoMusicAsync(int durationMs = 30000, CancellationToken ct = default)
    {
        Stop();
        var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _cts = cts;
        var token = cts.Token;

        // Try to find a music file
        var musicFile = GetMusicFilePath();

        if (musicFile != null)
        {
            try 
            {
                // For demo music, we play in stereo (no panning)
                using var reader = new AudioFileReader(musicFile);
                _waveOut = new WaveOutEvent();
                _waveOut.Init(reader);
                _waveOut.Play();
                
                // Stabilization delay to avoid race condition where PlaybackState is not yet 'Playing'
                await Task.Delay(200, token);

                var elapsed = 0;
                var stepMs = 50;
                var rnd = new Random();

                while (elapsed < durationMs && !token.IsCancellationRequested)
                {
                    // If file playback stopped (EOF), loop it if we still have time
                    if (_waveOut.PlaybackState == PlaybackState.Stopped)
                    {
                        reader.Position = 0;
                        _waveOut.Play();
                        await Task.Delay(200, token);
                    }

                    var active = 0.3 + 0.4 * rnd.NextDouble();
                    LeftLevelChanged?.Invoke(this, active);
                    RightLevelChanged?.Invoke(this, active);
                    
                    await Task.Delay(stepMs, token);
                    elapsed += stepMs;
                }
                
                _waveOut.Stop();
                _waveOut.Dispose();
                _waveOut = null;
                if (ReferenceEquals(_cts, cts)) _cts = null;
                cts.Dispose();
                return;
            }
            catch (OperationCanceledException)
            {
                Stop();
                if (ReferenceEquals(_cts, cts)) _cts = null;
                cts.Dispose();
                return;
            }
            catch (Exception) 
            { 
                // Fallback to synth if music fails
                _waveOut?.Dispose();
                _waveOut = null;
            }
        }

        try
        {
            var sampleRate = 44100;
            var elapsed = 0;
            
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
            _waveOut = new WaveOutEvent();
            _waveOut.Init(sineWave);
            _waveOut.Play();

            while (elapsed < durationMs && !token.IsCancellationRequested)
            {
                foreach (var (freq, dur) in notes)
                {
                    if (token.IsCancellationRequested || elapsed >= durationMs) break;
                    
                    var actualDur = Math.Min(dur, durationMs - elapsed);
                    if (actualDur <= 0) break;
                    
                    // Update Frequency
                    sineWave.Frequency = freq;

                    var level = 0.5 + 0.3 * Math.Sin(freq * 0.01);
                    LeftLevelChanged?.Invoke(this, level); RightLevelChanged?.Invoke(this, level);

                    await Task.Delay(actualDur, token);
                    elapsed += actualDur;
                }
            }
        }
        catch (OperationCanceledException) {
                    // Intentionally empty - exception swallowed
                }
        catch {
                    // Intentionally empty - exception swallowed
                }
        finally
        {
            Stop();
            if (ReferenceEquals(_cts, cts)) _cts = null;
            cts.Dispose();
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
        try { _cts?.Cancel(); } catch (ObjectDisposedException) { }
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
        Stop();
        _cts?.Dispose();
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
            
            foreach (var device in allDevices)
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
