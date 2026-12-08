using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

[Collection("TestResultsStore")]
public class BenchmarkViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        using var sut = new BenchmarkViewModel();
        sut.Should().NotBeNull();
    }

    [Fact]
    public async Task RunCpuBenchmarkAsync_UpdatesScoresAndParsesAiSectionsHeadless()
    {
        var benchMock = new Mock<IBenchmarkService>();
        benchMock.Setup(b => b.RunCpuBenchmarkAsync(It.IsAny<IProgress<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CpuBenchmarkResult(1850, 12400, 74.0, 4100.0, "Excellent"));

        var hwMock = new Mock<IHardwareService>();
        hwMock.Setup(h => h.GetCpuInfoAsync()).ReturnsAsync(new CpuInfo("Core i7", "Intel", 8, 16, 4500, "x64"));
        hwMock.Setup(h => h.GetGpuInfoAsync()).ReturnsAsync(new List<GpuInfo>());
        hwMock.Setup(h => h.GetRamInfoAsync()).ReturnsAsync(new RamInfo(16L * 1024 * 1024 * 1024, 4800, "Samsung", 2, "DDR5"));

        var aiMock = new Mock<IAIAdvisorService>();
        aiMock.Setup(a => a.IsConfigured).Returns(true);
        aiMock.Setup(a => a.AnalyzeBenchmarkAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<double>(),
                It.IsAny<double>(), It.IsAny<double>(), It.IsAny<double>()))
            .ReturnsAsync(new AIAnalysisResult
            {
                Success = true,
                RawResponse = "[CPU]\nStrong single core\n[RAM]\nFast DDR5"
            });

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        TestResultsStore.Instance.ClearAll();
        try
        {
            using var sut = new BenchmarkViewModel(
                benchMock.Object,
                hwMock.Object,
                advisorService: null,
                localization: locMock.Object,
                aiAdvisorService: aiMock.Object);

            await sut.RunCpuBenchmarkCommand.ExecuteAsync(null);
            await Task.Delay(50);

            sut.SingleCoreScore.Should().Be(1850);
            sut.MultiCoreScore.Should().Be(12400);
            sut.HasResult.Should().BeTrue();
            sut.IsTesting.Should().BeFalse();
            sut.HasAiSections.Should().BeTrue();
            sut.AiSections.Should().HaveCount(2);
            sut.AiSections[0].Title.Should().Be("CPU");
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public async Task StopBenchmark_CancelsRunningBenchmarkAndStopsTimer()
    {
        var tcs = new TaskCompletionSource<CpuBenchmarkResult>();
        var benchMock = new Mock<IBenchmarkService>();
        benchMock.Setup(b => b.RunCpuBenchmarkAsync(It.IsAny<IProgress<int>>(), It.IsAny<CancellationToken>()))
            .Returns((IProgress<int> _, CancellationToken ct) =>
            {
                ct.Register(() => tcs.TrySetCanceled(ct));
                return tcs.Task;
            });

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        using var sut = new BenchmarkViewModel(benchMock.Object, null, null, locMock.Object);
        var runTask = sut.RunCpuBenchmarkCommand.ExecuteAsync(null);
        sut.IsTesting.Should().BeTrue();

        sut.StopBenchmarkCommand.Execute(null);
        await runTask;

        sut.IsTesting.Should().BeFalse();
        sut.StatusMessage.Should().Be("benchmark.stopped");
        sut.Dispose();
        sut.Dispose();
    }

    [Fact]
    public async Task LoadHardwareInfoAsync_OmitsUnknownTypeAndZeroSpeed()
    {
        var hwMock = new Mock<IHardwareService>();
        hwMock.Setup(h => h.GetCpuInfoAsync()).ReturnsAsync(new CpuInfo("VM CPU", "QEMU", 4, 4, 2500, "x64"));
        hwMock.Setup(h => h.GetGpuInfoAsync()).ReturnsAsync(new List<GpuInfo>());
        hwMock.Setup(h => h.GetRamInfoAsync()).ReturnsAsync(new RamInfo(16L * 1024 * 1024 * 1024, 0, "Unknown", 0, "Unknown"));

        using var sut = new BenchmarkViewModel(null, hwMock.Object, advisorService: null, localization: null);
        await Task.Delay(100);

        sut.MemoryInfo.Should().Be("16GB");
    }
}
