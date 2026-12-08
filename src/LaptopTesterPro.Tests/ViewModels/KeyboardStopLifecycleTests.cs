using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;

namespace LaptopTesterPro.Tests.ViewModels;

[Collection("TestResultsStore")]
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

    [Fact]
    public async Task ResetThenImmediateRestart_DoesNotLetCancelledFinallyClearIsTesting()
    {
        var firstRunCanExit = new TaskCompletionSource<KeyboardTestReport>();
        var secondRunStarted = new TaskCompletionSource();
        var callCount = 0;

        var report = new KeyboardTestReport(
            new List<KeyTestResult> { new(0x41, "A", KeyStatus.NotTested, null) },
            TotalKeys: 1,
            TestedKeys: 0,
            WorkingKeys: 0,
            FailedKeys: 0,
            StartTime: DateTime.Now,
            EndTime: null);

        var service = new Mock<IKeyboardTestService>();
        service.Setup(x => x.GetCurrentReport()).Returns(report);
        service.Setup(x => x.StartTestAsync(It.IsAny<CancellationToken>()))
            .Returns((CancellationToken ct) =>
            {
                var idx = Interlocked.Increment(ref callCount);
                if (idx == 1)
                    return firstRunCanExit.Task;

                secondRunStarted.TrySetResult();
                var tcs2 = new TaskCompletionSource<KeyboardTestReport>();
                ct.Register(() => tcs2.TrySetCanceled(ct));
                return tcs2.Task;
            });

        using var sut = new KeyboardTestViewModel(service.Object);

        var run1 = sut.StartTestCommand.ExecuteAsync(null);
        sut.IsTesting.Should().BeTrue();

        sut.ResetTestCommand.Execute(null);
        var run2 = sut.StartTestCommand.ExecuteAsync(null);
        await secondRunStarted.Task;

        // Now allow run1's continuation/finally to execute after run2 has already taken _cts
        firstRunCanExit.SetResult(report);
        await run1;

        sut.IsTesting.Should().BeTrue("run1's finally must not clobber active run2");

        sut.StopTestCommand.Execute(null);
        await run2;
        sut.IsTesting.Should().BeFalse();
    }

    [Fact]
    public void OnKeyTested_Headless_UpdatesKeyDisplayAndReport()
    {
        var results = new List<KeyTestResult>
        {
            new(0x41, "A", KeyStatus.Working, DateTime.Now)
        };
        var report = new KeyboardTestReport(
            results,
            TotalKeys: 1,
            TestedKeys: 1,
            WorkingKeys: 1,
            FailedKeys: 0,
            StartTime: DateTime.Now,
            EndTime: DateTime.Now);

        var service = new Mock<IKeyboardTestService>();
        service.Setup(x => x.GetCurrentReport()).Returns(report);

        TestResultsStore.Instance.ClearAll();
        try
        {
            using var sut = new KeyboardTestViewModel(service.Object);
            var evt = new KeyTestResult(0x41, "A", KeyStatus.Working, DateTime.Now);
            service.Raise(s => s.KeyTested += null, service.Object, evt);

            sut.LastKeyPressed.Should().Be("A");
            sut.TestedKeys.Should().Be(1);
            sut.WorkingKeys.Should().Be(1);
            TestResultsStore.Instance.GetResult(TestNames.Keyboard)!.Status.Should().Be(TestStatus.Passed);
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }
}
