using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Comprehensive tests for EvaluationService — scoring and verdict logic.
/// </summary>
public class EvaluationServiceTests
{
    private readonly EvaluationService _sut;

    public EvaluationServiceTests()
    {
        _sut = new EvaluationService();
    }

    #region Evaluate Tests

    [Fact]
    public void Evaluate_WithAllPassed_ShouldReturn100()
    {
        var statuses = CreateAllPassedStatuses();

        var result = _sut.Evaluate(statuses);

        result.TotalScore.Should().Be(100);
        result.HasFailedTests.Should().BeFalse();
        result.HasWarningTests.Should().BeFalse();
    }

    [Fact]
    public void Evaluate_WithOneFailed_ShouldDeductFullPoints()
    {
        var statuses = CreateAllPassedStatuses();
        statuses["Battery"] = "Failed"; // Battery = 15 points

        var result = _sut.Evaluate(statuses);

        result.TotalScore.Should().Be(85); // 100 - 15
        result.HasFailedTests.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WithOneWarning_ShouldDeductHalfPoints()
    {
        var statuses = CreateAllPassedStatuses();
        statuses["Display"] = "Warning"; // Display = 10 points

        var result = _sut.Evaluate(statuses);

        result.TotalScore.Should().Be(95); // 100 - 5 (half of 10)
        result.HasWarningTests.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WithSkipped_ShouldNotDeductPoints()
    {
        var statuses = CreateAllPassedStatuses();
        statuses["Camera"] = "Skipped";

        var result = _sut.Evaluate(statuses);

        result.TotalScore.Should().Be(100);
        result.Deductions.Should().Contain(d => d.TestName == "Camera" && d.Points == 0);
    }

    [Fact]
    public void RunningScore_WithSkipped_MatchesFinalScore()
    {
        var statuses = new Dictionary<string, string>
        {
            ["Hardware"] = "Passed",
            ["Storage"] = "Skipped"
        };

        _sut.CalculateRunningScore(statuses).Should().Be(100);
        _sut.Evaluate(statuses).TotalScore.Should().Be(100);
    }

    [Fact]
    public void WarningDeduction_UsesUnearnedHalfForOddWeight()
    {
        var statuses = CreateAllPassedStatuses();
        statuses["Hardware"] = "Warning";

        var result = _sut.Evaluate(statuses);

        result.TotalScore.Should().Be(92);
        result.Deductions.Should().ContainSingle(d =>
            d.TestName == "Hardware" && d.Points == -8);
    }

    [Fact]
    public void Evaluate_ShouldNeverReturnNegativeScore()
    {
        // All failed
        var statuses = new Dictionary<string, string>
        {
            ["Hardware"] = "Failed",
            ["Storage"] = "Failed",
            ["Battery"] = "Failed",
            ["Display"] = "Failed",
            ["Keyboard"] = "Failed",
            ["Touchpad"] = "Failed",
            ["Speaker"] = "Failed",
            ["Microphone"] = "Failed",
            ["Camera"] = "Failed"
        };

        var result = _sut.Evaluate(statuses);

        result.TotalScore.Should().Be(0);
        result.HasFailedTests.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_AllWarnings_ShouldDeductHalfOfTotal()
    {
        var statuses = new Dictionary<string, string>
        {
            ["Hardware"] = "Warning",  // -7
            ["Storage"] = "Warning",   // -7
            ["Battery"] = "Warning",   // -7
            ["Display"] = "Warning",   // -5
            ["Keyboard"] = "Warning",  // -5
            ["Touchpad"] = "Warning",  // -5
            ["Speaker"] = "Warning",   // -5
            ["Microphone"] = "Warning",// -4
            ["Camera"] = "Warning"     // -3
        };

        var result = _sut.Evaluate(statuses);

        // Proportional: earned 48 / tested 100 = 48%
        // Half points earned: 7+7+7+5+5+5+5+4+3 = 48
        result.TotalScore.Should().Be(48);
        result.HasWarningTests.Should().BeTrue();
        result.HasFailedTests.Should().BeFalse();
    }

    [Fact]
    public void Evaluate_MixedFailedAndWarning_ShouldCalculateCorrectly()
    {
        var statuses = CreateAllPassedStatuses();
        statuses["Hardware"] = "Failed";  // -15
        statuses["Display"] = "Warning";  // -5

        var result = _sut.Evaluate(statuses);

        result.TotalScore.Should().Be(80); // 100 - 15 - 5
        result.HasFailedTests.Should().BeTrue();
        result.HasWarningTests.Should().BeTrue();
    }

    [Theory]
    [InlineData("Hardware", 15)]
    [InlineData("Storage", 15)]
    [InlineData("Battery", 15)]
    [InlineData("Display", 10)]
    [InlineData("Keyboard", 10)]
    [InlineData("Touchpad", 10)]
    [InlineData("Speaker", 10)]
    [InlineData("Microphone", 8)]
    [InlineData("Camera", 7)]
    public void Evaluate_EachTestFailed_ShouldDeductCorrectPoints(string testName, int expectedDeduction)
    {
        var statuses = CreateAllPassedStatuses();
        statuses[testName] = "Failed";

        var result = _sut.Evaluate(statuses);

        result.TotalScore.Should().Be(100 - expectedDeduction);
    }

    [Fact]
    public void Evaluate_UnknownTestName_ShouldBeIgnored()
    {
        var statuses = CreateAllPassedStatuses();
        statuses["WiFi"] = "Failed"; // Not in TestPoints

        var result = _sut.Evaluate(statuses);

        result.TotalScore.Should().Be(100);
    }

    [Fact]
    public void Evaluate_EmptyStatuses_ShouldReturnZero()
    {
        var result = _sut.Evaluate(new Dictionary<string, string>());

        // No tests run = 0 score (proportional: 0/0 = 0)
        result.TotalScore.Should().Be(0);
    }

    [Fact]
    public void Evaluate_ShouldSetVerdictAndColor()
    {
        var statuses = CreateAllPassedStatuses();

        var result = _sut.Evaluate(statuses);

        result.Verdict.Should().NotBeNullOrEmpty();
        result.VerdictColor.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void TestPoints_ShouldSumTo100()
    {
        var total = EvaluationService.TestPoints.Values.Sum();
        total.Should().Be(100);
    }

    #endregion

    #region GetVerdict Tests

    [Theory]
    [InlineData(100, false, false, "evaluation.verdictExcellent")]
    [InlineData(90, false, false, "evaluation.verdictGood")]
    [InlineData(85, false, true, "evaluation.verdictGoodWarning")]
    [InlineData(80, false, false, "evaluation.verdictGood")]           // Boundary: exactly 80 → Good
    [InlineData(79, false, false, "evaluation.verdictFair")]           // 60–79 → Fair
    [InlineData(60, false, false, "evaluation.verdictFair")]
    [InlineData(59, false, false, "evaluation.verdictConsider")]       // 40–59 → Consider
    [InlineData(50, false, false, "evaluation.verdictConsider")]
    [InlineData(40, false, false, "evaluation.verdictConsider")]
    [InlineData(39, false, false, "evaluation.verdictDoNotBuy")]
    [InlineData(0, false, false, "evaluation.verdictDoNotBuy")]
    public void GetVerdict_ShouldReturnCorrectVerdict(int score, bool hasFailed, bool hasWarning, string expected)
    {
        var result = _sut.GetVerdict(score, hasFailed, hasWarning);

        result.Should().Be(expected);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(90)]
    [InlineData(80)]
    [InlineData(50)]
    [InlineData(0)]
    public void GetVerdict_WithFailedTests_ShouldAlwaysReturnNotRecommended(int score)
    {
        var result = _sut.GetVerdict(score, hasFailedTests: true, hasWarningTests: false);

        result.Should().Be("evaluation.verdictDoNotBuy");
    }

    [Fact]
    public void Evaluate_NonCriticalFail_DoesNotForceDoNotBuy()
    {
        var statuses = CreateAllPassedStatuses();
        statuses["Camera"] = "Failed";

        var result = _sut.Evaluate(statuses);

        result.TotalScore.Should().Be(93);
        result.HasFailedTests.Should().BeTrue();
        result.Verdict.Should().Be("evaluation.verdictGood");
    }

    [Fact]
    public void GetVerdict_Score100WithWarning_ShouldStillBeExcellent()
    {
        // Edge case: if somehow score = 100 but hasWarning (shouldn't normally happen)
        var result = _sut.GetVerdict(100, false, true);

        // Score 100 takes priority over warning in the switch
        result.Should().Be("evaluation.verdictExcellent");
    }

    #endregion

    #region GetVerdictColor Tests

    [Theory]
    [InlineData(100, false, VerdictBands.ColorGood)]
    [InlineData(85, false, VerdictBands.ColorGood)]
    [InlineData(80, false, VerdictBands.ColorGood)]
    [InlineData(79, false, VerdictBands.ColorFair)]
    [InlineData(60, false, VerdictBands.ColorFair)]
    [InlineData(40, false, VerdictBands.ColorFair)]
    [InlineData(39, false, VerdictBands.ColorBad)]
    [InlineData(0, false, VerdictBands.ColorBad)]
    public void GetVerdictColor_ShouldReturnCorrectColor(int score, bool hasFailed, string expectedColor)
    {
        var color = _sut.GetVerdictColor(score, hasFailed);

        color.Should().Be(expectedColor);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(80)]
    [InlineData(50)]
    [InlineData(0)]
    public void GetVerdictColor_WithFailedTests_ShouldAlwaysReturnRed(int score)
    {
        var color = _sut.GetVerdictColor(score, hasFailedTests: true);

        color.Should().Be(VerdictBands.ColorBad);
    }

    #endregion

    #region CalculateRunningScore Tests (Proportional Scoring)

    [Fact]
    public void CalculateRunningScore_WithPendingTests_ShouldIgnoreThem()
    {
        var statuses = new Dictionary<string, string>
        {
            ["Hardware"] = "Passed",
            ["Storage"] = "Passed",
            ["Battery"] = "Pending",
            ["Display"] = "Pending"
        };

        var score = _sut.CalculateRunningScore(statuses);

        // Proportional: earned 30 / tested 30 = 100%
        score.Should().Be(100);
    }

    [Fact]
    public void CalculateRunningScore_WithMixedResults_ShouldCalculateCorrectly()
    {
        var statuses = new Dictionary<string, string>
        {
            ["Hardware"] = "Passed",    // earned 15 / max 15
            ["Storage"] = "Warning",    // earned 7 / max 15
            ["Battery"] = "Failed",     // earned 0 / max 15
            ["Display"] = "Passed"      // earned 10 / max 10
        };

        var score = _sut.CalculateRunningScore(statuses);

        // Proportional: earned (15+7+0+10)=32, tested max (15+15+15+10)=55
        // 32/55 * 100 = 58.18 → rounds to 58
        score.Should().Be(58);
    }

    [Fact]
    public void CalculateRunningScore_EmptyStatuses_ShouldReturn100()
    {
        var score = _sut.CalculateRunningScore(new Dictionary<string, string>());

        // No tests completed yet → 100
        score.Should().Be(100);
    }

    [Fact]
    public void CalculateRunningScore_AllPending_ShouldReturn100()
    {
        var statuses = new Dictionary<string, string>
        {
            ["Hardware"] = "Pending",
            ["Storage"] = "Pending",
            ["Battery"] = "Pending"
        };

        var score = _sut.CalculateRunningScore(statuses);

        // No tests completed yet → 100
        score.Should().Be(100);
    }

    [Fact]
    public void CalculateRunningScore_SingleFailed_ShouldReturnZero()
    {
        var statuses = new Dictionary<string, string>
        {
            ["Hardware"] = "Failed",  // earned 0 / max 15
            ["Storage"] = "Pending",
            ["Battery"] = "Pending"
        };

        var score = _sut.CalculateRunningScore(statuses);

        // Proportional: 0/15 = 0%
        score.Should().Be(0);
    }

    [Fact]
    public void CalculateRunningScore_AllFailed_ShouldReturnZero()
    {
        var statuses = new Dictionary<string, string>
        {
            ["Hardware"] = "Failed",
            ["Storage"] = "Failed",
            ["Battery"] = "Failed",
            ["Display"] = "Failed",
            ["Keyboard"] = "Failed",
            ["Touchpad"] = "Failed",
            ["Speaker"] = "Failed",
            ["Microphone"] = "Failed",
            ["Camera"] = "Failed"
        };

        var score = _sut.CalculateRunningScore(statuses);

        // Proportional: 0/100 = 0%
        score.Should().Be(0);
    }

    [Fact]
    public void CalculateRunningScore_UnknownTest_ShouldBeIgnored()
    {
        var statuses = new Dictionary<string, string>
        {
            ["Hardware"] = "Passed",
            ["UnknownTest"] = "Failed"
        };

        var score = _sut.CalculateRunningScore(statuses);

        // Proportional: 15/15 = 100% (unknown ignored)
        score.Should().Be(100);
    }

    [Fact]
    public void CalculateRunningScore_DeduplicatesCaseVariantKeys()
    {
        var statuses = new Dictionary<string, string>
        {
            ["hardware"] = "Passed",
            ["Hardware"] = "Failed",
            ["Storage"] = "Passed"
        };

        _sut.CalculateRunningScore(statuses).Should().Be(100);
    }

    [Fact]
    public void VerdictBands_HasFailedCritical_TrimsAndNormalizesStatus()
    {
        var statuses = new Dictionary<string, string>
        {
            // A deal-breaker; a failed battery only caps the verdict at Fair since P1-01.
            ["Storage"] = " failed "
        };

        VerdictBands.HasFailedCritical(statuses).Should().BeTrue();
    }

    [Fact]
    public void VerdictBands_StorageHealthAndCriticalFloorCap_AlignAcrossModules()
    {
        VerdictBands.EvaluateStorageHealthStatus(0, "Unavailable").Should().Be("Warning");
        VerdictBands.EvaluateStorageHealthStatus(0, "Cannot read").Should().Be("Warning");
        VerdictBands.EvaluateStorageHealthStatus(35, "Critical").Should().Be("Failed");
        VerdictBands.EvaluateStorageHealthStatus(65, "Caution").Should().Be("Warning");
        VerdictBands.EvaluateStorageHealthStatus(95, "Good").Should().Be("Passed");

        // Single source of truth: the EvaluationService/QuickTestScoreEngine wrappers were removed (P3-18).
        VerdictBands.ApplyCriticalFloorCap(85, hasCriticalFailure: true).Should().BeLessThanOrEqualTo(39);
        VerdictBands.ApplyCriticalFloorCap(90, hasCriticalFailure: true).Should().BeLessThanOrEqualTo(39);
        VerdictBands.ApplyCriticalFloorCap(85, hasCriticalFailure: false).Should().Be(85);
    }

    #endregion

    #region Helper Methods

    private static Dictionary<string, string> CreateAllPassedStatuses()
    {
        return new Dictionary<string, string>
        {
            ["Hardware"] = "Passed",
            ["Storage"] = "Passed",
            ["Battery"] = "Passed",
            ["Display"] = "Passed",
            ["Keyboard"] = "Passed",
            ["Touchpad"] = "Passed",
            ["Speaker"] = "Passed",
            ["Microphone"] = "Passed",
            ["Camera"] = "Passed"
        };
    }

    #endregion
}
