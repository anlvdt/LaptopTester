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

    [Fact]
    public async Task RunGpuBenchmarkAsync_WhenWarpSoftwareDeviceOrZeroScore_RecordsFailedAndContext()
    {
        var benchMock = new Mock<IBenchmarkService>();
        benchMock.Setup(b => b.RunGpuBenchmarkAsync(It.IsAny<IProgress<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GpuBenchmarkResult(
                Score: 800, MaxTempC: 68.0, Rating: "Poor",
                GpuName: "Microsoft Basic Render Driver", IsWarpDevice: true));

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        TestResultsStore.Instance.ClearAll();
        try
        {
            using var sut = new BenchmarkViewModel(benchMock.Object, null, null, locMock.Object);
            await sut.RunGpuBenchmarkCommand.ExecuteAsync(null);

            var gpuResult = TestResultsStore.Instance.GetResult(TestNames.GPUBenchmark);
            gpuResult.Should().NotBeNull();
            gpuResult!.Status.Should().Be(TestStatus.Failed);
            var ctx = TestResultsStore.Instance.GetContextSnapshot();
            ctx.PeakCpuTempC.Should().Be(68.0);
            ctx.IsOnAcPower.Should().NotBeNull();
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public async Task RunCpuBenchmarkAsync_ZeroScoreRecordsFailed_AndOverheatingOrLowRefRecordsWarning()
    {
        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        // 1) Score <= 0 -> Failed
        var zeroBench = new Mock<IBenchmarkService>();
        zeroBench.Setup(b => b.RunCpuBenchmarkAsync(It.IsAny<IProgress<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CpuBenchmarkResult(0, 0, 55.0, 2400.0, "Poor"));

        TestResultsStore.Instance.ClearAll();
        try
        {
            using var sutZero = new BenchmarkViewModel(zeroBench.Object, null, null, locMock.Object);
            await sutZero.RunCpuBenchmarkCommand.ExecuteAsync(null);
            TestResultsStore.Instance.GetResult(TestNames.CPUBenchmark)!.Status.Should().Be(TestStatus.Failed);
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }

        // 2) Overheating (> 90C) -> Warning + PeakCpuTempC recorded
        var hotBench = new Mock<IBenchmarkService>();
        hotBench.Setup(b => b.RunCpuBenchmarkAsync(It.IsAny<IProgress<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CpuBenchmarkResult(2200, 12000, 95.0, 3800.0, "Good"));

        TestResultsStore.Instance.ClearAll();
        try
        {
            using var sutHot = new BenchmarkViewModel(hotBench.Object, null, null, locMock.Object);
            await sutHot.RunCpuBenchmarkCommand.ExecuteAsync(null);
            sutHot.IsOverheating.Should().BeTrue();
            TestResultsStore.Instance.GetResult(TestNames.CPUBenchmark)!.Status.Should().Be(TestStatus.Warning);
            TestResultsStore.Instance.GetContextSnapshot().PeakCpuTempC.Should().Be(95.0);
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }

        // 3) < 70% reference score warning -> Warning
        var slowBench = new Mock<IBenchmarkService>();
        slowBench.Setup(b => b.RunCpuBenchmarkAsync(It.IsAny<IProgress<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CpuBenchmarkResult(1200, 5000, 70.0, 2200.0, "Average"));

        var refMock = new Mock<IBenchmarkReferenceService>();
        refMock.Setup(r => r.CompareBenchmark(It.IsAny<BenchmarkTestResult>()))
            .Returns(new BenchmarkComparison(
                null, null, 55.0, 50.0, 0, "Mid",
                new List<string>(), new List<string> { "CPU below 70% expected score" }));

        TestResultsStore.Instance.ClearAll();
        try
        {
            using var sutSlow = new BenchmarkViewModel(slowBench.Object, null, null, locMock.Object, referenceService: refMock.Object);
            await sutSlow.RunCpuBenchmarkCommand.ExecuteAsync(null);
            TestResultsStore.Instance.GetResult(TestNames.CPUBenchmark)!.Status.Should().Be(TestStatus.Warning);
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public async Task RunAllBenchmarksAsync_CoolGpuPhaseNotMarkedWarningAfterCpuOverheated()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var benchMock = new Mock<IBenchmarkService>();
            benchMock.Setup(b => b.RunCpuBenchmarkAsync(It.IsAny<IProgress<int>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new CpuBenchmarkResult(2500, 14000, MaxTempC: 95.0, AvgClockMHz: 4000.0, "Excellent"));
            benchMock.Setup(b => b.RunGpuBenchmarkAsync(It.IsAny<IProgress<int>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new GpuBenchmarkResult(
                    Score: 5500, MaxTempC: 65.0, Rating: "Excellent",
                    GpuName: "NVIDIA GeForce RTX 4060", IsWarpDevice: false));
            benchMock.Setup(b => b.RunMemoryBenchmarkAsync(It.IsAny<IProgress<int>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new MemoryBenchmarkResult(38000, 36000, 34000, 62.0, "Excellent"));

            var refMock = new Mock<IBenchmarkReferenceService>();
            refMock.Setup(r => r.CompareBenchmark(It.IsAny<BenchmarkTestResult>()))
                .Returns(new BenchmarkComparison(
                    null, null, 95.0, 95.0, 95.0, "High-End",
                    new List<string> { "Gaming" }, new List<string>()));

            var locMock = new Mock<ILocalizationService>();
            locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

            using var sut = new BenchmarkViewModel(
                benchMock.Object,
                hardwareService: null,
                advisorService: null,
                localization: locMock.Object,
                referenceService: refMock.Object);

            await sut.RunAllBenchmarksCommand.ExecuteAsync(null);

            sut.IsOverheating.Should().BeFalse();
            TestResultsStore.Instance.GetResult(TestNames.CPUBenchmark)!.Status.Should().Be(TestStatus.Warning);
            TestResultsStore.Instance.GetResult(TestNames.GPUBenchmark)!.Status.Should().Be(TestStatus.Passed);
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }
}
