using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class DeviceHubViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new DeviceHubViewModel(new LocalizationService());
        sut.Should().NotBeNull();
    }
}
