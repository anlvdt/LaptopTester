using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

using LaptopTesterPro.Core.Models;
using LaptopTesterPro.UI.Services;

namespace LaptopTesterPro.Tests.ViewModels;

[Collection("TestResultsStore")]
public class StorageTestViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        using var sut = new StorageTestViewModel();
        sut.Should().NotBeNull();
    }

    [Fact]
    public async Task RunSpeedTestAsync_And_StopTest_HandleCancellationAndDispose()
    {
        var tcs = new TaskCompletionSource<StorageSpeedResult>();
        var storageMock = new Mock<IStorageTestService>();
        storageMock.Setup(s => s.GetDrivesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StorageDriveInfo>
            {
                new("C:", "Samsung SSD", "NVMe", 512L * 1024 * 1024 * 1024, 256L * 1024 * 1024 * 1024, "NTFS")
            });
        storageMock.Setup(s => s.RunSpeedTestAsync("C:", It.IsAny<CancellationToken>()))
            .Returns((string _, CancellationToken ct) =>
            {
                ct.Register(() => tcs.TrySetCanceled(ct));
                return tcs.Task;
            });

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        using var sut = new StorageTestViewModel(storageMock.Object, localization: locMock.Object, smartDataReader: _ => null);
        await sut.RefreshDrivesCommand.ExecuteAsync(null);
        sut.SelectedDrive.Should().NotBeNull();

        var runTask = sut.RunSpeedTestCommand.ExecuteAsync(null);
        sut.IsTesting.Should().BeTrue();

        sut.StopTestCommand.Execute(null);
        await runTask;

        sut.IsTesting.Should().BeFalse();
        sut.StatusMessage.Should().Be("storage.testStopped");

        sut.Dispose();
        sut.Dispose();
    }

    [Theory]
    [InlineData("Cannot read")]
    [InlineData("Unavailable")]
    public async Task CheckHealthAsync_SmartUnavailable_PublishesWarningInsteadOfPassedZeroPercent(string reportedStatus)
    {
        var storageMock = new Mock<IStorageTestService>();
        storageMock.Setup(s => s.GetDrivesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StorageDriveInfo>
            {
                new("Z:", "Virtual SSD", "NVMe", 512L * 1024 * 1024 * 1024, 256L * 1024 * 1024 * 1024, "NTFS")
            });
        storageMock.Setup(s => s.GetHealthInfoAsync("Z:", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StorageHealthInfo("Z:", 0, 0, 0, reportedStatus));

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        using var sut = new StorageTestViewModel(storageMock.Object, localization: locMock.Object, smartDataReader: _ => null);
        await sut.RefreshDrivesCommand.ExecuteAsync(null);
        await sut.CheckHealthCommand.ExecuteAsync(null);

        sut.HasSMARTData.Should().BeFalse();
        var storeEntry = TestResultsStore.Instance.GetResult(TestNames.Storage);
        storeEntry.Should().NotBeNull();
        storeEntry!.Status.Should().Be(TestStatus.Warning);
        storeEntry.Details.Should().NotContain("SMART 0%");

        // Also verify ApplyWmiSmartData marks zero/unavailable telemetry as HasSMARTData=false + Warning
        var applyWmi = typeof(StorageTestViewModel).GetMethod(
            "ApplyWmiSmartData",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var updateStore = typeof(StorageTestViewModel).GetMethod(
            "UpdateStoreFromSmartHealth",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        applyWmi.Should().NotBeNull();
        updateStore.Should().NotBeNull();

        applyWmi!.Invoke(sut, new object[] { new SmartData { HealthPercent = 0, HealthStatus = reportedStatus } });
        updateStore!.Invoke(sut, Array.Empty<object>());

        sut.HasSMARTData.Should().BeFalse();
        var wmiEntry = TestResultsStore.Instance.GetResult(TestNames.Storage);
        wmiEntry!.Status.Should().Be(TestStatus.Warning);
        wmiEntry.Details.Should().NotContain("SMART 0%");
    }

    [Fact]
    public void ApplyWmiSmartData_WithConflict_PublishesWarningInsteadOfFailed()
    {
        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        using var sut = new StorageTestViewModel(null, localization: locMock.Object);
        var applyWmi = typeof(StorageTestViewModel).GetMethod(
            "ApplyWmiSmartData",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var updateStore = typeof(StorageTestViewModel).GetMethod(
            "UpdateStoreFromSmartHealth",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

        var conflictData = new SmartData
        {
            Model = "Test NVMe",
            IsNVMe = true,
            HealthPercent = 97,
            HealthStatus = "Needs Verification",
            VerificationConfidence = SmartVerificationConfidence.Conflict,
            ConflictWarning = "WMI: 0% vs LHM: 97%",
            SourceReadings = new List<SmartSourceReading>
            {
                new("LibreHardwareMonitor", 85, true, 97, "Good"),
                new("Windows Storage WMI", 60, true, 0, "Critical")
            }
        };

        applyWmi.Invoke(sut, new object[] { conflictData });
        updateStore.Invoke(sut, Array.Empty<object>());

        sut.VerificationConfidence.Should().Be(SmartVerificationConfidence.Conflict);
        sut.HasConflictWarning.Should().BeTrue();
        sut.SourceReadingsDisplay.Should().HaveCount(2);
        var entry = TestResultsStore.Instance.GetResult(TestNames.Storage);
        entry.Should().NotBeNull();
        entry!.Status.Should().Be(TestStatus.Warning);
    }

    [Fact]
    public void SelectedDriveChanged_UpdatesDriveTypeFlagsAndResetsStaleSpeedMetrics()
    {
        using var sut = new StorageTestViewModel();
        sut.SelectedDrive = new StorageDriveDisplay("C:", "Primary NVMe", "NVMe SSD", 256L * 1024 * 1024 * 1024, 100L * 1024 * 1024 * 1024, "NTFS");
        sut.IsNVMe.Should().BeTrue();
        sut.IsHDD.Should().BeFalse();

        sut.ReadSpeed = 2400;
        sut.WriteSpeed = 1800;
        sut.RandomReadIOPS = 120000;
        sut.RandomWriteIOPS = 90000;

        sut.SelectedDrive = new StorageDriveDisplay("D:", "Backup HDD", "HDD", 1024L * 1024 * 1024 * 1024, 500L * 1024 * 1024 * 1024, "NTFS");
        sut.IsNVMe.Should().BeFalse();
        sut.IsHDD.Should().BeTrue();
        sut.ReadSpeed.Should().Be(0);
        sut.WriteSpeed.Should().Be(0);
        sut.RandomReadIOPS.Should().Be(0);
        sut.RandomWriteIOPS.Should().Be(0);
    }

    [Theory]
    [InlineData("NVMe", 180.0, 160.0, "Slow", TestStatus.Warning)]
    [InlineData("HDD", 90.0, 85.0, "Good", TestStatus.Passed)]
    public async Task RunSpeedTestAsync_GradesThroughputByBusAndUpdatesStore(
        string driveType, double readMBps, double writeMBps, string expectedVerdict, TestStatus expectedStatus)
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var storageMock = new Mock<IStorageTestService>();
            storageMock.Setup(s => s.GetDrivesAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<StorageDriveInfo>
                {
                    new("C:", $"Test {driveType}", driveType, 512L * 1024 * 1024 * 1024, 256L * 1024 * 1024 * 1024, "NTFS")
                });
            storageMock.Setup(s => s.RunSpeedTestAsync("C:", It.IsAny<CancellationToken>()))
                .ReturnsAsync(new StorageSpeedResult("C:", readMBps, writeMBps, 10000, 8000));

            var locMock = new Mock<ILocalizationService>();
            locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

            using var sut = new StorageTestViewModel(storageMock.Object, localization: locMock.Object, smartDataReader: _ => null);
            await sut.RefreshDrivesCommand.ExecuteAsync(null);
            await sut.RunSpeedTestCommand.ExecuteAsync(null);

            sut.ReadSpeedVerdictLevel.Should().Be(expectedVerdict);
            var stored = TestResultsStore.Instance.GetResult(TestNames.Storage);
            stored.Should().NotBeNull();
            stored!.Status.Should().Be(expectedStatus);
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public void ApplyWmiSmartData_ZeroHealthWithHasSmartData_RecordsFailedAndHighFailureRisk()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var locMock = new Mock<ILocalizationService>();
            locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

            using var sut = new StorageTestViewModel(null, localization: locMock.Object);
            var applyWmi = typeof(StorageTestViewModel).GetMethod(
                "ApplyWmiSmartData",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            var updateStore = typeof(StorageTestViewModel).GetMethod(
                "UpdateStoreFromSmartHealth",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

            var deadSsd = new SmartData
            {
                Model = "Worn SSD",
                IsNVMe = true,
                HasSmartData = true,
                HealthPercent = 0,
                HealthStatus = "Critical",
                PercentageUsed = 100,
                VerificationConfidence = SmartVerificationConfidence.High
            };

            deadSsd.FailureRiskLevel.Should().Be("High");

            applyWmi.Invoke(sut, new object[] { deadSsd });
            updateStore.Invoke(sut, Array.Empty<object>());

            sut.HasSMARTData.Should().BeTrue();
            sut.FailureRiskLevel.Should().Be("High");
            TestResultsStore.Instance.GetResult(TestNames.Storage)!.Status.Should().Be(TestStatus.Failed);
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }
}
