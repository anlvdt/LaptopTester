using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class USBTestServiceTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new USBTestService();
        sut.Should().NotBeNull();
    }
}
