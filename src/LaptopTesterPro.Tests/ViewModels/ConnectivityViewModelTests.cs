using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class ConnectivityViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new ConnectivityViewModel();
        sut.Should().NotBeNull();
    }
}
