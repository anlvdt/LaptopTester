using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class LicenseCheckServiceTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new LicenseCheckService(new LocalizationService());
        sut.Should().NotBeNull();
    }
}
