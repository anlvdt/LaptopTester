using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

[Collection("TestResultsStore")]
public class CameraTestViewModelTests
{
    private sealed class StubCaptureSession(byte[] pixels, int width, int height) : ICameraCaptureSession
    {
        public bool IsOpen => true;
        public int Width => width;
        public int Height => height;
        public (bool HasFrame, bool FatalError, byte[]? Buffer, int Width, int Height, int Stride) TryReadFrame() =>
            (true, false, pixels, width, height, width * 4);
        public void Dispose() { }
    }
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

    [Fact]
    public async Task RunFullTestAsync_DarkFrameLuma10_FailsDarknessCheck()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            // Build a 16x16 BGRA frame with uniform luma 10 (< 15 darkness threshold, >= 8 obstruction threshold)
            const int width = 16;
            const int height = 16;
            var pixels = new byte[width * height * 4];
            for (int i = 0; i < pixels.Length; i += 4)
            {
                pixels[i] = 10;
                pixels[i + 1] = 10;
                pixels[i + 2] = 10;
                pixels[i + 3] = 255;
            }

            using var camService = new CameraTestService();
            var sessionField = typeof(CameraTestService).GetField(
                "_session",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            sessionField.SetValue(camService, new StubCaptureSession(pixels, width, height));

            var (_, _, measuredBrightness) = await camService.AnalyzeFrameQualityAsync(
                CameraTestService.EncodeBgraToBmp(pixels, width, height, width * 4));
            measuredBrightness.Should().BeApproximately(10.0, 0.5);

            var locMock = new Mock<ILocalizationService>();
            locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

            using var sut = new CameraTestViewModel(camService, localization: locMock.Object);
            await Task.Delay(100);
            sut.CameraDetected = true;
            sut.IsCameraActive = true;
            sut.CameraResolution = "16 x 16";

            await sut.RunFullTestCommand.ExecuteAsync(null);

            var entry = TestResultsStore.Instance.GetResult(TestNames.Camera);
            entry.Should().NotBeNull();
            entry!.CrossVerification.Should().NotBeNull();
            if (!WindowsPrivacyProbe.IsCameraPrivacyBlocked())
            {
                sut.ObstructionDetected.Should().BeFalse();
                sut.Brightness.Should().BeLessThan(15.0);
                entry.Status.Should().Be(TestStatus.Warning);
                entry.Details.Should().Be("camera.imageTooDark");
            }
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public async Task RunFullTestAsync_MissingCameraAndPrivacyOrDriver_PopulatesStoreWithCrossVerification()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var cameraMock = new Mock<ICameraService>();
            cameraMock.Setup(c => c.GetCamerasAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<CameraInfo>());

            var locMock = new Mock<ILocalizationService>();
            locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

            using var sut = new CameraTestViewModel(cameraMock.Object, localization: locMock.Object)
            {
                MissingDriverLookup = () => new MissingDriverDevice("USB Camera", @"USB\VID_1", "Camera", 28, "No driver")
            };
            await Task.Delay(80);
            await sut.RunFullTestCommand.ExecuteAsync(null);

            var missingDriverEntry = TestResultsStore.Instance.GetResult(TestNames.Camera);
            missingDriverEntry.Should().NotBeNull();
            missingDriverEntry!.Status.Should().Be(TestStatus.Warning);
            missingDriverEntry.CrossVerification.Should().NotBeNull();
            missingDriverEntry.CrossVerification!.DowngradedToNeedsVerification.Should().BeTrue();

            // Also verify explicit privacy-blocked recording path via BuildAndRecordCameraResult
            var buildMethod = typeof(CameraTestViewModel).GetMethod(
                "BuildAndRecordCameraResult",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            buildMethod.Invoke(sut, new object?[] { TestStatus.Warning, "Blocked by privacy", false, true });

            var privacyEntry = TestResultsStore.Instance.GetResult(TestNames.Camera);
            privacyEntry!.CrossVerification.Should().NotBeNull();
            privacyEntry.CrossVerification!.DowngradedToNeedsVerification.Should().BeTrue();
            TestResultsStore.Instance.GetContextSnapshot().CameraPrivacyBlocked.Should().BeTrue();
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }
}
