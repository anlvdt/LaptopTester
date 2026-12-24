using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class CrossCheckUiIntegrationTests
{
    private sealed class StubCheckoutService : IShopCheckoutService
    {
        public Task<ShopCheckoutSession> RunAsync(
            ShopCheckoutRequest request,
            IProgress<ShopCheckoutProgress>? progress = null,
            CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();
    }

    [Fact]
    public void ReportViewModel_DowngradesChargerFailedWhenBatteryIsAbnormal()
    {
        var store = TestResultsStore.Instance;
        store.ClearAll();
        try
        {
            store.UpdateContext(ctx =>
            {
                ctx.Battery = new BatteryInfo(44600, 44600, 0, 13, 0, "Charging") { IsOnAcPower = true, VoltageV = 6.6 };
                ctx.IsOnAcPower = true;
            });
            store.UpdateResult(TestNames.Battery, TestStatus.Failed, "0% 6.6V", TestSource.Manual);
            store.UpdateResult(TestNames.Charger, TestStatus.Failed, "0W", TestSource.Manual);

            var loc = new LocalizationService();
            loc.SetLanguage("vi");
            using var vm = new ReportViewModel(null, null, localization: loc);

            var chargerRow = vm.TestResults.FirstOrDefault(r => r.TestKey == TestNames.Charger);
            chargerRow.Should().NotBeNull();
            chargerRow!.Status.Should().Be(TestStatus.Warning);
            vm.HasCrossCheckFindings.Should().BeTrue();
            vm.CrossCheckFindings.Should().Contain(f => f.RuleId == "CT-01");
        }
        finally
        {
            store.ClearAll();
        }
    }

    [Fact]
    public void GuidedCheckViewModel_DowngradesExplainedPeripheralFailureToYellow()
    {
        var store = TestResultsStore.Instance;
        store.ClearAll();
        try
        {
            store.UpdateContext(ctx =>
            {
                ctx.MicrophoneStatus = new MicrophoneStatusSnapshot(
                    MicrophoneMuteState.PrivacyBlocked, false, 1f, true, false, true);
            });

            var loc = new LocalizationService();
            loc.SetLanguage("en");
            using var vm = new GuidedCheckViewModel(new StubCheckoutService(), localization: loc);

            // Inject a clean session directly via private field so we test BuildPlainSummaryAndVerdict deterministically
            var sessionField = typeof(GuidedCheckViewModel).GetField("_session", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            sessionField.Should().NotBeNull();
            sessionField!.SetValue(vm, new ShopCheckoutSession(
                SessionId: "s1",
                StartedAt: DateTime.UtcNow,
                CompletedAt: DateTime.UtcNow,
                Mode: ShopCheckoutMode.Buy,
                Note: null,
                Drivers: null,
                Startup: null,
                AntiFake: null,
                Battery: null,
                Hardware: null,
                OverallScore: 95,
                VerdictBand: "Healthy",
                VerdictBrushKey: "Success",
                RiskBullets: Array.Empty<string>(),
                ModuleErrors: Array.Empty<string>(),
                Storage: null));

            var micItem = vm.PeripheralItems.First(p => p.TestNameKey == TestNames.Microphone);
            micItem.Status = TestStatus.Failed;

            vm.BuildPlainSummaryAndVerdict();

            vm.HasCrossCheckFindings.Should().BeTrue();
            vm.CrossCheckFindings.Should().Contain(f => f.RuleId == "CT-03");
            vm.VerdictLevel.Should().Be("Yellow");
        }
        finally
        {
            store.ClearAll();
        }
    }

    [Fact]
    public void SettingsViewModel_StarButtonText_FollowsLanguageSwitch()
    {
        var loc = new LocalizationService();
        loc.SetLanguage("vi");
        var settings = new SettingsService();
        using var vm = new SettingsViewModel(settings, loc);

        var viText = vm.StarButtonText;
        loc.SetLanguage("en");
        var enText = vm.StarButtonText;

        viText.Should().Be("Tặng sao GitHub");
        enText.Should().Be("Star on GitHub");
    }
}
