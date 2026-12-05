using FluentAssertions;
using LaptopTesterPro.Tests.Helpers;

namespace LaptopTesterPro.Tests.UI;

public class KeyboardNavigationCleanupRegressionTests
{
    [Fact]
    public void MainNavigation_ExplicitlyStopsOutgoingKeyboardTest()
    {
        var sourceRoot = AuditHelper.GetSourceRoot();
        var source = File.ReadAllText(Path.Combine(
            sourceRoot,
            "LaptopTesterPro.UI",
            "ViewModels",
            "MainViewModel.cs"));

        source.Should().Contain("CurrentView is KeyboardTestViewModel keyboardVm");
        source.Should().Contain("keyboardVm.StopTestCommand.Execute(null)");
    }
}
