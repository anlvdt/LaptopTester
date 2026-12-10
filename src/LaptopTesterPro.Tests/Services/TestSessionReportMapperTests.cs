using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class TestSessionReportMapperTests
{
    [Fact]
    public void ToQuickTestSession_MapsCountsToScore()
    {
        var session = new TestSession
        {
            TotalTests = 10,
            PassedTests = 8,
            FailedTests = 1,
            WarningTests = 1,
            Results =
            [
                new TestResultItem { TestName = "CPU", Status = "Passed", Details = "OK" }
            ]
        };

        var quick = TestSessionReportMapper.ToQuickTestSession(session);

        // Shared rule (P2-11): Warning = half credit, so (8 + 0.5) / 10 tested = 85.
        quick.Score.Should().Be(85);
        quick.Results.Should().HaveCount(1);
        quick.Results[0].TestName.Should().Be("CPU");
        quick.Verdict.Should().NotBeNullOrEmpty();
    }
}
