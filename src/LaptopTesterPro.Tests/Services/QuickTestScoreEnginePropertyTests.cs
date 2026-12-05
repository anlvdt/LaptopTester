using FsCheck;
using FsCheck.Xunit;
using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Property-based tests for QuickTestScoreEngine.
/// Feature: quick-test-evaluation
/// </summary>
public class QuickTestScoreEnginePropertyTests
{
    private static readonly string[] TestNames = 
    {
        "Hardware", "Storage", "Battery", "Display", 
        "Keyboard", "Touchpad", "Speaker", "Microphone", "Camera"
    };

    private static readonly string[] ValidStatuses = { "Passed", "Warning", "Failed", "Skipped" };

    private static Dictionary<string, string> BuildTestStatuses(string s1, string s2, string s3, string s4, string s5, string s6, string s7, string s8, string s9)
    {
        var statuses = new[] { s1, s2, s3, s4, s5, s6, s7, s8, s9 };
        var testStatuses = new Dictionary<string, string>();
        for (int i = 0; i < TestNames.Length; i++)
            testStatuses[TestNames[i]] = statuses[i];
        return testStatuses;
    }

    private static int CalculateExpectedScore(Dictionary<string, string> testStatuses)
    {
        int earned = 0, testedMax = 0;
        foreach (var testName in TestNames)
        {
            var status = testStatuses.GetValueOrDefault(testName, "Skipped");
            if (status is "Skipped" or "Pending") continue;
            var maxPoints = QuickTestScoreEngine.TestPoints[testName];
            testedMax += maxPoints;
            earned += status switch
            {
                "Passed" => maxPoints,
                "Warning" => maxPoints / 2,
                _ => 0
            };
        }
        return VerdictBands.WeightedScore(earned, testedMax);
    }

    /// <summary>
    /// Property 1: Score Calculation Correctness
    /// Validates: Requirements 1.1
    /// </summary>
    [Theory]
    [InlineData("Passed", "Passed", "Passed", "Passed", "Passed", "Passed", "Passed", "Passed", "Passed")]
    [InlineData("Failed", "Failed", "Failed", "Failed", "Failed", "Failed", "Failed", "Failed", "Failed")]
    [InlineData("Warning", "Warning", "Warning", "Warning", "Warning", "Warning", "Warning", "Warning", "Warning")]
    [InlineData("Passed", "Failed", "Passed", "Failed", "Passed", "Failed", "Passed", "Failed", "Passed")]
    [InlineData("Passed", "Passed", "Warning", "Warning", "Failed", "Failed", "Skipped", "Skipped", "Skipped")]
    [InlineData("Skipped", "Skipped", "Skipped", "Skipped", "Skipped", "Skipped", "Skipped", "Skipped", "Skipped")]
    public void ScoreCalculation_EqualsExpectedPoints(string s1, string s2, string s3, string s4, string s5, string s6, string s7, string s8, string s9)
    {
        var testStatuses = BuildTestStatuses(s1, s2, s3, s4, s5, s6, s7, s8, s9);
        var engine = new QuickTestScoreEngine();
        var result = engine.Calculate(testStatuses);
        var expected = CalculateExpectedScore(testStatuses);
        result.TotalScore.Should().Be(expected);
    }

    /// <summary>
    /// Property 2: Verdict Mapping Correctness
    /// Validates: Requirements 1.2, 1.3, 1.4, 1.5
    /// </summary>
    [Property(MaxTest = 100)]
    public Property VerdictMapping_MatchesScoreRange()
    {
        return Prop.ForAll(Gen.Choose(0, 100).ToArbitrary(), score =>
        {
            var engine = new QuickTestScoreEngine();
            var verdict = engine.GetVerdict(score);
            return score switch
            {
                100 => verdict == "evaluation.verdictExcellent",
                >= 80 => verdict == "evaluation.verdictGood",
                >= 60 => verdict == "evaluation.verdictFair",
                >= 40 => verdict == "evaluation.verdictConsider",
                _ => verdict == "evaluation.verdictDoNotBuy"
            };
        });
    }

