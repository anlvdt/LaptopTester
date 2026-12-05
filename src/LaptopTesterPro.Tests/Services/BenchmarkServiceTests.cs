using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class BenchmarkServiceTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new BenchmarkService();
        sut.Should().NotBeNull();
    }

    [Fact]
    public void GpuBenchmarkResult_DefaultDisclaimer_IsEmpty_NotMislabelingSimdAsGpu()
    {
        // Historical bug: default disclaimer claimed SIMD while UI still labeled score as "GPU"
        var r = new GpuBenchmarkResult(0, 0, "Poor");
        r.Disclaimer.Should().BeEmpty();
        r.IsWarpDevice.Should().BeFalse();
    }

    [Fact]
    public async Task MemoryBenchmark_HonorsPreCancelledToken()
    {
        var sut = new BenchmarkService();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => sut.RunMemoryBenchmarkAsync(ct: cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
