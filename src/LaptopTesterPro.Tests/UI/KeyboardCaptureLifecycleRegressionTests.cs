using FluentAssertions;
using LaptopTesterPro.Tests.Helpers;

namespace LaptopTesterPro.Tests.UI;

public class KeyboardCaptureLifecycleRegressionTests
{
    [Fact]
    public void ThreadFilter_IgnoresMessagesAfterKeyboardViewLeavesVisualTree()
    {
        var sourceRoot = AuditHelper.GetSourceRoot();
        var source = File.ReadAllText(Path.Combine(
            sourceRoot,
            "LaptopTesterPro.UI",
            "Views",
            "KeyboardTestView.xaml.cs"));

        var handlerStart = source.IndexOf(
            "private void ComponentDispatcher_ThreadFilterMessage",
            StringComparison.Ordinal);
        handlerStart.Should().BeGreaterThanOrEqualTo(0);

        var nextMethod = source.IndexOf(
            "private static int MapExtendedVk",
            handlerStart,
            StringComparison.Ordinal);
        nextMethod.Should().BeGreaterThan(handlerStart);
        var handler = source[handlerStart..nextMethod];
        handler.Should().Contain("if (!IsLoaded || !IsVisible)");
        var firstHandledAssignment = handler.IndexOf("handled = true", StringComparison.Ordinal);
        firstHandledAssignment.Should().BeGreaterThanOrEqualTo(0);
        handler.IndexOf("if (!IsLoaded || !IsVisible)", StringComparison.Ordinal)
            .Should().BeLessThan(firstHandledAssignment);
    }
}
