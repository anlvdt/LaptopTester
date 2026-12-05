using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class AntiFakeViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new AntiFakeViewModel(new Moq.Mock<IHardwareService>().Object, new Moq.Mock<IAntiFakeService>().Object, new LocalizationService());
        sut.Should().NotBeNull();
    }
}
