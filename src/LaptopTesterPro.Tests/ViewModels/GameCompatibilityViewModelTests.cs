using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

[Collection("TestResultsStore")]
public class GameCompatibilityViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        using var sut = new GameCompatibilityViewModel();
        sut.Should().NotBeNull();
    }

    [Fact]
    public async Task EvaluateGamesAsync_EvaluatesAndFiltersGames_AndDisposesIdempotently()
    {
        var gameMock = new Mock<IGameCompatibilityService>();
        gameMock.Setup(g => g.EstimateCpuScore(It.IsAny<string>())).Returns(12000);
        gameMock.Setup(g => g.EstimateGpuScore(It.IsAny<string>())).Returns(8000);
        gameMock.Setup(g => g.EvaluateAllGames(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>()))
            .Returns(new List<GameCompatibilityResult>
            {
                new() { GameId = "val", GameName = "Valorant", Category = "FPS", Playability = GamePlayability.Excellent, EstimatedFps = "120+ FPS" },
                new() { GameId = "lol", GameName = "LoL", Category = "MOBA", Playability = GamePlayability.Playable, EstimatedFps = "60 FPS" }
            });

        var hwMock = new Mock<IHardwareService>();
        hwMock.Setup(h => h.GetCpuInfoAsync()).ReturnsAsync(new CpuInfo("Core i5", "Intel", 4, 8, 3800, "x64"));
        hwMock.Setup(h => h.GetGpuInfoAsync()).ReturnsAsync(new List<GpuInfo> { new("RTX 3050", "NVIDIA", 4L * 1024 * 1024 * 1024, "1.0") });
        hwMock.Setup(h => h.GetRamInfoAsync()).ReturnsAsync(new RamInfo(16L * 1024 * 1024 * 1024, 3200, "Samsung", 2, "DDR4"));

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        using var sut = new GameCompatibilityViewModel(gameMock.Object, hwMock.Object, locMock.Object);
        await Task.Delay(50);

        await sut.EvaluateGamesCommand.ExecuteAsync(null);

        sut.IsLoading.Should().BeFalse();
        sut.PlayableCount.Should().Be(2);
        sut.AllResults.Should().HaveCount(2);

        sut.FilterByCategoryCommand.Execute("FPS");
        sut.FilteredResults.Should().ContainSingle(r => r.GameName == "Valorant");

        sut.Dispose();
        sut.Dispose();
    }

    [Fact]
    public async Task EvaluateGamesAsync_BasicDisplayOrGpuDriverError_EmitsWarningWithCrossVerification()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var gameMock = new Mock<IGameCompatibilityService>();
            gameMock.Setup(g => g.EstimateCpuScore(It.IsAny<string>())).Returns(12000);
            gameMock.Setup(g => g.EstimateGpuScore(It.IsAny<string>())).Returns(200);
            gameMock.Setup(g => g.EvaluateAllGames(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>()))
                .Returns(new List<GameCompatibilityResult>());

            var locMock = new Mock<ILocalizationService>();
            locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

            // Case 1: Microsoft Basic Display Adapter
            var basicHw = new Mock<IHardwareService>();
            basicHw.Setup(h => h.GetCpuInfoAsync()).ReturnsAsync(new CpuInfo("Core i5-1235U", "Intel", 10, 12, 4400, "x64"));
            basicHw.Setup(h => h.GetGpuInfoAsync()).ReturnsAsync(new List<GpuInfo>
            {
                new("Microsoft Basic Display Adapter", "Microsoft", 0, "10.0")
            });
            basicHw.Setup(h => h.GetRamInfoAsync()).ReturnsAsync(new RamInfo(16L * 1024 * 1024 * 1024, 3200, "Samsung", 2, "DDR4"));
            basicHw.Setup(h => h.GetStorageInfoAsync()).ReturnsAsync(new List<StorageInfo>());

            using var sutBasic = new GameCompatibilityViewModel(gameMock.Object, basicHw.Object, locMock.Object);
            await sutBasic.EvaluateGamesCommand.ExecuteAsync(null);

            var basicEntry = TestResultsStore.Instance.GetResult(TestNames.GameCompat);
            basicEntry.Should().NotBeNull();
            basicEntry!.Status.Should().Be(TestStatus.Warning);
            basicEntry.CrossVerification.Should().NotBeNull();
            basicEntry.CrossVerification!.DowngradedToNeedsVerification.Should().BeTrue();

            // Case 2: Discrete GPU with Display PnP driver error in TestResultsStore context
            TestResultsStore.Instance.ClearAll();
            TestResultsStore.Instance.UpdateContext(ctx =>
            {
                ctx.Drivers = new DriverHealthReport(100, 1, 80, "Fair",
                    new[] { new DriverDeviceIssue("NVIDIA GeForce RTX 3050", "PCI\\GPU", "Display", "NVIDIA", "nvlddmkm", "Error", 43, "Stopped") },
                    DateTime.Now, null);
            });

            var errHw = new Mock<IHardwareService>();
            errHw.Setup(h => h.GetCpuInfoAsync()).ReturnsAsync(new CpuInfo("Core i5-1235U", "Intel", 10, 12, 4400, "x64"));
            errHw.Setup(h => h.GetGpuInfoAsync()).ReturnsAsync(new List<GpuInfo>
            {
                new("NVIDIA GeForce RTX 3050", "NVIDIA", 4L * 1024 * 1024 * 1024, "31.0")
            });
            errHw.Setup(h => h.GetRamInfoAsync()).ReturnsAsync(new RamInfo(16L * 1024 * 1024 * 1024, 3200, "Samsung", 2, "DDR4"));
            errHw.Setup(h => h.GetStorageInfoAsync()).ReturnsAsync(new List<StorageInfo>());

            using var sutErr = new GameCompatibilityViewModel(gameMock.Object, errHw.Object, locMock.Object);
            await sutErr.EvaluateGamesCommand.ExecuteAsync(null);

            var errEntry = TestResultsStore.Instance.GetResult(TestNames.GameCompat);
            errEntry.Should().NotBeNull();
            errEntry!.Status.Should().Be(TestStatus.Warning);
            errEntry.CrossVerification.Should().NotBeNull();
            errEntry.CrossVerification!.Sources.Should().Contain(s =>
                s.SourceName == "PnP Driver Check" && s.Status == "Error" && s.ValueSummary.Contains("Code 43"));
            errEntry.Details.Should().Contain("Code 43");
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }
}
