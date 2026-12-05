using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class VerdictBandsTests
{
    [Theory]
    [InlineData(100, false, false, "evaluation.verdictExcellent")]
    [InlineData(80, false, false, "evaluation.verdictGood")]
    [InlineData(80, false, true, "evaluation.verdictGoodWarning")]
    [InlineData(79, false, false, "evaluation.verdictFair")]
    [InlineData(60, false, false, "evaluation.verdictFair")]
    [InlineData(59, false, false, "evaluation.verdictConsider")]
    [InlineData(40, false, false, "evaluation.verdictConsider")]
    [InlineData(39, false, false, "evaluation.verdictDoNotBuy")]
    public void GetVerdictKey_maps_unified_bands(int score, bool failedCritical, bool warning, string expected)
    {
        VerdictBands.GetVerdictKey(score, failedCritical, warning).Should().Be(expected);
    }

    [Fact]
    public void GetVerdictKey_low_completion_is_insufficient()
    {
        VerdictBands.GetVerdictKey(100, false, false, completionRate: 40)
            .Should().Be("evaluation.verdictInsufficientData");
    }

    [Fact]
    public void GetVerdictKey_critical_fail_forces_do_not_buy()
    {
        VerdictBands.GetVerdictKey(95, hasFailedCritical: true, hasWarningTests: false)
            .Should().Be("evaluation.verdictDoNotBuy");
    }

    [Theory]
    [InlineData(95, "Healthy")]
    [InlineData(80, "Healthy")]
    [InlineData(79, "Fair")]
    [InlineData(60, "Fair")]
    [InlineData(59, "Poor")]
    [InlineData(40, "Poor")]
    [InlineData(39, "Critical")]
    public void GetBand_matches_shop_labels(int score, string band)
    {
        VerdictBands.GetBand(score).Should().Be(band);
    }

    [Theory]
    [InlineData("Battery", true)]
    [InlineData("Storage", true)]
    [InlineData("Keyboard", true)]
    [InlineData("Hardware", true)]
    [InlineData("Pin", true)]
    [InlineData("Ổ Cứng", true)]
    [InlineData("Bàn Phím", true)]
    [InlineData("Camera", false)]
    [InlineData("Speaker", false)]
    [InlineData("Display", false)]
    public void IsCriticalTestName_uses_ids_not_localized_guess_only(string name, bool expected)
    {
        VerdictBands.IsCriticalTestName(name).Should().Be(expected);
    }

    [Fact]
    public void WeightedScore_all_skipped_is_zero()
    {
        VerdictBands.WeightedScore(0, 0).Should().Be(0);
    }

    [Fact]
    public void WeightedScore_is_proportional()
    {
        VerdictBands.WeightedScore(15, 15).Should().Be(100);
        VerdictBands.WeightedScore(0, 15).Should().Be(0);
        VerdictBands.WeightedScore(32, 55).Should().Be(58);
    }
}
