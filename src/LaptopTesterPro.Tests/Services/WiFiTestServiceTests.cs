using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class WiFiTestServiceTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new WiFiTestService();
        sut.Should().NotBeNull();
    }
}
