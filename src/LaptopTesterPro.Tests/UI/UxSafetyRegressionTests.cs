using FluentAssertions;
using LaptopTesterPro.Tests.Helpers;

namespace LaptopTesterPro.Tests.UI;

/// <summary>
/// Static regression checks for UX safeguards that are easy to lose during
/// future XAML or navigation refactors.
/// </summary>
public class UxSafetyRegressionTests
{
    private static readonly string SourceRoot = AuditHelper.GetSourceRoot();

    private static string ReadUi(string relativePath) =>
        File.ReadAllText(Path.Combine(SourceRoot, "LaptopTesterPro.UI", relativePath));

    [Fact]
    public void KeyboardCapture_TakesPriorityOverGlobalShortcuts()
    {
        var source = ReadUi(Path.Combine("Views", "MainWindow.xaml.cs"));

        source.Should().Contain("IsKeyboardCaptureActive(mainVm)");
        source.Should().Contain("WaitingForKeyboardTest: true");
        source.IndexOf("IsKeyboardCaptureActive(mainVm)", StringComparison.Ordinal)
            .Should().BeLessThan(source.IndexOf("Keyboard.Modifiers == ModifierKeys.Control", StringComparison.Ordinal));
    }

    [Fact]
    public void FullScreenDisplayResult_IsAppliedToTestState()
    {
        var displayView = ReadUi(Path.Combine("Views", "DisplayTestView.xaml.cs"));
        var fullScreenWindow = ReadUi(Path.Combine("Views", "FullScreenTestWindow.xaml.cs"));

        displayView.Should().Contain("ApplyFullScreenResult(window)");
        displayView.Should().Contain("FullScreenTestWindow.DisplayTestResult.Passed");
        displayView.Should().Contain("FullScreenTestWindow.DisplayTestResult.Failed");
        fullScreenWindow.Should().Contain("Result = DisplayTestResult.Skipped");
    }

    [Fact]
    public void RiskyActions_RequireConfirmation()
    {
        ReadUi(Path.Combine("ViewModels", "TemperatureViewModel.cs"))
            .Should().Contain("temperature.stressConfirmMessage");
        ReadUi(Path.Combine("ViewModels", "ActiveWorkflowViewModel.cs"))
            .Should().Contain("ShowConfirmDialog");
    }

    [Fact]
    public void UpdateDialog_RequiresConfirmationBeforeRestarting()
    {
        var xaml = ReadUi(Path.Combine("Views", "UpdateDialog.xaml"));
        var codeBehind = ReadUi(Path.Combine("Views", "UpdateDialog.xaml.cs"));

        xaml.Should().Contain("AutomationId=\"UpdateNowButton\"");
        xaml.Should().Contain("AutomationId=\"UpdateLaterButton\"");
        codeBehind.Should().NotContain("Loaded +=");
        codeBehind.Should().Contain("UpdateBtn_Click");
    }

    [Fact]
    public void CoreButtons_KeepMinimumTouchTarget()
    {
        var styles = ReadUi(Path.Combine("Styles", "Theme.Buttons.xaml"));

        foreach (var style in new[] { "PrimaryButton", "SecondaryButton", "DangerButton", "SuccessButton" })
        {
            var styleStart = styles.IndexOf($"x:Key=\"{style}\"", StringComparison.Ordinal);
            styleStart.Should().BeGreaterThanOrEqualTo(0);
            styles.Substring(styleStart, Math.Min(900, styles.Length - styleStart))
                .Should().Contain("MinHeight\" Value=\"44\"");
        }
    }

    [Fact]
    public void CompactViews_RemainScrollable()
    {
        foreach (var view in new[] { "BIOSCheckView.xaml", "KeyboardTestView.xaml", "LicenseCheckView.xaml", "OnboardingView.xaml" })
        {
            ReadUi(Path.Combine("Views", view)).Should().Contain("<ScrollViewer");
        }
    }

    [Fact]
    public void DeferredViews_CanResolveSharedCornerRadius()
    {
        ReadUi("App.xaml").Should().Contain("x:Key=\"AppCornerRadius\"");
    }

    [Fact]
    public void Home_KeepsConciseAppIntroduction()
    {
        var dashboard = ReadUi(Path.Combine("Views", "DashboardView.xaml"));
        var mainWindow = ReadUi(Path.Combine("Views", "MainWindow.xaml"));

        dashboard.Should().Contain("Nav.Checkup");
        dashboard.Should().Contain("Dashboard.Subtitle");
        dashboard.Should().Contain("SystemModel");
        dashboard.Should().Contain("Dashboard.StartCheckup");
        dashboard.Should().Contain("DashboardStartGuidedCheckButton");
        mainWindow.Should().Contain("StatusGitHubLink");
        mainWindow.Should().Contain("StatusFacebookLink");
    }
}
