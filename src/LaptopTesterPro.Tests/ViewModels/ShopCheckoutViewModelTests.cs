using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

/// <summary>
/// Coverage for Shop Checkout wizard VM (v3.6). Satisfies TestCoverageAudit baseline.
/// </summary>
[Collection("TestResultsStore")]
public class ShopCheckoutViewModelTests
{
    private static ShopCheckoutSession MakeSession(int score = 82, string band = "Healthy") =>
        new(
            SessionId: "abc123def456",
            StartedAt: DateTime.UtcNow.AddMinutes(-2),
            CompletedAt: DateTime.UtcNow,
            Mode: ShopCheckoutMode.Sell,
            Note: "SKU-1",
            Drivers: null,
            Startup: null,
            AntiFake: null,
            Battery: new BatteryInfo(80000, 72000, 90, 120, 90.0, "OK"),
            Hardware: null,
            OverallScore: score,
            VerdictBand: band,
            VerdictBrushKey: score >= 80 ? "Success" : "WarningLight",
            RiskBullets: new[] { "All clear for shop floor checks" },
            ModuleErrors: Array.Empty<string>());

    private static ShopCheckoutViewModel CreateSut(
        Mock<IShopCheckoutService>? checkout = null,
        ILocalizationService? loc = null)
    {
        checkout ??= new Mock<IShopCheckoutService>();
        return new ShopCheckoutViewModel(
            checkout.Object,
            reportService: null,
            historyService: null,
            localization: loc ?? new LocalizationService());
    }

    [Fact]
    public void ShouldInstantiate_WithDefaultContextStep()
    {
        var sut = CreateSut();

        sut.Should().NotBeNull();
        sut.CurrentStep.Should().Be(1);
        sut.IsContextStep.Should().BeTrue();
        sut.IsRunning.Should().BeFalse();
        sut.HasSession.Should().BeFalse();
        sut.MaskSensitiveData.Should().BeTrue(); // shop default ON
        sut.IsSellMode.Should().BeTrue();
        sut.Modules.Should().HaveCount(7);
        sut.StepIndicator.Should().Be("1/4");
    }

    [Fact]
    public void BuyMode_ClearsSellMode()
    {
        var sut = CreateSut();
        sut.IsBuyMode = true;
        sut.IsBuyMode.Should().BeTrue();
        sut.IsSellMode.Should().BeFalse();
    }

    [Fact]
    public void SelectModeCommands_SwitchSellAndBuyModesCleanly()
    {
        var sut = CreateSut();
        sut.SelectBuyModeCommand.Execute(null);
        sut.IsBuyMode.Should().BeTrue();
        sut.IsSellMode.Should().BeFalse();

        sut.SelectSellModeCommand.Execute(null);
        sut.IsSellMode.Should().BeTrue();
        sut.IsBuyMode.Should().BeFalse();
    }

