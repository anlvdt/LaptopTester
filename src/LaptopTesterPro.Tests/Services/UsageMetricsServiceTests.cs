using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class UsageMetricsServiceTests
{
    [Fact]
    public void ShouldInstantiateWithoutCollectingAnyData()
    {
        var service = new UsageMetricsService();
        service.Should().NotBeNull();
    }

    [Fact]
    public async Task SyncAsync_WhenOptedOut_ReturnsNullWithoutNetworkCall()
    {
        var fakeSettings = new StubSettingsService();
        fakeSettings.Settings.EnableAnonymousUsageMetrics = false;
        var service = new UsageMetricsService(fakeSettings);

        var result = await service.SyncAsync("free", new[] { "session-1" });
        result.Should().BeNull();
        service.TrackTestSession("session-2");
    }

    [Fact]
    public void HardwareMonitorProvider_WhenLegacyKernelSensorsDisabled_ReturnsFallbackSafely()
    {
        using var provider = new HardwareMonitorProvider();
        provider.IsAvailable.Should().BeFalse();
        provider.Execute(_ => 42, -1).Should().Be(-1);
    }

    [Fact]
    public void ResourceHoldingCoreServices_ImplementIDisposableAndDisposeCleanly()
    {
        typeof(AIAdvisorService).Should().Implement<IDisposable>();
        typeof(BenchmarkService).Should().Implement<IDisposable>();
        typeof(BatteryTestService).Should().Implement<IDisposable>();
        typeof(MicrophoneTestService).Should().Implement<IDisposable>();
        typeof(SpeakerTestService).Should().Implement<IDisposable>();
        typeof(TemperatureService).Should().Implement<IDisposable>();
        typeof(StressTestService).Should().Implement<IDisposable>();

        var fakeSettings = new StubSettingsService();
        using var ai = new AIAdvisorService(fakeSettings);
        using var bench = new BenchmarkService();
        using var battery = new BatteryTestService(new LocalizationService());
        using var mic = new MicrophoneTestService();
        using var spk = new SpeakerTestService();
        using var temp = new TemperatureService();
        using var stress = new StressTestService();
    }

    private sealed class StubSettingsService : ISettingsService
    {
        public AppSettings Settings { get; } = new();
        public event EventHandler? SettingsChanged;
        public void Save() => SettingsChanged?.Invoke(this, EventArgs.Empty);
        public void Load() { }
        public void RefreshFromEnvironment() { }
    }
}
