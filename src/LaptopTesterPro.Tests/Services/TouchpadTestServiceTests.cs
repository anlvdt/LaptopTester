using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class TouchpadTestServiceTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new TouchpadTestService();
        sut.Should().NotBeNull();
    }
}
