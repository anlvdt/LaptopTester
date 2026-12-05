using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class HardwareViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new HardwareViewModel(new Moq.Mock<IHardwareService>().Object);
        sut.Should().NotBeNull();
    }
}
