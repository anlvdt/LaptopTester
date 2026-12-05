using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;

namespace LaptopTesterPro.Tests.ViewModels;

public class StartupAuditViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new StartupAuditViewModel(
            new Mock<IStartupAuditService>().Object,
            new LocalizationService());

        sut.Should().NotBeNull();
        sut.IsBusy.Should().BeFalse();
        sut.HasResult.Should().BeFalse();
        sut.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task AnalyzeCommand_AppliesReportFromService()
    {
        var report = new StartupAuditReport(
            TotalItems: 2,
            MediumRiskCount: 1,
            LowRiskCount: 1,
            UnknownRiskCount: 0,
            HealthScore: 83,
            Verdict: "Good",
            Items: new List<StartupAuditItem>
            {
                new("evil", @"C:\Temp\evil.exe", StartupLocationKind.HkcuRun,
                    "HKCU\\…\\Run", StartupRiskHint.Medium, "Runs from a temporary or download-like path"),
                new("OneDrive", @"C:\Program Files\Microsoft OneDrive\OneDrive.exe",
                    StartupLocationKind.HkcuRun, "HKCU\\…\\Run", StartupRiskHint.Low, "Known Microsoft / system path or name")
            },
            ScannedAt: DateTime.Now,
            Error: null);

        var mock = new Mock<IStartupAuditService>();
        mock.Setup(s => s.AnalyzeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(report);

        var sut = new StartupAuditViewModel(mock.Object, new LocalizationService());

        await sut.AnalyzeCommand.ExecuteAsync(null);

        sut.HasResult.Should().BeTrue();
        sut.IsBusy.Should().BeFalse();
        sut.HealthScore.Should().Be(83);
        sut.TotalItems.Should().Be(2);
        sut.MediumRiskCount.Should().Be(1);
        sut.HasItems.Should().BeTrue();
        sut.Items.Should().HaveCount(2);
        // RiskHint/RiskReason are localized at display time (startupAudit.risk.* keys);
        // English fallback (default culture in tests) maps Medium -> "Warning".
        sut.Items.Should().ContainSingle(i => i.Name == "evil" && i.RiskLevel == "Medium")
            .Which.RiskHint.Should().BeOneOf("Warning", "Cảnh báo");
    }
}
