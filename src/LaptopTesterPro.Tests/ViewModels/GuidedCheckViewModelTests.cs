using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

[Collection("TestResultsStore")]
public class GuidedCheckViewModelTests
{
    [Fact]
    public void Constructor_AndPresetSelection_ConfigureMaskingAndStateCleanly()
    {
        var loc = new LocalizationService();
        loc.SetLanguageWithoutNotify("en");

        using var sut = new GuidedCheckViewModel(new Mock<IShopCheckoutService>().Object, localization: loc);

        sut.CurrentStep.Should().Be(1);
        sut.SelectedPreset.Should().Be(GuidedCheckPreset.BuyUsed);
        sut.MaskSensitiveData.Should().BeTrue();
        sut.PeripheralItems.Should().HaveCount(6);
        sut.Modules.Should().HaveCount(7);

        sut.SelectHealthCheckPresetCommand.Execute(null);
        sut.SelectedPreset.Should().Be(GuidedCheckPreset.HealthCheck);
        sut.MaskSensitiveData.Should().BeFalse();

        sut.SelectFullInspectionPresetCommand.Execute(null);
        sut.SelectedPreset.Should().Be(GuidedCheckPreset.FullInspection);
        sut.MaskSensitiveData.Should().BeTrue();
    }

    [Fact]
    public void BackStep_AndStartNewCheck_ResetWizardToStepOne()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguageWithoutNotify("vi");

            using var sut = new GuidedCheckViewModel(new Mock<IShopCheckoutService>().Object, localization: loc);
            var session = new ShopCheckoutSession(
                SessionId: "gc-vm-01",
                StartedAt: DateTime.UtcNow.AddSeconds(-3),
                CompletedAt: DateTime.UtcNow,
                Mode: ShopCheckoutMode.Buy,
                Note: "Test",
                Drivers: null,
                Startup: null,
                AntiFake: null,
                Battery: new BatteryInfo(50000, 46000, 80, 20, 92.0, "OK"),
                Hardware: null,
                OverallScore: 92,
                VerdictBand: "Healthy",
                VerdictBrushKey: "Success",
                RiskBullets: Array.Empty<string>(),
                ModuleErrors: Array.Empty<string>());

            sut.ApplySession(session);
            sut.CurrentStep.Should().Be(3);

            sut.SkipPeripheralsCommand.Execute(null);
            sut.CurrentStep.Should().Be(4);
            sut.IsGreenVerdict.Should().BeTrue();

            sut.BackStepCommand.Execute(null);
            sut.CurrentStep.Should().Be(3);

            sut.StartNewCheckCommand.Execute(null);
            sut.CurrentStep.Should().Be(1);
            sut.HasSession.Should().BeFalse();
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }
}
