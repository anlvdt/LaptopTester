using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class CameraTestServiceTests
{
    [Fact]
    public void InitialState_HasZeroResolutionAndZeroFps()
    {
        using var sut = new CameraTestService();

        sut.GetResolution().Should().Be((0, 0));
        sut.CurrentFps.Should().Be(0);
    }

    [Fact]
    public async Task GetCamerasAsync_WhenCancelled_ThrowsOperationCanceledException()
    {
        using var sut = new CameraTestService();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => sut.GetCamerasAsync(cts.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task StartPreviewAsync_WhenCancelled_ReturnsFalseCleanly()
    {
        using var sut = new CameraTestService();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var started = await sut.StartPreviewAsync(0, cts.Token);
        started.Should().BeFalse();
        sut.GetResolution().Should().Be((0, 0));
    }

    [Fact]
    public async Task StopPreviewAsync_WhenCancelled_ThrowsOperationCanceledException()
    {
        using var sut = new CameraTestService();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => sut.StopPreviewAsync(cts.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task ConcurrentStopPreviewAndMultipleDispose_DoNotThrow()
    {
        var sut = new CameraTestService();

        await Task.WhenAll(sut.StopPreviewAsync(), sut.StopPreviewAsync());

        sut.Dispose();
        var startedAfterDispose = await sut.StartPreviewAsync(0);
        startedAfterDispose.Should().BeFalse();

        var act = () => sut.Dispose();
        act.Should().NotThrow();
    }
}
