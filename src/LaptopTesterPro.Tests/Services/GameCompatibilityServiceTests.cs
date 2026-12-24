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

    [Fact]
    public void EstimateCpuAndGpuScore_ScoresModernSkusAndPreventsAmdIntel6600UCollision()
    {
        var sut = CreateSut();

        var ultra155H = sut.EstimateCpuScore("Intel(R) Core(TM) Ultra 7 155H");
        var core5_120U = sut.EstimateCpuScore("Intel(R) Core(TM) 5 120U");
        var i5_13420H = sut.EstimateCpuScore("13th Gen Intel(R) Core(TM) i5-13420H");
        var ryzen7840HS = sut.EstimateCpuScore("AMD Ryzen 7 7840HS w/ Radeon 780M Graphics");
        var ryzen6600U = sut.EstimateCpuScore("AMD Ryzen 5 6600U with Radeon Graphics");
        var intel6600U = sut.EstimateCpuScore("Intel(R) Core(TM) i7-6600U CPU @ 2.60GHz");

        ultra155H.Should().Be(26000);
        core5_120U.Should().Be(15000);
        i5_13420H.Should().Be(18000);
        ryzen7840HS.Should().Be(25000);
        ryzen6600U.Should().Be(16000);
        intel6600U.Should().Be(3500);
        ryzen6600U.Should().BeGreaterThan(intel6600U * 3);

        var rtx2050 = sut.EstimateGpuScore("NVIDIA GeForce RTX 2050 Laptop GPU");
        var mx550 = sut.EstimateGpuScore("NVIDIA GeForce MX550");
        var basicRender = sut.EstimateGpuScore("Microsoft Basic Render Driver");

        rtx2050.Should().Be(7200);
        mx550.Should().Be(3800);
        basicRender.Should().Be(200);
        rtx2050.Should().BeGreaterThan(mx550);
        mx550.Should().BeGreaterThan(basicRender);

        sut.EstimateCpuScore("Intel(R) Core(TM) i3-6100U").Should().Be(2400);
        sut.EstimateCpuScore("Intel(R) Core(TM) i3-7100U").Should().Be(2600);
        sut.EstimateCpuScore("Intel(R) Core(TM) i7-1255U").Should().Be(13500);
        sut.EstimateCpuScore("Intel(R) Core(TM) 3 100U").Should().Be(11000);
        sut.EstimateCpuScore("Intel(R) Core(TM) Ultra 7 255U").Should().Be(19000);

        sut.EstimateGpuScore("AMD Radeon RX 7600M").Should().Be(9000).And.NotBe(11000);
        sut.EstimateGpuScore("Intel(R) Arc(TM) A730M Graphics").Should().BeGreaterThan(3800);
    }
}
