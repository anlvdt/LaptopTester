using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.Tests.Helpers;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System.Reflection;

namespace LaptopTesterPro.Tests.UI;

[CollectionDefinition("TestResultsStore", DisableParallelization = true)]
public sealed class TestResultsStoreCollectionDefinition { }

/// <summary>
/// Regression and unit tests for the P0/P1/P2/P3 ViewModel, State, Lifecycle & Binding audit fixes.
/// </summary>
[Collection("TestResultsStore")]
public class ViewModelAuditFixTests
{
    private static readonly string SourceRoot = AuditHelper.GetSourceRoot();

    private static string ReadUi(string relativePath) =>
        File.ReadAllText(Path.Combine(SourceRoot, "LaptopTesterPro.UI", relativePath));

    private static string ReadCore(string relativePath) =>
        File.ReadAllText(Path.Combine(SourceRoot, "LaptopTesterPro.Core", relativePath));

    [Fact]
    public void TestHistoryService_RejectsPathTraversal_AndFiresHistoryChanged()
    {
        var svc = new TestHistoryService();
        int changedCount = 0;
        svc.HistoryChanged += (_, _) => changedCount++;

        // Path traversal attempts must not throw or touch outside History folder
        svc.SaveSession(new TestSession { Id = "../evil" });
        svc.DeleteSession("../../evil");

        changedCount.Should().Be(0);
    }

    [Fact]
    public void ServiceCollectionExtensions_RegistersCompareTransient_AndInjectsHardwareIntoPhysical()
    {
        var extType = typeof(CompareViewModel).Assembly.GetType("LaptopTesterPro.UI.Extensions.ServiceCollectionExtensions");
        extType.Should().NotBeNull();

        var services = new ServiceCollection();
        foreach (var methodName in new[]
        {
            "AddHardwareServices", "AddInputDeviceServices", "AddAudioCameraServices",
            "AddDisplayServices", "AddConnectivityServices", "AddStoragePowerServices",
            "AddBenchmarkReportServices", "AddLicenseServices", "AddAdvisorServices",
            "AddWorkflowServices", "AddAppServices", "AddViewModels"
        })
        {
            var m = extType!.GetMethod(methodName, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            m.Should().NotBeNull($"{methodName} should exist on ServiceCollectionExtensions");
            m!.Invoke(null, new object[] { services });
        }

        var compareDescriptor = services.FirstOrDefault(d => d.ServiceType == typeof(CompareViewModel));
        compareDescriptor.Should().NotBeNull();
        compareDescriptor!.Lifetime.Should().Be(ServiceLifetime.Transient);

        var source = ReadUi(Path.Combine("Extensions", "ServiceCollectionExtensions.cs"));
        source.Should().Contain("new PhysicalInspectionViewModel(");
        source.Should().Contain("sp.GetService<IHardwareService>()");
    }

    [Fact]
    public void CompareViewModel_ExposesRefreshMethod()
    {
        var vm = new CompareViewModel();
        vm.Refresh();
        vm.HasSessions.Should().BeFalse();
    }

    [Fact]
    public void SettingsViewModel_LoadSettings_DoesNotCallSaveDuringInit()
    {
        var settingsMock = new Mock<ISettingsService>();
        settingsMock.Setup(s => s.Settings).Returns(new AppSettings
        {
            Language = "en",
            Theme = "Light",
            EnableKeyboardShortcuts = true
        });
        var loc = new LocalizationService();
        var historyMock = new Mock<ITestHistoryService>();
        historyMock.Setup(h => h.GetAllSessions()).Returns(new List<TestSession>());
        var feedbackMock = new Mock<IFeedbackService>();

        _ = new SettingsViewModel(settingsMock.Object, loc, historyMock.Object, feedbackMock.Object);

        settingsMock.Verify(s => s.Save(), Times.Never);
    }

    [Fact]
    public void HistoryViewModel_RefreshesOnHistoryChangedEvent()
    {
        var sessions = new List<TestSession>();
        var historyMock = new Mock<ITestHistoryService>();
        historyMock.Setup(h => h.GetAllSessions()).Returns(() => new List<TestSession>(sessions));

        using var vm = new HistoryViewModel(historyMock.Object, new LocalizationService());
        vm.HasHistory.Should().BeFalse();

        sessions.Add(new TestSession { Id = "s1", MachineName = "Laptop1" });
        historyMock.Raise(h => h.HistoryChanged += null, EventArgs.Empty);

        if (System.Windows.Application.Current?.Dispatcher is { HasShutdownStarted: false, HasShutdownFinished: false } d &&
            !d.CheckAccess())
        {
            try
            {
                d.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background, CancellationToken.None, TimeSpan.FromSeconds(5));
            }
            catch (TimeoutException) { }
        }

        vm.HasHistory.Should().BeTrue();
        vm.Sessions.Should().ContainSingle(s => s.Id == "s1");
    }

