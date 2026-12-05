using FluentAssertions;
using Xunit;

namespace LaptopTesterPro.Tests.UI;

public class ShopCheckoutViewBindingTests
{
    [Fact]
    public void StepIndicatorBinding_IsOneWay_BecauseTheViewModelPropertyIsComputed()
    {
        var root = FindSolutionRoot();
        var viewPath = Path.Combine(root, "src", "LaptopTesterPro.UI", "Views", "ShopCheckoutView.xaml");

        File.ReadAllText(viewPath)
            .Should().Contain("{Binding StepIndicator, Mode=OneWay}");
    }

    private static string FindSolutionRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "src", "LaptopTesterPro.sln")))
                return directory.FullName;
            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not find the LaptopTesterPro solution root.");
    }
}
