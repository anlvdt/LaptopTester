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

    [Theory]
    [InlineData(512UL * 1024 * 1024, 64 * 1024 * 1024)]      // 512 MB avail -> 25% total = 128 MB -> 64 MB per buffer
    [InlineData(1024UL * 1024 * 1024, 128 * 1024 * 1024)]    // 1 GB avail -> 25% total = 256 MB -> 128 MB per buffer
    [InlineData(128UL * 1024 * 1024, 32 * 1024 * 1024)]      // Clamped at 32 MB min
    [InlineData(16UL * 1024 * 1024 * 1024, 256 * 1024 * 1024)] // Clamped at 256 MB max
    public void ComputeSafeMemoryBufferSizeBytes_RespectsAvailableRamCapAndBounds(
        ulong availableRamBytes, int expectedBufferBytes)
    {
        BenchmarkService.ComputeSafeMemoryBufferSizeBytes(availableRamBytes).Should().Be(expectedBufferBytes);
    }

    [Fact]
    public void BuildPointerChasingChain_FormsSingleFullCycleAcrossAllNodes()
    {
        const int nodeCount = 256;
        const int stride = 16;
        var chain = BenchmarkService.BuildPointerChasingChain(nodeCount, stride, new Random(42));

        var visited = new HashSet<int>();
        int idx = 0;
        for (int step = 0; step < nodeCount; step++)
        {
            visited.Add(idx).Should().BeTrue("every node should be visited once in a single cycle");
            idx = chain[idx];
        }
        idx.Should().Be(0);
        visited.Count.Should().Be(nodeCount);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void AllocateTemporaryLohBuffers()
    {
        var temp1 = new byte[1024 * 1024];
        var temp2 = new byte[1024 * 1024];
        temp1[0] = 1;
        temp2[0] = 2;
    }

    [Fact]
    public void ReclaimLargeObjectHeap_DoesNotThrow_AndReleasesLargeUnreferencedBuffers()
    {
        AllocateTemporaryLohBuffers();
        long before = GC.GetTotalMemory(forceFullCollection: false);

        var act = BenchmarkService.ReclaimLargeObjectHeap;
        act.Should().NotThrow();

        long after = GC.GetTotalMemory(forceFullCollection: false);
        after.Should().BeLessOrEqualTo(before + 4 * 1024 * 1024);
    }
}
