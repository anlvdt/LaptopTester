using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class MicrophoneTestServiceTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new MicrophoneTestService();
        sut.Should().NotBeNull();
    }
}
