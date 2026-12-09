using FluentAssertions;
using LaptopTesterPro.Core.Services;
using System.Globalization;
using System.Reflection;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class StorageTestServiceTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new StorageTestService();
        sut.Should().NotBeNull();
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("vi-VN")]
    [InlineData("de-DE")]
    public void ParseDiskSpdXml_IsInvariantAcrossLocales(string cultureName)
    {
        const string xml = """
            <Results><TimeSpan><TestTimeSeconds>8.50</TestTimeSeconds><Thread><Target>
            <ReadBytes>8912896</ReadBytes><WriteBytes>4456448</WriteBytes>
            <ReadCount>850</ReadCount><WriteCount>425</WriteCount>
            </Target></Thread></TimeSpan></Results>
            """;
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            var method = typeof(DiskSpdHelper).GetMethod(
                "ParseDiskSpdXml", BindingFlags.Static | BindingFlags.NonPublic)!;
            var result = method.Invoke(null, new object[] { xml })!;
            var read = (double)result.GetType().GetProperty("ReadMBps")!.GetValue(result)!;

            read.Should().BeApproximately(1, 0.000001);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Fact]
    public void DiskSpdHelper_BuildCommandArgs_SeparatesReadW0AndWriteW100Passes()
    {
        var (seqW, seqR, randW, randR) = DiskSpdHelper.BuildCommandArgs(@"C:\Temp\test.dat", 5);

        seqW.Should().Contain("-w100").And.NotContain("-w0");
        seqR.Should().Contain("-w0").And.NotContain("-w100");
        randW.Should().Contain("-w100").And.Contain("-r");
        randR.Should().Contain("-w0").And.Contain("-r");
    }

    [Fact]
    public async Task RunUnbufferedFallbackInDirectoryAsync_CompletesWithValidMetricsAndCleansUp()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ltp-storage-bench-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var result = await StorageTestService.RunUnbufferedFallbackInDirectoryAsync(
                tempDir, "C:", testSizeBytes: 2 * 1024 * 1024, CancellationToken.None);

            result.DriveLetter.Should().Be("C:");
            result.ReadMBps.Should().BeGreaterThan(0);
            result.WriteMBps.Should().BeGreaterThan(0);
            result.RandomReadIOPS.Should().BeGreaterThan(0);
            result.RandomWriteIOPS.Should().BeGreaterThan(0);
            Directory.GetFiles(tempDir).Should().BeEmpty();
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Theory]
    [InlineData(10L * 1024 * 1024, 0)]                    // < 16 MB -> reject cleanly (0)
    [InlineData(40L * 1024 * 1024, 20 * 1024 * 1024)]     // < 50 MB -> clamped to <= AvailableFreeSpace / 2
    [InlineData(120L * 1024 * 1024, 60 * 1024 * 1024)]    // < 160 MB -> clamped to <= AvailableFreeSpace / 2
    [InlineData(512L * 1024 * 1024, 128 * 1024 * 1024)]   // >= 160 MB -> full 128 MB default
    public void ComputeSafeFallbackTestSizeBytes_ClampsSafelyForLowFreeSpace(long availableBytes, int expectedBytes)
    {
        StorageTestService.ComputeSafeFallbackTestSizeBytes(availableBytes).Should().Be(expectedBytes);
    }

    [Fact]
    public void IsUnbufferedFallbackRetryableIOException_AllowsParameterErrorsAndRejectsDiskFull()
    {
        var invalidParam = new IOException("Invalid parameter") { HResult = unchecked((int)0x80070057) };
        var invalidFunc = new IOException("Invalid function") { HResult = unchecked((int)0x80070001) };
        var notSupported = new IOException("Not supported") { HResult = unchecked((int)0x80070032) };
        var diskFull = new IOException("There is not enough space on the disk.") { HResult = unchecked((int)0x80070070) };
        var handleDiskFull = new IOException("Disk full") { HResult = unchecked((int)0x80070027) };

        StorageTestService.IsUnbufferedFallbackRetryableIOException(invalidParam).Should().BeTrue();
        StorageTestService.IsUnbufferedFallbackRetryableIOException(invalidFunc).Should().BeTrue();
        StorageTestService.IsUnbufferedFallbackRetryableIOException(notSupported).Should().BeTrue();
        StorageTestService.IsUnbufferedFallbackRetryableIOException(diskFull).Should().BeFalse();
        StorageTestService.IsUnbufferedFallbackRetryableIOException(handleDiskFull).Should().BeFalse();
    }
}
