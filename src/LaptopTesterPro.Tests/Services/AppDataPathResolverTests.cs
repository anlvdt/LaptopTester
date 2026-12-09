using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class AppDataPathResolverTests
{
    [Fact]
    public void PrefersPortableExeDataAndReports_WhenExeDirectoryIsWritable()
    {
        var exeDir = @"E:\LaptopTester";
        var localAppData = @"C:\Users\Shop\AppData\Local";
        var tempDir = @"X:\Windows\Temp";

        var sut = new AppDataPathResolver(
            exeDirectory: exeDir,
            localAppDataDirectory: localAppData,
            tempDirectory: tempDir,
            writabilityProbe: _ => true);

        sut.IsReadOnlyMode.Should().BeFalse();
        sut.GetWritableDataDirectory().Should().Be(Path.Combine(exeDir, "Data"));
        sut.GetSettingsFilePath().Should().Be(Path.Combine(exeDir, "Data", "settings.json"));
        sut.GetHistoryDirectory().Should().Be(Path.Combine(exeDir, "Data", "History"));
        sut.GetLogsDirectory().Should().Be(Path.Combine(exeDir, "logs"));
        sut.GetReportsDirectory().Should().Be(Path.Combine(exeDir, "Reports"));
    }

    [Fact]
    public void FallsBackToLocalAppData_WhenExeDirectoryIsReadOnly()
    {
        var exeDir = @"C:\Program Files\LaptopTester";
        var localAppData = @"C:\Users\Shop\AppData\Local";
        var tempDir = @"C:\Windows\Temp";

        var sut = new AppDataPathResolver(
            exeDirectory: exeDir,
            localAppDataDirectory: localAppData,
            tempDirectory: tempDir,
            writabilityProbe: dir => dir.StartsWith(localAppData, StringComparison.OrdinalIgnoreCase));

        sut.IsReadOnlyMode.Should().BeFalse();
        sut.GetWritableDataDirectory().Should().Be(Path.Combine(localAppData, "LaptopTesterPro"));
        sut.GetSettingsFilePath().Should().Be(Path.Combine(localAppData, "LaptopTesterPro", "settings.json"));
        sut.GetHistoryDirectory().Should().Be(Path.Combine(localAppData, "LaptopTesterPro", "History"));
        sut.GetLogsDirectory().Should().Be(Path.Combine(localAppData, "LaptopTesterPro", "logs"));
        sut.GetReportsDirectory().Should().Be(Path.Combine(localAppData, "LaptopTesterPro", "Reports"));
    }

    [Fact]
    public void FallsBackToTempRamDisk_WhenExeAndLocalAppDataAreReadOnly()
    {
        var exeDir = @"D:\RescueISO";
        var localAppData = @"X:\Windows\System32\config\systemprofile\AppData\Local";
        var tempDir = @"X:\Windows\Temp";

        var sut = new AppDataPathResolver(
            exeDirectory: exeDir,
            localAppDataDirectory: localAppData,
            tempDirectory: tempDir,
            writabilityProbe: dir => dir.StartsWith(tempDir, StringComparison.OrdinalIgnoreCase));

        sut.IsReadOnlyMode.Should().BeFalse();
        sut.GetWritableDataDirectory().Should().Be(Path.Combine(tempDir, "LaptopTesterPro"));
        sut.GetReportsDirectory().Should().Be(Path.Combine(tempDir, "LaptopTesterPro", "Reports"));
    }

    [Fact]
    public void EntersReadOnlyModeSafely_WhenAllTargetsAreUnwritable()
    {
        var sut = new AppDataPathResolver(
            exeDirectory: @"D:\ReadOnlyIso",
            localAppDataDirectory: @"Z:\Locked",
            tempDirectory: @"Z:\LockedTemp",
            writabilityProbe: _ => false);

        sut.IsReadOnlyMode.Should().BeTrue();
        sut.GetWritableDataDirectory().Should().BeEmpty();
        sut.GetSettingsFilePath().Should().BeEmpty();
        sut.GetHistoryDirectory().Should().BeEmpty();
        sut.GetLogsDirectory().Should().BeEmpty();
        sut.GetReportsDirectory().Should().BeEmpty();
    }

    [Fact]
    public void RealWriteProbe_CreatesDirectoriesAndCleansUpProbeFile()
    {
        var root = Path.Combine(Path.GetTempPath(), "ltp-path-probe-" + Guid.NewGuid().ToString("N"));
        var exeDir = Path.Combine(root, "PortableUsb");
        Directory.CreateDirectory(exeDir);
        try
        {
            var sut = new AppDataPathResolver(
                exeDirectory: exeDir,
                localAppDataDirectory: Path.Combine(root, "Local"),
                tempDirectory: Path.Combine(root, "Temp"));

            var dataDir = sut.GetWritableDataDirectory();
            var reportsDir = sut.GetReportsDirectory();
            var logsDir = sut.GetLogsDirectory();
            var historyDir = sut.GetHistoryDirectory();

            sut.IsReadOnlyMode.Should().BeFalse();
            dataDir.Should().Be(Path.Combine(exeDir, "Data"));
            reportsDir.Should().Be(Path.Combine(exeDir, "Reports"));
            Directory.Exists(dataDir).Should().BeTrue();
            Directory.Exists(reportsDir).Should().BeTrue();
            Directory.Exists(logsDir).Should().BeTrue();
            Directory.Exists(historyDir).Should().BeTrue();

            Directory.GetFiles(dataDir, ".write_probe*").Should().BeEmpty();
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }
}
