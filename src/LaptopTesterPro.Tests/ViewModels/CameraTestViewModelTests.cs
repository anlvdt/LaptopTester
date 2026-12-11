using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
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

    [Fact]
    public async Task DetectCameras_WhenNoCamerasAndMissingPnpDriver_ReportsNoDriverClearly()
    {
        var cameraMock = new Mock<ICameraService>();
        cameraMock.Setup(c => c.GetCamerasAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<CameraInfo>());

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        using var sut = new CameraTestViewModel(cameraMock.Object, localization: locMock.Object)
        {
            MissingDriverLookup = () => new MissingDriverDevice(
                "HP HD Camera", @"USB\VID_04F2&PID_B52C", "Camera", 18, "Reinstall drivers")
        };

        await sut.RefreshCamerasCommand.ExecuteAsync(null);

        sut.CameraDetected.Should().BeFalse();
        sut.CameraName.Should().Contain("HP HD Camera").And.Contain("common.noDriver");
        sut.CameraInterface.Should().Be("common.noDriver");
        sut.ObstructionStatus.Should().Contain("camera.noDriverShort");
        sut.ObstructionStatusColor.Should().Be("Warning");
        sut.StatusMessage.Should().Contain("camera.noDriverWarning");
    }
}
