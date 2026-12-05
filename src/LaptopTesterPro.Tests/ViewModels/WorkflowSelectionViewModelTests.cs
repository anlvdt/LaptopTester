using FluentAssertions;
using LaptopTesterPro.UI.ViewModels;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class WorkflowSelectionViewModelTests
{
    [Fact]
    public void Type_ShouldBeDefined()
    {
        typeof(WorkflowSelectionViewModel).Should().NotBeNull();
    }
}
