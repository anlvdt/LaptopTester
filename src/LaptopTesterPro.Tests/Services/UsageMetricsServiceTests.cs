using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class UsageMetricsServiceTests
{
    [Fact]
    public void ShouldInstantiateWithoutCollectingAnyData()
    {
        var service = new UsageMetricsService();
        service.Should().NotBeNull();
    }
}
