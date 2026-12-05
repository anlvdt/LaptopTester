using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class ReportServiceTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new ReportService(new LocalizationService());
        sut.Should().NotBeNull();
    }
}
