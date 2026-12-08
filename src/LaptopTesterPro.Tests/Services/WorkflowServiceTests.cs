using System.Reflection;
using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class WorkflowServiceTests
{
    private static WorkflowService CreateIsolatedService(string stateFilePath)
    {
        var svc = new WorkflowService();
        typeof(WorkflowService)
            .GetField("_stateFilePath", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(svc, stateFilePath);
        return svc;
    }

    [Fact]
    public void StartUpdateSkipComplete_AdvancesWorkflowRaisesEventsAndCleansStateFile()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ltp-workflow-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var stateFile = Path.Combine(tempDir, "workflow_state.json");
            var sut = CreateIsolatedService(stateFile);

            var stepEvents = new List<TestCompletedEventArgs>();
            WorkflowCompletedEventArgs? completed = null;
            sut.TestCompleted += (_, e) => stepEvents.Add(e);
            sut.WorkflowCompleted += (_, e) => completed = e;

            var progress = sut.StartWorkflow(WorkflowType.PeriodicMaintenance);
            sut.HasActiveWorkflow.Should().BeTrue();
            progress.TotalSteps.Should().Be(4);
            File.Exists(stateFile).Should().BeTrue();

            sut.UpdateTestStatus("battery", WorkflowStepStatus.Passed, "92%");
            sut.SkipCurrentTest(); // skips storage
            sut.UpdateTestStatus("temperature", WorkflowStepStatus.Warning, "85C");
            sut.UpdateTestStatus("benchmark", WorkflowStepStatus.Passed, "OK");

            sut.HasActiveWorkflow.Should().BeFalse();
            completed.Should().NotBeNull();
            completed!.Progress.PassedSteps.Should().Be(2);
            completed.Progress.WarningSteps.Should().Be(1);
            completed.Progress.SkippedSteps.Should().Be(1);
            stepEvents.Should().HaveCount(4);
            File.Exists(stateFile).Should().BeFalse();
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void RestoreWorkflow_RestoresPersistedProgressAndCancelClearsState()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ltp-workflow-restore-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var stateFile = Path.Combine(tempDir, "workflow_state.json");
            var writer = CreateIsolatedService(stateFile);
            writer.StartWorkflow(WorkflowType.UsedLaptopBuying);
            writer.UpdateTestStatus("antifake", WorkflowStepStatus.Passed, "Genuine");

            var reader = CreateIsolatedService(stateFile);
            reader.RestoreWorkflow().Should().BeTrue();
            reader.HasActiveWorkflow.Should().BeTrue();
            reader.CurrentProgress!.Results.Should().ContainSingle(r => r.TestId == "antifake" && r.Status == WorkflowStepStatus.Passed);

            var cancelledRaised = false;
            reader.WorkflowCancelled += (_, _) => cancelledRaised = true;
            reader.CancelWorkflow();

            cancelledRaised.Should().BeTrue();
            reader.HasActiveWorkflow.Should().BeFalse();
            File.Exists(stateFile).Should().BeFalse();
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
}
