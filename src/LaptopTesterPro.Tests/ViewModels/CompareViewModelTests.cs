using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class CompareViewModelTests
{
    [Fact]
    public void Refresh_WithFewerThanTwoSessions_HasSessionsIsFalse()
    {
        var previous = CompareData.Sessions;
        try
        {
            CompareData.Sessions = new List<TestSession>
            {
                new() { Id = "s1", MachineName = "One" }
            };

            var sut = new CompareViewModel();

            sut.HasSessions.Should().BeFalse();
            sut.CompareRows.Should().BeEmpty();
        }
        finally
        {
            CompareData.Sessions = previous;
        }
    }

    [Fact]
    public void Refresh_WithTwoSessions_BuildsComparisonRowsAndMissingMetricsFallback()
    {
        var previous = CompareData.Sessions;
        try
        {
            CompareData.Sessions = new List<TestSession>
            {
                new()
                {
                    Id = "s1",
                    MachineName = "ThinkPad",
                    Results = new List<TestResultItem>
                    {
                        new() { TestName = "Display", Status = "Passed", Details = "1080p" },
                        new() { TestName = "Battery", Status = "Warning", Details = "78%" }
                    }
                },
                new()
                {
                    Id = "s2",
                    MachineName = "Latitude",
                    Results = new List<TestResultItem>
                    {
                        new() { TestName = "Display", Status = "Failed", Details = "Dead pixel" }
                    }
                }
            };

            var sut = new CompareViewModel();

            sut.HasSessions.Should().BeTrue();
            sut.Sessions.Should().HaveCount(2);
            sut.CompareRows.Should().HaveCount(2);

            var batteryRow = sut.CompareRows.Single(r => r.TestName == "Battery");
            batteryRow.Results.Should().HaveCount(2);
            batteryRow.Results[0].Status.Should().Be("Warning");
            batteryRow.Results[1].Status.Should().Be("N/A");
        }
        finally
        {
            CompareData.Sessions = previous;
        }
    }

    [Fact]
    public void Refresh_MatchesGuidedCheckCanonicalNamesWithManualTestNameKeys()
    {
        var previous = CompareData.Sessions;
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguageWithoutNotify("vi");

            CompareData.Sessions = new List<TestSession>
            {
                new()
                {
                    Id = "guided-1",
                    SourceType = "GuidedCheck",
                    Results = new List<TestResultItem>
                    {
                        new() { TestName = "Hardware", Status = "Passed", Details = "OK" },
                        new() { TestName = "Anti-Fake", Status = "Passed", Details = "Safe" },
                        new() { TestName = "Driver Health", Status = "Warning", Details = "Code 28" },
                        new() { TestName = "Battery", Status = "Failed", Details = "0% 6.7V" }
                    }
                },
                new()
                {
                    Id = "manual-1",
                    SourceType = "Manual",
                    Results = new List<TestResultItem>
                    {
                        new() { TestName = "testName.hardware", Status = "Passed", Details = "OK" },
                        new() { TestName = "testName.antiFake", Status = "Passed", Details = "Safe" },
                        new() { TestName = "testName.driverHealth", Status = "Warning", Details = "Code 28" },
                        new() { TestName = "testName.battery", Status = "Failed", Details = "0% 6.7V" }
                    }
                }
            };

            var sut = new CompareViewModel(loc);

            sut.CompareRows.Should().HaveCount(4);
            sut.CompareRows.Should().OnlyContain(r =>
                r.Results.Count == 2 &&
                r.Results[0].Status != "N/A" &&
                r.Results[1].Status != "N/A");
            sut.ChangedCount.Should().Be(0);
            sut.ImprovedCount.Should().Be(0);
            sut.RegressedCount.Should().Be(0);
            sut.CompareRows.Select(r => r.TestName).Should().Contain(new[]
            {
                CompareViewModel.ResolveTestDisplayName("testName.hardware", loc),
                CompareViewModel.ResolveTestDisplayName("testName.battery", loc)
            });
        }
        finally
        {
            CompareData.Sessions = previous;
        }
    }

    [Fact]
    public void Refresh_IdenticalStatusesWithDifferentDetails_MarkedUnchanged()
    {
        var previous = CompareData.Sessions;
        try
        {
            CompareData.Sessions = new List<TestSession>
            {
                new()
                {
                    Id = "s1",
                    Date = new DateTime(2026, 3, 1),
                    Results = new List<TestResultItem>
                    {
                        new() { TestName = TestNames.Hardware, Status = "Passed", Details = "Pass 1 details" },
                        new() { TestName = TestNames.Battery, Status = "Failed", Details = "0% 6.7V" }
                    }
                },
                new()
                {
                    Id = "s2",
                    Date = new DateTime(2026, 3, 2),
                    Results = new List<TestResultItem>
                    {
                        new() { TestName = TestNames.Hardware, Status = "Passed", Details = "Pass 2 different wording" },
                        new() { TestName = TestNames.Battery, Status = "Failed", Details = "Pin lỗi 0%" }
                    }
                }
            };

            var sut = new CompareViewModel();

            sut.ChangedCount.Should().Be(0);
            sut.ImprovedCount.Should().Be(0);
            sut.RegressedCount.Should().Be(0);
            sut.UnchangedCount.Should().Be(2);
            sut.CompareRows.Should().OnlyContain(r => r.DiffKind == CompareDiffKind.Unchanged && !r.HasDiff);
        }
        finally
        {
            CompareData.Sessions = previous;
        }
    }
}
