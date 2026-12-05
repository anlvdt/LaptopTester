using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class SettingsViewModelTests
{
    [Fact]
    public void Type_ShouldBeDefined()
    {
        typeof(SettingsViewModel).Should().NotBeNull();
    }
}
