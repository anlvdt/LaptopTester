using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

[Collection("TestResultsStore")]
public class AntiFakeViewModelTests
{
    private static HardwareReport MakeReport() => new(
        new SystemInfo("Dell", "XPS 13", "SN123", "1.0", "Win11"),
        new CpuInfo("Core i7-1360P", "Intel", 12, 16, 5000, "x64"),
        new RamInfo(16L * 1024 * 1024 * 1024, 5200, "Samsung", 2, "LPDDR5"),
        new List<GpuInfo> { new("Iris Xe", "Intel", 1024L * 1024 * 1024, "31.0") },
        new List<StorageInfo>(),
        null,
        DateTime.Now);

    [Fact]
    public async Task ScanForSpoofingAsync_WhenClean_UpdatesReportAndPassedStoreStatus()
    {
        var hwMock = new Mock<IHardwareService>();
        hwMock.Setup(h => h.GetFullReportAsync()).ReturnsAsync(MakeReport());

        var antiFakeMock = new Mock<IAntiFakeService>();
        antiFakeMock.Setup(a => a.ScanForSpoofingAsync(It.IsAny<HardwareReport>()))
            .ReturnsAsync(new AntiFakeReport(
                IsSuspicious: false,
                OverallRisk: SpoofingRisk.None,
                Indicators: new List<SpoofingIndicator>(),
                DetectedSpoofingSoftware: new List<string>(),
                SourceComparisons: new List<SourceComparison>(),
                ScanTime: DateTime.Now));

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        TestResultsStore.Instance.ClearAll();
        try
        {
            var sut = new AntiFakeViewModel(hwMock.Object, antiFakeMock.Object, locMock.Object);
            await sut.ScanForSpoofingCommand.ExecuteAsync(null);

            sut.IsScanning.Should().BeFalse();
            sut.Report.Should().NotBeNull();
            sut.Report!.IsSuspicious.Should().BeFalse();
            sut.HasNoSpoofingSoftware.Should().BeTrue();
            sut.HasNoIndicators.Should().BeTrue();
            var stored = TestResultsStore.Instance.GetResult(TestNames.AntiFake);
            stored.Should().NotBeNull();
            stored!.Status.Should().Be(TestStatus.Passed);
            stored.CrossVerification.Should().NotBeNull();
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public async Task ScanForSpoofingAsync_WhenSuspiciousHighRisk_LocalizesKeysAndSetsFailedStoreStatus()
    {
        var hwMock = new Mock<IHardwareService>();
        hwMock.Setup(h => h.GetFullReportAsync()).ReturnsAsync(MakeReport());

        var antiFakeMock = new Mock<IAntiFakeService>();
        antiFakeMock.Setup(a => a.ScanForSpoofingAsync(It.IsAny<HardwareReport>()))
            .ReturnsAsync(new AntiFakeReport(
                IsSuspicious: true,
                OverallRisk: SpoofingRisk.High,
                Indicators: new List<SpoofingIndicator>
                {
                    new("CPU", "antifake.cpuMismatch|i7|i5", "i7", "i5", SpoofingRisk.High)
                },
                DetectedSpoofingSoftware: new List<string> { "FakeTool" },
                SourceComparisons: new List<SourceComparison>(),
                ScanTime: DateTime.Now));

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) =>
            k == "antifake.cpuMismatch" ? "Expected {0} got {1}" : k);

        TestResultsStore.Instance.ClearAll();
        try
        {
            var sut = new AntiFakeViewModel(hwMock.Object, antiFakeMock.Object, locMock.Object);
            await sut.ScanForSpoofingCommand.ExecuteAsync(null);

            sut.HasNoIndicators.Should().BeFalse();
            sut.HasNoSpoofingSoftware.Should().BeFalse();
            sut.Report!.Indicators[0].Issue.Should().Be("Expected i7 got i5");
            sut.GetRiskText(SpoofingRisk.High).Should().Be("antifake.riskHigh");
            TestResultsStore.Instance.GetResult(TestNames.AntiFake)!.Status.Should().Be(TestStatus.Failed);
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }
}
