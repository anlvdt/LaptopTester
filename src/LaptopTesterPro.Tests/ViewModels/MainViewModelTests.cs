using FluentAssertions;
using LaptopTesterPro.UI.ViewModels;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class MainViewModelTests
{
    [Fact]
    public void Type_ShouldBeDefined()
    {
        typeof(MainViewModel).Should().NotBeNull();
        typeof(MainViewModel).IsSubclassOf(typeof(CommunityToolkit.Mvvm.ComponentModel.ObservableObject))
            .Should().BeTrue();
    }
}
