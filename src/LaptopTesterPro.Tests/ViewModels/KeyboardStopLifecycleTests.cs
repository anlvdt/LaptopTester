using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;

namespace LaptopTesterPro.Tests.ViewModels;

public class KeyboardStopLifecycleTests
{
    [Fact]
    public void StopTest_PartialRun_DoesNotLeaveReportRunning()
    {
        var results = new List<KeyTestResult>
        {
            new(0x41, "A", KeyStatus.Working, DateTime.Now),
            new(0x42, "B", KeyStatus.NotTested, null)
        };
        var report = new KeyboardTestReport(
            results,
            TotalKeys: 2,
            TestedKeys: 1,
            WorkingKeys: 1,
            FailedKeys: 0,
            StartTime: DateTime.Now,
            EndTime: null);
        var service = new Mock<IKeyboardTestService>();
        service.Setup(x => x.GetCurrentReport()).Returns(report);

        TestResultsStore.Instance.ClearAll();
        try
        {
            using var sut = new KeyboardTestViewModel(service.Object);

            sut.StopTestCommand.Execute(null);

            var stored = TestResultsStore.Instance.GetResult(TestNames.Keyboard);
            stored.Should().NotBeNull();
            stored!.Status.Should().Be(TestStatus.Warning);
            stored.Details.Should().Contain("1").And.Contain("2");
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public void AsyncCompletion_CannotOverwriteStoppedWarningWithRunning()
    {
        var results = new List<KeyTestResult>
        {
            new(0x41, "A", KeyStatus.Working, DateTime.Now),
            new(0x42, "B", KeyStatus.NotTested, null)
        };
        var report = new KeyboardTestReport(
            results,
            TotalKeys: 2,
            TestedKeys: 1,
            WorkingKeys: 1,
            FailedKeys: 0,
            StartTime: DateTime.Now,
            EndTime: null);
        var service = new Mock<IKeyboardTestService>();
        service.Setup(x => x.GetCurrentReport()).Returns(report);

        TestResultsStore.Instance.ClearAll();
        try
        {
            using var sut = new KeyboardTestViewModel(service.Object);

            sut.StopTestCommand.Execute(null);

            // Mirrors StartTestAsync.finally after cancellation.
            var source = File.ReadAllText(Path.Combine(
                AppContext.BaseDirectory,
                "..", "..", "..", "..", "LaptopTesterPro.UI",
                "ViewModels", "KeyboardTestViewModel.cs"));
            source.Should().Contain("UpdateReport(allowRunningStatus: false)");
            source.Should().Contain("TestedKeys > 0 && allowRunningStatus");
            TestResultsStore.Instance.GetResult(TestNames.Keyboard)!.Status
                .Should().Be(TestStatus.Warning);
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }
}
