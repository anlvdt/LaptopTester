using FluentAssertions;
using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.Tests.Services;

public class SystemStabilityServiceTests
{
    [Fact]
    public async Task AnalyzeStabilityAsync_ReturnsValidReport()
    {
        var service = new SystemStabilityService();

        var report = await service.AnalyzeStabilityAsync(daysToScan: 7);

        report.Should().NotBeNull();
        report.StabilityScore.Should().BeInRange(0, 100);
        report.Verdict.Should().NotBeNullOrWhiteSpace();
        report.ScanDays.Should().Be(7);
        report.RecentEvents.Should().NotBeNull();
    }

    [Fact]
    public async Task AnalyzeStabilityAsync_RespectsCancellation()
    {
        var service = new SystemStabilityService();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => service.AnalyzeStabilityAsync(cancellationToken: cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
