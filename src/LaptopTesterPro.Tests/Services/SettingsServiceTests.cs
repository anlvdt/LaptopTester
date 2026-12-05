using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class SettingsServiceTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new SettingsService();
        sut.Should().NotBeNull();
    }
}
