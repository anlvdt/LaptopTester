using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class WorkflowSelectionViewModelTests
{
    [Fact]
    public async Task StartCancelAndDispose_UpdateActiveStateAndUnsubscribeCleanly()
    {
        var def = new WorkflowDefinition(
            WorkflowType.UsedLaptopBuying,
            "Buy Used",
            "Check used laptop",
            "\uE7BF",
            new List<WorkflowStep>
            {
                new(1, "display", "Display", "Check screen", true, "Display")
            },
            TimeSpan.FromMinutes(15));
        var progress = new WorkflowProgress(def);

        var wfMock = new Mock<IWorkflowService>();
        wfMock.Setup(w => w.GetAllWorkflows()).Returns(new[] { def });
        wfMock.Setup(w => w.RestoreWorkflow()).Returns(false);
        wfMock.Setup(w => w.StartWorkflow(WorkflowType.UsedLaptopBuying)).Returns(progress);

        var loc = new LocalizationService();
        loc.SetLanguageWithoutNotify("en");

        using var mainVm = new MainViewModel(null);
        using var sut = new WorkflowSelectionViewModel(wfMock.Object, loc, mainVm);

        sut.Workflows.Should().ContainSingle();
        sut.HasActiveWorkflow.Should().BeFalse();

        await sut.StartWorkflowCommand.ExecuteAsync(WorkflowType.UsedLaptopBuying);
        sut.HasActiveWorkflow.Should().BeTrue();
        sut.ActiveProgress.Should().BeSameAs(progress);
        mainVm.CurrentPage.Should().Be("ActiveWorkflow");

        sut.CancelWorkflowCommand.Execute(null);
        sut.HasActiveWorkflow.Should().BeFalse();
        sut.ActiveProgress.Should().BeNull();
        wfMock.Verify(w => w.CancelWorkflow(), Times.Once);

        var titleBeforeDispose = sut.Title;
        sut.Dispose();
        sut.Dispose();
        loc.SetLanguage("vi");
        sut.Title.Should().Be(titleBeforeDispose);
    }
}
