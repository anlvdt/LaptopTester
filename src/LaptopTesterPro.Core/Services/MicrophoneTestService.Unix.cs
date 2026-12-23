// Unix build stub — real MicrophoneTestService (NAudio/CoreAudio/WMI) is Windows-only.
// This stub lets the rest of the solution compile on macOS/Linux; microphone tests
// report "Unavailable (non-Windows)" at runtime, matching the honest labeling pattern.
using System;
using System.Threading;
using System.Threading.Tasks;
namespace LaptopTesterPro.Core.Services;
public class MicrophoneTestService : IMicrophoneTestService
{
    public byte[]? LastRecordedData => null;
    public bool LastRecordingWasDigitalSilence => false;
    public event EventHandler<double>? InputLevelChanged;
    public event EventHandler<MicrophoneStatusSnapshot>? StatusChanged;
    public Task<MicrophoneInfo> GetMicrophoneInfoAsync(CancellationToken cancellationToken = default)
    {
        var status = new MicrophoneStatusSnapshot(
            MicrophoneMuteState.Unavailable, false, -1f, false, false, false,
            DiagnosticNote: "Unavailable (non-Windows)");
        return Task.FromResult(new MicrophoneInfo("Unavailable (non-Windows)", 0, 0, false, status));
    }
    public Task<MicrophoneStatusSnapshot> GetMicrophoneStatusAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new MicrophoneStatusSnapshot(
            MicrophoneMuteState.Unavailable, false, -1f, false, false, false,
            DiagnosticNote: "Unavailable (non-Windows)"));
    }
    public bool TryUnmuteEndpoint() => false;
    public Task StartRecordingAsync(CancellationToken ct = default)
    {
        return Task.CompletedTask;
    }
    public void StopRecording() { }
    public Task PlayRecordingAsync(CancellationToken ct = default)
    {
        return Task.CompletedTask;
    }
    public byte[]? GetRecordedData() => null;
    public Task<(double NoiseRms, double NoiseFloorDb)> MeasureNoiseFloorAsync(CancellationToken ct = default)
    {
        return Task.FromResult((0.0, -60.0));
    }
    public double CalculateSNR(byte[]? recordedData, double noiseRms) => 0;
    public void Dispose() { }
}
