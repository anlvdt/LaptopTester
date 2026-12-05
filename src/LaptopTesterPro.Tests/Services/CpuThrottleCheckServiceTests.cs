using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class CpuThrottleCheckServiceTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new CpuThrottleCheckService();
        sut.Should().NotBeNull();
    }
}
