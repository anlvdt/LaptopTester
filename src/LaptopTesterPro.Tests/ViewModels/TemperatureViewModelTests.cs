using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class TemperatureViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new TemperatureViewModel(new TemperatureService());
        sut.Should().NotBeNull();
    }
}
