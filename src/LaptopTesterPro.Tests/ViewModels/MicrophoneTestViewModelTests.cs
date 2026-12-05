using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class MicrophoneTestViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new MicrophoneTestViewModel();
        sut.Should().NotBeNull();
    }
}
