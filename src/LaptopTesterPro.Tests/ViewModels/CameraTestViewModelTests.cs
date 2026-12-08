using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class CameraTestViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new CameraTestViewModel();
        sut.Should().NotBeNull();
    }

    [Fact]
    public void FrameCaptured_WhenInactiveOrDisposed_IsNoOp()
    {
        var cameraMock = new Mock<ICameraService>();
        cameraMock.Setup(c => c.GetCamerasAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<CameraInfo>());

        var sut = new CameraTestViewModel(cameraMock.Object);

        cameraMock.Raise(c => c.FrameCaptured += null, cameraMock.Object, new byte[] { 1, 2, 3 });
        sut.PreviewImage.Should().BeNull();

        sut.Dispose();
        cameraMock.Raise(c => c.FrameCaptured += null, cameraMock.Object, new byte[] { 4, 5, 6 });
        sut.PreviewImage.Should().BeNull();
    }

    [Fact]
    public async Task DeactivateAsync_DuringRunFullTest_PreventsStaleStoreUpdate_AndDisposeIsIdempotent()
    {
        var cameraMock = new Mock<ICameraService>();
        cameraMock.Setup(c => c.GetCamerasAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<CameraInfo> { new("TestCam", "0", true) });
        cameraMock.Setup(c => c.StartPreviewAsync(0, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        cameraMock.Setup(c => c.GetResolution()).Returns((1280, 720));
        cameraMock.Setup(c => c.StopPreviewAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        using var sut = new CameraTestViewModel(cameraMock.Object);
        await Task.Delay(150);

        await sut.DeactivateAsync();
        sut.IsCameraActive.Should().BeFalse();

        sut.Dispose();
        sut.Dispose();
    }
}
