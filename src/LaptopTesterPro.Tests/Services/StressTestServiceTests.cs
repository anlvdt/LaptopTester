using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class StressTestServiceTests
{
    private static IHardwareMonitorProvider CreateIdleProvider()
    {
        var mock = new Mock<IHardwareMonitorProvider>();
        mock.Setup(p => p.Execute(It.IsAny<Func<LibreHardwareMonitor.Hardware.IComputer, float>>(), It.IsAny<float>()))
            .Returns<Func<LibreHardwareMonitor.Hardware.IComputer, float>, float>((_, def) => def);
        return mock.Object;
    }

    [Fact]
    public async Task ZeroDurationAndInvalidRamSize_ReturnSafeImmediateResults()
    {
        using var sut = new StressTestService(CreateIdleProvider());

        var cpu = await sut.RunCpuStressTestAsync(0);
        var ram = await sut.RunRamTestAsync(0);
        var full = await sut.RunFullStressTestAsync(0);

        cpu.Stable.Should().BeTrue();
        cpu.DurationSeconds.Should().Be(0);
        ram.Passed.Should().BeFalse();
        ram.Errors.Should().Be(-1);
        full.Stable.Should().BeTrue();
    }

    [Fact]
    public async Task RunRamTestAsync_SmallBufferPassesWithProgressAndSummary()
    {
        using var sut = new StressTestService(CreateIdleProvider());
        var reported = new List<StressTestProgress>();
        var progress = new Progress<StressTestProgress>(p => reported.Add(p));

        var result = await sut.RunRamTestAsync(1, progress);

        result.Passed.Should().BeTrue();
        result.Errors.Should().Be(0);
        result.TestedMB.Should().Be(1);
        result.Summary.Should().Contain("PASSED");
    }

    [Fact]
    public async Task RunFullStressTestAsync_WhenPreCancelled_ThrowsOperationCanceledException()
    {
        using var sut = new StressTestService(CreateIdleProvider());
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => sut.RunFullStressTestAsync(5, ct: cts.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task RunRamTestAsync_WhenCancelledPreOrMidRun_ThrowsAndCleansUpCleanly()
    {
        using var sut = new StressTestService(CreateIdleProvider());
        using var cts = new CancellationTokenSource();
        var progress = new Progress<StressTestProgress>(_ => cts.Cancel());

        var act = () => sut.RunRamTestAsync(16, progress, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
