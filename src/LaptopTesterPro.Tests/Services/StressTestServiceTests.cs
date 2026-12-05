using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class StressTestServiceTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new StressTestService();
        sut.Should().NotBeNull();
    }
}
