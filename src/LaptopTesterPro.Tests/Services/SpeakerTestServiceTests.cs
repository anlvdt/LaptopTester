using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class SpeakerTestServiceTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new SpeakerTestService();
        sut.Should().NotBeNull();
    }
}
