using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class BatteryTestServiceTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new BatteryTestService(new LocalizationService());
        sut.Should().NotBeNull();
    }
}
