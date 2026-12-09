using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class CameraTestServiceTests
{
    private static CameraRawFrame CreateSolidBgraFrame(int width, int height, byte b, byte g, byte r)
    {
        int stride = width * 4;
        var pixels = new byte[stride * height];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = b;
            pixels[i + 1] = g;
            pixels[i + 2] = r;
            pixels[i + 3] = 0xFF;
        }
        return new CameraRawFrame(pixels, width, height, stride);
    }

    private static CameraRawFrame CreateCheckerboardBgraFrame(int width, int height, int blockSize, byte low, byte high)
    {
        int stride = width * 4;
        var pixels = new byte[stride * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                bool isHigh = ((x / blockSize) + (y / blockSize)) % 2 == 0;
                byte val = isHigh ? high : low;
                int i = y * stride + x * 4;
                pixels[i] = val;
                pixels[i + 1] = val;
                pixels[i + 2] = val;
                pixels[i + 3] = 0xFF;
            }
        }
        return new CameraRawFrame(pixels, width, height, stride);
    }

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
    public async Task GetCamerasAsync_NeverReturnsFabricatedDefaultPlaceholder()
    {
        using var sut = new CameraTestService();
        var cameras = await sut.GetCamerasAsync();

        cameras.Should().NotContain(c => c.DeviceName == "Camera 0 (Default)");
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

    [Fact]
    public void CalculateBrightness_PureBgraFrames_ReturnsExpectedLuma()
    {
        var black = CreateSolidBgraFrame(16, 16, 0, 0, 0);
        var white = CreateSolidBgraFrame(16, 16, 255, 255, 255);
        var gray = CreateSolidBgraFrame(16, 16, 128, 128, 128);

        CameraTestService.CalculateBrightness(black.BgraPixels, black.Width, black.Height, black.Stride).Should().Be(0.0);
        CameraTestService.CalculateBrightness(white.BgraPixels, white.Width, white.Height, white.Stride).Should().Be(255.0);
        CameraTestService.CalculateBrightness(gray.BgraPixels, gray.Width, gray.Height, gray.Stride).Should().BeApproximately(128.0, 1.0);
    }

    [Fact]
    public void CalculateContrastStdDev_UniformVsHighContrast_DistinguishesProperly()
    {
        var uniform = CreateSolidBgraFrame(16, 16, 100, 100, 100);
        double uniformMean = CameraTestService.CalculateBrightness(uniform.BgraPixels, uniform.Width, uniform.Height, uniform.Stride);
        CameraTestService.CalculateContrastStdDev(uniform.BgraPixels, uniform.Width, uniform.Height, uniform.Stride, uniformMean)
            .Should().Be(0.0);

        var checker = CreateCheckerboardBgraFrame(16, 16, 4, 0, 200);
        double checkerMean = CameraTestService.CalculateBrightness(checker.BgraPixels, checker.Width, checker.Height, checker.Stride);
        CameraTestService.CalculateContrastStdDev(checker.BgraPixels, checker.Width, checker.Height, checker.Stride, checkerMean)
            .Should().BeApproximately(100.0, 1.0);
    }

    [Fact]
    public void CalculateLaplacianVariance_SharpCheckerboardSignificantlyExceedsUniform()
    {
        var uniform = CreateSolidBgraFrame(32, 32, 120, 120, 120);
        var sharp = CreateCheckerboardBgraFrame(32, 32, 2, 20, 220);

        double uniformVar = CameraTestService.CalculateLaplacianVariance(uniform.BgraPixels, uniform.Width, uniform.Height, uniform.Stride);
        double sharpVar = CameraTestService.CalculateLaplacianVariance(sharp.BgraPixels, sharp.Width, sharp.Height, sharp.Stride);

        uniformVar.Should().Be(0.0);
        sharpVar.Should().BeGreaterThan(1000.0);
    }

    [Fact]
    public async Task AnalyzeFrameForObstruction_DetectsCoveredLensAndAvoidsFalsePositives()
    {
        using var sut = new CameraTestService();

        var pitchBlack = CreateSolidBgraFrame(32, 32, 1, 1, 1);
        var darkUniform = CreateSolidBgraFrame(32, 32, 5, 5, 5);
        var dimTextured = CreateCheckerboardBgraFrame(32, 32, 4, 0, 14);
        var normalLit = CreateCheckerboardBgraFrame(32, 32, 4, 80, 180);

        sut.AnalyzeFrameForObstruction(pitchBlack).Should().BeTrue();
        sut.AnalyzeFrameForObstruction(darkUniform).Should().BeTrue();
        sut.AnalyzeFrameForObstruction(dimTextured).Should().BeFalse();
        sut.AnalyzeFrameForObstruction(normalLit).Should().BeFalse();

        var bmpBlack = CameraTestService.EncodeBgraToBmp(pitchBlack.BgraPixels, pitchBlack.Width, pitchBlack.Height, pitchBlack.Stride);
        var bmpLit = CameraTestService.EncodeBgraToBmp(normalLit.BgraPixels, normalLit.Width, normalLit.Height, normalLit.Stride);

        (await sut.AnalyzeFrameForObstructionAsync(bmpBlack)).Should().BeTrue();
        (await sut.AnalyzeFrameForObstructionAsync(bmpLit)).Should().BeFalse();
    }

    [Fact]
    public async Task AnalyzeFrameQuality_BmpRoundTrip_ScoresSharpnessNoiseAndBrightness()
    {
        using var sut = new CameraTestService();

        var sharp = CreateCheckerboardBgraFrame(64, 64, 2, 40, 210);
        var blurry = CreateSolidBgraFrame(64, 64, 125, 125, 125);

        var sharpBmp = CameraTestService.EncodeBgraToBmp(sharp.BgraPixels, sharp.Width, sharp.Height, sharp.Stride);
        var blurryBmp = CameraTestService.EncodeBgraToBmp(blurry.BgraPixels, blurry.Width, blurry.Height, blurry.Stride);

        var sharpQuality = await sut.AnalyzeFrameQualityAsync(sharpBmp);
        var blurryQuality = await sut.AnalyzeFrameQualityAsync(blurryBmp);

        sharpQuality.Sharpness.Should().BeGreaterThan(blurryQuality.Sharpness);
        sharpQuality.Brightness.Should().BeInRange(110.0, 140.0);
        blurryQuality.Sharpness.Should().Be(0.0);
        blurryQuality.Noise.Should().Be(0.0);
        blurryQuality.Brightness.Should().BeApproximately(125.0, 1.0);
    }

    [Fact]
    public void EncodeAndDecodeBmp_PreservesDimensionsAndPixelValues()
    {
        var frame = CreateCheckerboardBgraFrame(24, 16, 3, 35, 225);
        var bmp = CameraTestService.EncodeBgraToBmp(frame.BgraPixels, frame.Width, frame.Height, frame.Stride);

        bool decoded = CameraTestService.TryDecodeBmpToBgra(bmp, out var decodedPixels, out int w, out int h);

        decoded.Should().BeTrue();
        w.Should().Be(24);
        h.Should().Be(16);
        decodedPixels.Should().Equal(frame.BgraPixels);
    }

    [Fact]
    public void CoreAssembly_DoesNotReferenceOpenCvHardwareInfoWinFormsOrWpfMedia()
    {
        var referencedAssemblies = typeof(CameraTestService).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name)
            .ToList();

        referencedAssemblies.Should().NotContain(name =>
            name != null && (
                name.Contains("OpenCvSharp", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Hardware.Info", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Windows.Forms", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("PresentationCore", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("PresentationFramework", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void IsValidLock2DPitch_RejectsZeroAndUndersizedPitches_AndHandlesNegativePitchesSafely()
    {
        CameraTestService.IsValidLock2DPitch(0, 640).Should().BeFalse();
        CameraTestService.IsValidLock2DPitch(640 * 4 - 1, 640).Should().BeFalse();
        CameraTestService.IsValidLock2DPitch(-(640 * 4 - 1), 640).Should().BeFalse();
        CameraTestService.IsValidLock2DPitch(640 * 4, 0).Should().BeFalse();

        CameraTestService.IsValidLock2DPitch(640 * 4, 640).Should().BeTrue();
        CameraTestService.IsValidLock2DPitch(-(640 * 4), 640).Should().BeTrue();
        CameraTestService.IsValidLock2DPitch(640 * 4 + 64, 640).Should().BeTrue();

        var act = () => CameraTestService.IsValidLock2DPitch(int.MinValue, 1);
        act.Should().NotThrow<OverflowException>();
    }
}
