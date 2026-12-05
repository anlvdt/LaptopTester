using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class WorkflowServiceTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new WorkflowService();
        sut.Should().NotBeNull();
    }
}
