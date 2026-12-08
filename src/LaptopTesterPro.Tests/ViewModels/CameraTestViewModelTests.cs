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
}
