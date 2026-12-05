using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class BluetoothTestServiceTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new BluetoothTestService(new LocalizationService());
        sut.Should().NotBeNull();
    }
}
