using FluentAssertions;
using LaptopTesterPro.Core.Services;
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
}
