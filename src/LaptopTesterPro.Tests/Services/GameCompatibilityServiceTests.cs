using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class GameCompatibilityServiceTests
{
    private static GameCompatibilityService CreateSut() => new(new LocalizationService());

    [Fact]
    public void EvaluateAllGames_OrdersPlayableGamesBeforeNotPlayable_OnStrongHardware()
    {
        var sut = CreateSut();
        var results = sut.EvaluateAllGames(cpuScore: 35000, gpuScore: 22000, ramGB: 32, storageGB: 1000);

        results.Should().NotBeEmpty();
        ((int)results.First().Playability).Should().BeGreaterThanOrEqualTo((int)GamePlayability.Good);
        results.Select(r => (int)r.Playability).Should().BeInDescendingOrder();
    }

    [Fact]
    public void EvaluateGame_WeakGpuFailsPlayabilityEvenWithHighCpuAndRam()
    {
        var sut = CreateSut();
        var game = new GameRequirement
        {
            GameId = "test-aaa",
            Name = "Test AAA",
            Category = "AAA",
            Icon = "",
            MinCpuScore = 5000, RecCpuScore = 10000, HighCpuScore = 20000,
            MinGpuScore = 8000, RecGpuScore = 14000, HighGpuScore = 20000,
            MinRamGB = 8, RecRamGB = 16, HighRamGB = 32,
            MinStorageGB = 50,
            Popularity = 10,
            Notes = "Heavy GPU"
        };

        var result = sut.EvaluateGame(game, cpuScore: 30000, gpuScore: 2000, ramGB: 32, storageGB: 512);

        result.MeetsCpu.Should().BeTrue();
        result.MeetsRam.Should().BeTrue();
        result.MeetsGpu.Should().BeFalse();
        result.Playability.Should().Be(GamePlayability.NotPlayable);
        result.EstimatedFps.Should().Be("< 20 FPS");
    }

    [Fact]
    public void GetPlayableGames_ExcludesNotPlayableAndBarelyPlayable()
    {
        var sut = CreateSut();
        var playable = sut.GetPlayableGames(cpuScore: 18000, gpuScore: 12000, ramGB: 16, storageGB: 512);

        playable.Should().NotBeEmpty();
        playable.Should().OnlyContain(g => g.Playability >= GamePlayability.Playable);
    }

    [Fact]
    public void EstimateCpuAndGpuScore_RankNewerAndDiscreteHardwareHigherThanIntegrated()
    {
        var sut = CreateSut();

        sut.EstimateCpuScore("Intel Core Ultra 7 155H").Should().BeGreaterThan(sut.EstimateCpuScore("Intel Core i3"));
        sut.EstimateCpuScore("").Should().Be(3000);

        sut.EstimateGpuScore("NVIDIA GeForce RTX 4070").Should().BeGreaterThan(sut.EstimateGpuScore("RTX 3050"));
        sut.EstimateGpuScore("AMD Radeon 780M").Should().BeGreaterThan(sut.EstimateGpuScore("Intel UHD Graphics"));
        sut.EstimateGpuScore("").Should().Be(2000);
    }
}