    [Fact]
    public async Task StartSuiteAsync_OnSuccess_AppliesSessionAndGoesToVerdict()
    {
        var session = MakeSession(78, "Fair");
        var mock = new Mock<IShopCheckoutService>();
        mock.Setup(s => s.RunAsync(
                It.IsAny<ShopCheckoutRequest>(),
                It.IsAny<IProgress<ShopCheckoutProgress>?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(session);

        var sut = CreateSut(mock);

        await sut.StartSuiteCommand.ExecuteAsync(null);

        sut.IsRunning.Should().BeFalse();
        sut.HasSession.Should().BeTrue();
        sut.CurrentStep.Should().Be(3);
        sut.IsVerdictStep.Should().BeTrue();
        sut.OverallScore.Should().Be(78);
        sut.VerdictBrushKey.Should().Be("WarningLight");
        sut.RiskBullets.Should().ContainSingle();
        sut.ProgressPercent.Should().Be(100);

        mock.Verify(s => s.RunAsync(
            It.Is<ShopCheckoutRequest>(r => r.Mode == ShopCheckoutMode.Sell),
            It.IsAny<IProgress<ShopCheckoutProgress>?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task StartSuiteAsync_PassesBuyModeInRequest()
    {
        var mock = new Mock<IShopCheckoutService>();
        mock.Setup(s => s.RunAsync(
                It.IsAny<ShopCheckoutRequest>(),
                It.IsAny<IProgress<ShopCheckoutProgress>?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakeSession());

        var sut = CreateSut(mock);
        sut.IsBuyMode = true;
        sut.Note = "  eval-42  ";

        await sut.StartSuiteCommand.ExecuteAsync(null);

        mock.Verify(s => s.RunAsync(
            It.Is<ShopCheckoutRequest>(r =>
                r.Mode == ShopCheckoutMode.Buy && r.Note == "eval-42"),
            It.IsAny<IProgress<ShopCheckoutProgress>?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GoToExport_RequiresSession()
    {
        var sut = CreateSut();
        sut.GoToExportCommand.Execute(null);
        sut.CurrentStep.Should().Be(1);

        var mock = new Mock<IShopCheckoutService>();
        mock.Setup(s => s.RunAsync(
                It.IsAny<ShopCheckoutRequest>(),
                It.IsAny<IProgress<ShopCheckoutProgress>?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakeSession());
        var withSession = CreateSut(mock);
        await withSession.StartSuiteCommand.ExecuteAsync(null);

        withSession.GoToExportCommand.Execute(null);
        withSession.CurrentStep.Should().Be(4);
        withSession.IsExportStep.Should().BeTrue();
    }

    [Fact]
    public async Task BackFromVerdict_ReturnsToContext()
    {
        var mock = new Mock<IShopCheckoutService>();
        mock.Setup(s => s.RunAsync(
                It.IsAny<ShopCheckoutRequest>(),
                It.IsAny<IProgress<ShopCheckoutProgress>?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakeSession());

        var sut = CreateSut(mock);
        await sut.StartSuiteCommand.ExecuteAsync(null);
        sut.CurrentStep.Should().Be(3);

        sut.BackFromVerdictCommand.Execute(null);
        sut.CurrentStep.Should().Be(1);
        sut.IsContextStep.Should().BeTrue();
    }

    [Fact]
    public void CheckoutAnother_ClearsState()
    {
        var sut = CreateSut();
        sut.Note = "x";
        sut.OverallScore = 50;
        sut.HasSession = true;
        sut.CurrentStep = 4;

        sut.CheckoutAnotherCommand.Execute(null);

        sut.CurrentStep.Should().Be(1);
        sut.Note.Should().BeEmpty();
        sut.HasSession.Should().BeFalse();
        sut.OverallScore.Should().Be(0);
        sut.RiskBullets.Should().BeEmpty();
        sut.MaskSensitiveData.Should().BeTrue();
    }

    [Fact]
    public void BuildBuyerReport_keeps_risks_in_module_details_not_fake_test_rows()
    {
        var method = typeof(ShopCheckoutViewModel).GetMethod(
            "BuildBuyerReport",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        method.Should().NotBeNull();
        var report = (FullTestReport)method!.Invoke(null, new object[] { MakeSession(62, "Critical") })!;

        report.TotalTests.Should().Be(6);
        report.TestResults.Should().NotContain(r => r.TestName == "Risk");
        report.TestResults.Single(r => r.TestName == "Shop Checkout Score")
            .Status.Should().Be(TestStatus.Failed);
    }

    [Fact]
    public void Deactivate_UnsubscribesFromLocalizationLanguageChanged()
    {
        var loc = new LocalizationService();
        var sut = CreateSut(loc: loc);
        var initialStatus = sut.StatusText;

        sut.Deactivate();
        loc.SetLanguage("en");

        sut.StatusText.Should().Be(initialStatus);
    }

    [Fact]
    public async Task StartSuiteAsync_WhenDeactivatedBeforeCompletion_DoesNotApplySession()
    {
        var tcs = new TaskCompletionSource<ShopCheckoutSession>();
        var mock = new Mock<IShopCheckoutService>();
        mock.Setup(s => s.RunAsync(
                It.IsAny<ShopCheckoutRequest>(),
                It.IsAny<IProgress<ShopCheckoutProgress>?>(),
                It.IsAny<CancellationToken>()))
            .Returns(tcs.Task);

        using var sut = CreateSut(mock);

        var runTask = sut.StartSuiteCommand.ExecuteAsync(null);
        sut.IsRunning.Should().BeTrue();
        sut.CurrentStep.Should().Be(2);

        sut.Deactivate();
        tcs.SetResult(MakeSession(90, "Healthy"));
        await runTask;

        sut.IsRunning.Should().BeFalse();
        sut.HasSession.Should().BeFalse();
        sut.CurrentStep.Should().Be(2);
    }

    [Fact]
    public void Dispose_IsIdempotent()
    {
        var sut = CreateSut();
        var act = () =>
        {
            sut.Dispose();
            sut.Dispose();
        };
        act.Should().NotThrow();
    }

    [Fact]
    public async Task StartSuiteAsync_ResolvesAntiFakePipeBullets_StorageDetail_AndPrimaryGpu()
    {
        var loc = new LocalizationService();
        loc.SetLanguageWithoutNotify("en");

        var hw = new HardwareReport(
            System: new SystemInfo("Asus", "ROG", "SN99", "1.0", "Win11"),
            Cpu: new CpuInfo("Ryzen 7", "AMD", 8, 16, 4500, "x64"),
            Ram: new RamInfo(16L * 1024 * 1024 * 1024, 4800, "DDR5", 2, "DDR5"),
            Gpus: new List<GpuInfo>
            {
                new("AMD Radeon(TM) Graphics", "AMD", 512L * 1024 * 1024, "31.0"),
                new("NVIDIA GeForce RTX 4060 Laptop GPU", "NVIDIA", 8L * 1024 * 1024 * 1024, "551.86")
            },
            Storages: new List<StorageInfo>(),
            Battery: null,
            ScanTime: DateTime.UtcNow);

        var session = new ShopCheckoutSession(
            SessionId: "s-storage-1",
            StartedAt: DateTime.UtcNow.AddSeconds(-5),
            CompletedAt: DateTime.UtcNow,
            Mode: ShopCheckoutMode.Buy,
            Note: "",
            Drivers: null,
            Startup: null,
            AntiFake: null,
            Battery: null,
            Hardware: hw,
            OverallScore: 65,
            VerdictBand: "Fair",
            VerdictBrushKey: "WarningLight",
            RiskBullets: new[]
            {
                "Anti-fake: risk High (antifake.spoofing.toolDetected|CheatEngine, antifake.spoofing.directoryFound|C:\\tools\\spoof)",
                "Storage: SMART health unavailable (drive could not be read)"
            },
            ModuleErrors: Array.Empty<string>(),
            Storage: new StorageHealthInfo("C:", 0, 0, 0, "Cannot read"));

        var mock = new Mock<IShopCheckoutService>();
        mock.Setup(s => s.RunAsync(
                It.IsAny<ShopCheckoutRequest>(),
                It.IsAny<IProgress<ShopCheckoutProgress>?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(session);

        using var sut = CreateSut(mock, loc);
        await sut.StartSuiteCommand.ExecuteAsync(null);

        sut.DetailHardware.Should().Contain("NVIDIA GeForce RTX 4060 Laptop GPU");
        sut.DetailStorage.Should().Contain("C:").And.Contain("SMART");
        sut.RiskBullets.Should().HaveCount(2);
        sut.RiskBullets[0].Should().Contain("CheatEngine").And.NotContain("antifake.spoofing.toolDetected|");
        sut.RiskBullets[0].Should().Contain(@"C:\tools\spoof").And.NotContain("antifake.spoofing.directoryFound|");
        sut.RiskBullets[1].Should().Contain("C:").And.Contain("SMART");
    }

    [Fact]
    public void BuildBuyerReport_WithStorage_IncludesStorageRow()
    {
        var method = typeof(ShopCheckoutViewModel).GetMethod(
            "BuildBuyerReport",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        method.Should().NotBeNull();

        var session = MakeSession(88, "Healthy") with
        {
            Storage = new StorageHealthInfo("C:", 95, 36, 400, "Healthy")
        };

        var report = (FullTestReport)method!.Invoke(null, new object[] { session })!;

        report.TotalTests.Should().Be(7);
        report.TestResults.Should().ContainSingle(r => r.TestName == "Storage" && r.Status == TestStatus.Passed);
    }
}
