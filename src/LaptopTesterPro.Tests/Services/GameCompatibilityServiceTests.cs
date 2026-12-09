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

    [Fact]
    public void EstimateGpuScore_MatchesIntelUhd620AndHd630Accurately()
    {
        var sut = CreateSut();

        var uhd770 = sut.EstimateGpuScore("Intel(R) UHD Graphics 770");
        var uhd620 = sut.EstimateGpuScore("Intel(R) UHD Graphics 620");
        var hd630 = sut.EstimateGpuScore("Intel(R) HD Graphics 630");
        var hd520 = sut.EstimateGpuScore("Intel(R) HD Graphics 520");

        uhd770.Should().Be(1200);
        uhd620.Should().Be(1000);
        hd630.Should().Be(600);
        hd520.Should().Be(400);
        uhd620.Should().BeGreaterThan(hd630);
    }
}