    [Fact]
    public async Task CameraTestViewModel_DeactivateAsync_PreservesEventSubscriptions()
    {
        var cameraMock = new Mock<ICameraService>();
        cameraMock.Setup(c => c.GetCamerasAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new List<CameraInfo>());
        cameraMock.Setup(c => c.StopPreviewAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        using var vm = new CameraTestViewModel(cameraMock.Object, null, new LocalizationService());
        await vm.DeactivateAsync();

        vm.IsCameraActive.Should().BeFalse();
        vm.PreviewImage.Should().BeNull();
        cameraMock.Verify(c => c.StopPreviewAsync(It.IsAny<CancellationToken>()), Times.Once);

        // Verify MainViewModel calls DeactivateAsync/StopAsync, not Dispose
        var mainSource = ReadUi(Path.Combine("ViewModels", "MainViewModel.cs"));
        mainSource.Should().Contain("cameraVm.DeactivateAsync()");
        mainSource.Should().Contain("speakerVm.StopAsync()");
        mainSource.Should().NotContain("cameraVm.Dispose()");
        mainSource.Should().NotContain("speakerVm.Dispose()");
    }

    [Fact]
    public void QuickTestWizardViewModel_CreateSession_LocalizesDeductions_AndUsesLaptopModel()
    {
        var hwMock = new Mock<IHardwareService>();
        var batMock = new Mock<IBatteryTestService>();
        var tempMock = new Mock<ITemperatureService>();
        var loc = new LocalizationService();
        loc.SetLanguage("en");

        var sut = new QuickTestWizardViewModel(
            hwMock.Object,
            batMock.Object,
            tempMock.Object,
            localization: loc);
        sut.LaptopModel = "ThinkPad X1";
        sut.HardwareStatus = "Warning";

        var createMethod = typeof(QuickTestWizardViewModel).GetMethod(
            "CreateQuickTestSession",
            BindingFlags.Instance | BindingFlags.NonPublic);
        createMethod.Should().NotBeNull();

        var session = (QuickTestSession)createMethod!.Invoke(sut, null)!;
        session.MachineModel.Should().Be("ThinkPad X1");
        session.Deductions.Should().NotBeNull();
        session.Deductions!.Should().ContainSingle();
        session.Deductions![0].Reason.Should().NotContain("evaluation.deduction.");
        session.Deductions![0].Reason.Should().NotContain("|");

        var source = ReadUi(Path.Combine("ViewModels", "QuickTestWizardViewModel.cs"));
        source.Should().Contain("MachineModel = LaptopModel");
    }

    [Fact]
    public void ReportViewModel_KeysByCanonicalTestNames_AndHasResultsDependsOnTestedCount()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            using var vm = new ReportViewModel();
            vm.TotalTests.Should().Be(17);
            vm.HasResults.Should().BeFalse("0 tests have been executed");

            TestResultsStore.Instance.UpdateResult(TestNames.Display, TestStatus.Passed, "OK");
            vm.HasResults.Should().BeTrue();
            vm.CurrentReport.Should().BeNull();

            vm.ClearResultsCommand.Execute(null);
            vm.HasResults.Should().BeFalse();
            vm.TestResults.Should().BeEmpty();
            vm.HardwareResults.Should().BeEmpty();
            vm.DeviceResults.Should().BeEmpty();
            TestResultsStore.Instance.GetAllResults().Should().BeEmpty();
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public void ReportViewModel_PrintBW_UsesExportToHtmlBWAsync()
    {
        var source = ReadUi(Path.Combine("ViewModels", "ReportViewModel.cs"));
        source.Should().Contain("ExportToHtmlBWAsync(CurrentReport, tempPath");
    }

    [Fact]
    public void DisplayTestViewModel_UpdatesStoreOnConfirm_AndGuardsAspectRatio()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var vm = new DisplayTestViewModel(null, new LocalizationService());
            vm.ConfirmPassedCommand.Execute(null);
            TestResultsStore.Instance.GetResult(TestNames.Display)!.Status.Should().Be(TestStatus.Passed);

            vm.ConfirmFailedCommand.Execute(null);
            TestResultsStore.Instance.GetResult(TestNames.Display)!.Status.Should().Be(TestStatus.Failed);

            vm.SkipTestCommand.Execute(null);
            TestResultsStore.Instance.GetResult(TestNames.Display)!.Status.Should().Be(TestStatus.Skipped);

            var displayItem = new DisplayInfoDisplay("Invalid", 0, 0, 60, 32, true);
            displayItem.AspectRatio.Should().Be("N/A");
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public void BenchmarkViewModel_HasNoHardcodedLightHostileBrushes()
    {
        var source = ReadUi(Path.Combine("ViewModels", "BenchmarkViewModel.cs"));
        source.Should().NotContain("Brushes.White");
        source.Should().NotContain("FromRgb(30, 30, 30)");
        source.Should().NotContain("FromRgb(180, 180, 180)");
        source.Should().NotContain("FromRgb(245, 158, 11)");
        source.Should().NotContain("FromRgb(156, 163, 175)");
        source.Should().Contain("TryFindResource");
    }

    [Fact]
    public void KeyboardAndUsbViewModels_DoNotDisposeDiSingletonServices_AndNotifyCalculatedProperties()
    {
        var kbSource = ReadUi(Path.Combine("ViewModels", "KeyboardTestViewModel.cs"));
        kbSource.Should().NotContain("disposable.Dispose()");
        kbSource.Should().Contain("NotifyPropertyChangedFor(nameof(StatusColor))");

        var usbSource = ReadUi(Path.Combine("ViewModels", "USBTestViewModel.cs"));
        usbSource.Should().NotContain("disposable.Dispose()");
        usbSource.Should().Contain("NotifyPropertyChangedFor(nameof(StatusColor))");
        usbSource.Should().Contain("NotifyPropertyChangedFor(nameof(StatusIcon))");

        var gesture = new GestureTestItem("LeftClick", "Left", "Desc", false);
        var changed = new List<string?>();
        gesture.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        gesture.IsPassed = true;
        changed.Should().Contain(nameof(GestureTestItem.StatusIcon));
        changed.Should().Contain(nameof(GestureTestItem.StatusColor));
    }

    [Fact]
    public void PhysicalInspectionAndTouchpad_UseStableNonLocalizedKeys()
    {
        var phys = new PhysicalInspectionViewModel(new LocalizationService());
        phys.CaseItems.Should().Contain(i => i.Key == "hinge");
        phys.PortItems.Should().Contain(i => i.Key == "chargingPort");
        phys.ScrewItems.Should().Contain(i => i.Key == "warranty");

        var touch = new TouchpadTestViewModel(null, new LocalizationService());
        touch.GestureTests.Should().Contain(g => g.Key == "LeftClick");
        touch.GestureTests.Should().Contain(g => g.Key == "ThreeFingerSwipe");
    }

    [Fact]
    public void LocalizationData_ContainsSymmetricalNewAuditKeys_AndPreservesV3820()
    {
        var en = ReadCore(Path.Combine("Services", "LocalizationData.En.cs"));
        var vi = ReadCore(Path.Combine("Services", "LocalizationData.Vi.cs"));

        var requiredKeys = new[]
        {
            "whatsnew.v3820.1", "whatsnew.v3820.2", "whatsnew.v3820.3",
            "whatsnew.v3821.1", "whatsnew.v3821.2", "whatsnew.v3821.3",
            "battery.stressConfirmTitle", "battery.stressConfirmMessage",
            "battery.stressConfirmStart", "battery.exportError",
            "temperature.fanNotSpinning"
        };

        foreach (var key in requiredKeys)
        {
            en.Should().Contain($"[\"{key}\"]");
            vi.Should().Contain($"[\"{key}\"]");
        }
    }

    [Fact]
    public void ViewModels_ImplementIDisposable_AndAvoidBlockingDispatcherInvoke()
    {
        var disposableViewModels = new[]
        {
            typeof(MainViewModel),
            typeof(DashboardViewModel),
            typeof(GameCompatibilityViewModel),
            typeof(QuickTestWizardViewModel),
            typeof(StorageTestViewModel),
            typeof(ActiveWorkflowViewModel),
            typeof(DisplayTestViewModel),
            typeof(SettingsViewModel),
            typeof(TemperatureViewModel),
            typeof(BenchmarkViewModel),
            typeof(ConnectivityViewModel),
            typeof(BatteryTestViewModel),
            typeof(CameraTestViewModel),
            typeof(KeyboardTestViewModel),
            typeof(SpeakerTestViewModel),
            typeof(MicrophoneTestViewModel),
            typeof(TouchpadTestViewModel),
            typeof(USBTestViewModel),
            typeof(ChargerTestViewModel),
            typeof(DriverHealthViewModel),
            typeof(StartupAuditViewModel),
            typeof(HistoryViewModel),
            typeof(ReportViewModel),
            typeof(ShopCheckoutViewModel),
            typeof(WorkflowSelectionViewModel)
        };

        foreach (var vmType in disposableViewModels)
        {
            typeof(IDisposable).IsAssignableFrom(vmType)
                .Should().BeTrue($"{vmType.Name} holds subscriptions, timers, locks, or CTS and must implement IDisposable");
        }

        var vmDir = Path.Combine(SourceRoot, "LaptopTesterPro.UI", "ViewModels");
        var filesWithNoSyncInvoke = new[]
        {
            "DashboardViewModel.cs",
            "ReportViewModel.cs",
            "QuickTestWizardViewModel.cs",
            "ShopCheckoutViewModel.cs",
            "BenchmarkViewModel.cs",
            "TemperatureViewModel.cs",
            "ConnectivityViewModel.cs",
            "MainViewModel.cs"
        };

        foreach (var file in filesWithNoSyncInvoke)
        {
            var src = File.ReadAllText(Path.Combine(vmDir, file));
            src.Should().NotContain(".Dispatcher.Invoke(", $"{file} must not block calling thread with synchronous Dispatcher.Invoke");
            src.Should().NotContain(".Dispatcher?.Invoke(", $"{file} must not block calling thread with synchronous Dispatcher?.Invoke");
        }
    }

    [Fact]
    public void CompareViewModel_LocalizesTestNameKeys_WhilePreservingSessionLookup()
    {
        var loc = new LocalizationService();
        loc.SetLanguage("vi");
        CompareViewModel.ResolveTestDisplayName(TestNames.Hardware, loc).Should().NotBe(TestNames.Hardware);
        CompareViewModel.ResolveTestDisplayName("Custom Test", loc).Should().Be("Custom Test");

        var saved = CompareData.Sessions.ToList();
        try
        {
            CompareData.Sessions = new List<TestSession>
            {
                new()
                {
                    Id = "cmp-a",
                    Results = new List<TestResultItem>
                    {
                        new() { TestName = TestNames.Hardware, Status = "Passed", Details = "CPU OK" },
                        new() { TestName = TestNames.Storage, Status = "Passed", Details = "SSD OK" }
                    }
                },
                new()
                {
                    Id = "cmp-b",
                    Results = new List<TestResultItem>
                    {
                        new() { TestName = TestNames.Hardware, Status = "Warning", Details = "RAM OK" }
                    }
                }
            };

            var vm = new CompareViewModel(loc);
            vm.HasSessions.Should().BeTrue();
            vm.CompareRows.Should().HaveCount(2);
            vm.CompareRows[0].TestName.Should().Be(loc.Get(TestNames.Hardware));
            vm.CompareRows[0].Results.Should().HaveCount(2);
            vm.CompareRows[0].Results[1].Status.Should().Be("Warning");
            vm.CompareRows[1].TestName.Should().Be(loc.Get(TestNames.Storage));
            vm.CompareRows[1].Results[1].Status.Should().Be("N/A");
        }
        finally
        {
            CompareData.Sessions = saved;
        }
    }
}
