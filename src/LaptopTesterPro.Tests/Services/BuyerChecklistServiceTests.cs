using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.Tests.Services;

public class BuyerChecklistServiceTests
{
    private static FullTestReport EmptyReport() => new(
        GeneratedAt: DateTime.Now,
        System: new SystemInfo("", "", "", "", ""),
        TestResults: new List<TestResult>(),
        TotalTests: 0,
        PassedTests: 0,
        FailedTests: 0,
        WarningTests: 0);

    [Fact]
    public void GenerateChecklist_WithMinimalReport_ReturnsItems()
    {
        var checklist = new BuyerChecklistService().GenerateChecklist(EmptyReport());

        checklist.Should().NotBeNull();
        checklist.Items.Should().NotBeEmpty();
        checklist.TotalCount.Should().Be(0);
        checklist.ChecklistScore.Should().Be(0);
    }

    [Fact]
    public void Untested_items_do_not_count_as_pass()
    {
        var checklist = new BuyerChecklistService().GenerateChecklist(EmptyReport());
        checklist.PassedCount.Should().Be(0);
    }

    [Fact]
    public void AntiFake_Critical_fails_the_item()
    {
        var antiFake = new AntiFakeReport(
            IsSuspicious: true,
            OverallRisk: SpoofingRisk.Critical,
            Indicators: new List<SpoofingIndicator>(),
            DetectedSpoofingSoftware: new List<string>(),
            SourceComparisons: new List<SourceComparison>(),
            ScanTime: DateTime.UtcNow);

        var checklist = new BuyerChecklistService().GenerateChecklist(EmptyReport(), antiFake);
        var item = checklist.Items.Should().ContainSingle(i => i.Name.Contains("quảng cáo")).Subject;
        item.Passed.Should().BeFalse();
        checklist.TotalCount.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Panel_indicator_matches_Panel_prefix()
    {
        var antiFake = new AntiFakeReport(
            IsSuspicious: true,
            OverallRisk: SpoofingRisk.Medium,
            Indicators: new List<SpoofingIndicator>
            {
                new("Panel: AUO", "Possible swap", "2019", "2012", SpoofingRisk.Medium)
            },
            DetectedSpoofingSoftware: new List<string>(),
            SourceComparisons: new List<SourceComparison>(),
            ScanTime: DateTime.UtcNow);

        var checklist = new BuyerChecklistService().GenerateChecklist(EmptyReport(), antiFake);
        checklist.Items.Should().Contain(i => i.Name.Contains("Panel") && i.Passed == false);
    }
}
