using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class CameraTestServiceTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new CameraTestService();
        sut.Should().NotBeNull();
    }
}
