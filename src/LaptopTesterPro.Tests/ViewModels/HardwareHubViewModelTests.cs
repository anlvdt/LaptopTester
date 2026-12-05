using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class HardwareHubViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new HardwareHubViewModel(new LocalizationService());
        sut.Should().NotBeNull();
    }
}
