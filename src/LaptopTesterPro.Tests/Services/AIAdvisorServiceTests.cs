using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class AIAdvisorServiceTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new AIAdvisorService(new SettingsService());
        sut.Should().NotBeNull();
    }
}
