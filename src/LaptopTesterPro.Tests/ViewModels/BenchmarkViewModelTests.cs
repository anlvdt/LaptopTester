using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class BenchmarkViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new BenchmarkViewModel();
        sut.Should().NotBeNull();
    }
}