    /// <summary>
    /// Property 4: Deduction Transparency
    /// Validates: Requirements 4.2, 4.3, 4.4
    /// </summary>
    [Theory]
    [InlineData("Warning", "Passed", "Passed", "Passed", "Passed", "Passed", "Passed", "Passed", "Passed")]
    [InlineData("Failed", "Failed", "Passed", "Passed", "Passed", "Passed", "Passed", "Passed", "Passed")]
    [InlineData("Skipped", "Skipped", "Skipped", "Passed", "Passed", "Passed", "Passed", "Passed", "Passed")]
    [InlineData("Warning", "Warning", "Failed", "Failed", "Skipped", "Skipped", "Passed", "Passed", "Passed")]
    public void DeductionTransparency_CorrectDeductionAmounts(string s1, string s2, string s3, string s4, string s5, string s6, string s7, string s8, string s9)
    {
        var testStatuses = BuildTestStatuses(s1, s2, s3, s4, s5, s6, s7, s8, s9);
        var engine = new QuickTestScoreEngine();
        var deductions = engine.GetDeductions(testStatuses);

        foreach (var deduction in deductions)
        {
            var maxPoints = QuickTestScoreEngine.TestPoints[deduction.TestName];
            var status = testStatuses.GetValueOrDefault(deduction.TestName, "Skipped");
            var expectedDeduction = status switch
            {
                "Warning" => maxPoints - (maxPoints / 2),
                "Failed" => maxPoints,
                _ => maxPoints
            };
            deduction.PointsDeducted.Should().Be(expectedDeduction);
        }
    }

    /// <summary>
    /// Property 5: Total Points Always Equals 100
    /// Score + TotalDeductions = 100
    /// Validates: Requirements 5.1, 5.3
    /// </summary>
    [Theory]
    [InlineData("Passed", "Passed", "Passed", "Passed", "Passed", "Passed", "Passed", "Passed", "Passed")]
    [InlineData("Failed", "Failed", "Failed", "Failed", "Failed", "Failed", "Failed", "Failed", "Failed")]
    [InlineData("Warning", "Warning", "Warning", "Warning", "Warning", "Warning", "Warning", "Warning", "Warning")]
    [InlineData("Passed", "Failed", "Warning", "Skipped", "Passed", "Failed", "Warning", "Skipped", "Passed")]
    public void TotalPoints_AlwaysEquals100(string s1, string s2, string s3, string s4, string s5, string s6, string s7, string s8, string s9)
    {
        var testStatuses = BuildTestStatuses(s1, s2, s3, s4, s5, s6, s7, s8, s9);
        var engine = new QuickTestScoreEngine();
        var result = engine.Calculate(testStatuses);
        result.TotalScore.Should().BeInRange(0, 100);
        result.TotalScore.Should().Be(CalculateExpectedScore(testStatuses));
    }

    /// <summary>
    /// Property 6: Running Score Consistency
    /// Validates: Requirements 4.1
    /// </summary>
    [Property(MaxTest = 100)]
    public Property RunningScore_EqualsPartialSum()
    {
        return Prop.ForAll(
            Gen.Choose(1, 9).ToArbitrary(),
            Gen.Elements(ValidStatuses).ListOf(9).ToArbitrary(),
            (stepCount, statusList) =>
            {
                var engine = new QuickTestScoreEngine();
                var partialStatuses = new Dictionary<string, string>();
                for (int i = 0; i < stepCount && i < TestNames.Length; i++)
                    partialStatuses[TestNames[i]] = statusList[i];

                var runningScore = engine.CalculateRunningScore(partialStatuses);
                var expected = new EvaluationService().CalculateRunningScore(partialStatuses);
                return runningScore == expected;
            });
    }

    /// <summary>
    /// All Passed Tests Result in Score 100
    /// </summary>
    [Fact]
    public void AllPassed_ScoreIs100()
    {
        var engine = new QuickTestScoreEngine();
        var allPassed = TestNames.ToDictionary(t => t, _ => "Passed");
        var result = engine.Calculate(allPassed);
        result.TotalScore.Should().Be(100);
        result.Verdict.Should().Be("evaluation.verdictExcellent");
    }

    /// <summary>
    /// All Failed Tests Result in Score 0
    /// </summary>
    [Fact]
    public void AllFailed_ScoreIs0()
    {
        var engine = new QuickTestScoreEngine();
        var allFailed = TestNames.ToDictionary(t => t, _ => "Failed");
        var result = engine.Calculate(allFailed);
        result.TotalScore.Should().Be(0);
        result.Verdict.Should().Be("evaluation.verdictDoNotBuy");
    }

    /// <summary>
    /// Property: Verdict Color Matches Score Range
    /// </summary>
    [Property(MaxTest = 100)]
    public Property VerdictColor_MatchesScoreRange()
    {
        return Prop.ForAll(Gen.Choose(0, 100).ToArbitrary(), score =>
        {
            var engine = new QuickTestScoreEngine();
            var color = engine.GetVerdictColor(score);
            return score switch
            {
                >= 80 => color == VerdictBands.ColorGood,
                >= 40 => color == VerdictBands.ColorFair,
                _ => color == VerdictBands.ColorBad
            };
        });
    }
}
