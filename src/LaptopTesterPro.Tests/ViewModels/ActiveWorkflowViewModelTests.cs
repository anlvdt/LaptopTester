using FluentAssertions;
using LaptopTesterPro.UI.ViewModels;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class ActiveWorkflowViewModelTests
{
    [Fact]
    public void Type_ShouldBeDefined()
    {
        typeof(ActiveWorkflowViewModel).Should().NotBeNull();
    }
}
