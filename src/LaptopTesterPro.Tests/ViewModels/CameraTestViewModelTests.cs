using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class CameraTestViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new CameraTestViewModel();
        sut.Should().NotBeNull();
    }
}
