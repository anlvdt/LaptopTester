using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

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
}
