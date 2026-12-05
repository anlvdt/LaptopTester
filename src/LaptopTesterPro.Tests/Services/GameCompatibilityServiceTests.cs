using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class GameCompatibilityServiceTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new GameCompatibilityService(new LocalizationService());
        sut.Should().NotBeNull();
    }
}
