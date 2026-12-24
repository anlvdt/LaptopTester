using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class ActiveWorkflowViewModelTests
{
    [Fact]
    public void Type_ShouldBeDefined()
    {
        typeof(ActiveWorkflowViewModel).Should().NotBeNull();
    }

    [Fact]
    public void WorkflowCancelledAndDispose_UpdatesStateAndUnsubscribesCleanly()
    {
        var definition = new WorkflowDefinition(
            WorkflowType.UsedLaptopBuying,
            "Test",
            "Desc",
            "\uE7BF",
            new List<WorkflowStep>
            {
                new(1, "keyboard", "Keyboard", "Test", true, "Keyboard")
            },
            TimeSpan.FromMinutes(10));
        var workflowMock = new Mock<IWorkflowService>();
        workflowMock.Setup(w => w.HasActiveWorkflow).Returns(true);
        workflowMock.Setup(w => w.CurrentProgress).Returns(new WorkflowProgress(definition));

        using var mainVm = new MainViewModel(null);
        var dialogMock = new Mock<IDialogService>();
        var sut = new ActiveWorkflowViewModel(workflowMock.Object, mainVm, dialogMock.Object);

        sut.HasActiveWorkflow.Should().BeTrue();
        sut.Steps.Should().ContainSingle();

        workflowMock.Raise(w => w.WorkflowCancelled += null, EventArgs.Empty);
        if (System.Windows.Application.Current?.Dispatcher is { HasShutdownStarted: false, HasShutdownFinished: false } d &&
            !d.CheckAccess())
        {
            try
            {
                d.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background, System.Threading.CancellationToken.None, System.TimeSpan.FromSeconds(5));
            }
            catch (System.TimeoutException) { }
        }
        sut.HasActiveWorkflow.Should().BeFalse();
        sut.Steps.Should().BeEmpty();

        sut.Dispose();
        sut.Dispose();
    }
}
