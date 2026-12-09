using System.Reflection;
using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.Tests.Helpers;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using LaptopTesterPro.UI.Views;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests;

[Collection("TestResultsStore")]
public class SmootherWorkflowsV41Tests
{
    private static readonly string UiRoot =
        Path.Combine(AuditHelper.GetSourceRoot(), "LaptopTesterPro.UI");

    private static LocalizationService CreateEnLoc()
    {
        var loc = new LocalizationService();
        loc.SetLanguageWithoutNotify("en");
        return loc;
    }

    private static WorkflowDefinition CreateSampleWorkflowDefinition() => new(
        WorkflowType.UsedLaptopBuying,
        "Buy Used Laptop",
        "6 essential tests",
        "\uE7BF",
        new List<WorkflowStep>
        {
            new(1, "antifake", "Anti-Fake", "Check authenticity", true, "AntiFake"),
            new(2, "physical", "Physical", "Check chassis", true, "Physical"),
            new(3, "display", "Display", "Check screen", true, "Display"),
            new(4, "keyboard", "Keyboard", "Check keys", true, "Keyboard"),
            new(5, "battery", "Battery", "Check battery", true, "Battery"),
            new(6, "storage", "Storage", "Check SSD", true, "Storage")
        },
        TimeSpan.FromMinutes(12));

    private static IWorkflowService CreateInMemoryWorkflowService(WorkflowDefinition? definition = null)
    {
        var def = definition ?? CreateSampleWorkflowDefinition();
        WorkflowProgress? progress = null;
        var mock = new Mock<IWorkflowService>();

        mock.Setup(w => w.GetWorkflow(It.IsAny<WorkflowType>())).Returns(def);
        mock.Setup(w => w.GetAllWorkflows()).Returns(new[] { def });
        mock.Setup(w => w.CurrentProgress).Returns(() => progress);
        mock.Setup(w => w.HasActiveWorkflow).Returns(() => progress != null && !progress.IsComplete);
        mock.Setup(w => w.RestoreWorkflow()).Returns(false);
        mock.Setup(w => w.StartWorkflow(It.IsAny<WorkflowType>())).Returns(() =>
        {
            progress = new WorkflowProgress(def);
            return progress;
        });
        mock.Setup(w => w.UpdateTestStatus(It.IsAny<string>(), It.IsAny<WorkflowStepStatus>(), It.IsAny<string>()))
            .Callback<string, WorkflowStepStatus, string>((testId, status, details) =>
            {
                progress?.UpdateStepResult(testId, status, details);
            });
        mock.Setup(w => w.SkipCurrentTest())
            .Callback(() => progress?.SkipCurrentStep());
        mock.Setup(w => w.CancelWorkflow())
            .Callback(() =>
            {
                progress = null;
                mock.Raise(w => w.WorkflowCancelled += null, EventArgs.Empty);
            });

        return mock.Object;
    }

    private static QuickTestWizardViewModel CreateWizardSut(
        Mock<IHardwareService>? hwMock = null,
        Mock<IBatteryTestService>? batMock = null,
        Mock<IStorageTestService>? storageMock = null,
        MainViewModel? mainVm = null)
    {
        hwMock ??= new Mock<IHardwareService>();
        batMock ??= new Mock<IBatteryTestService>();
        var tempMock = new Mock<ITemperatureService>();
        var loc = CreateEnLoc();

        return new QuickTestWizardViewModel(
            hwMock.Object,
            batMock.Object,
            tempMock.Object,
            storageService: storageMock?.Object,
            localization: loc,
            mainViewModel: mainVm);
    }

    // ──────────────────────────────────────────────────────────────────────────
    // 1. ActiveWorkflow + WorkflowNavigationBar: Auto-sync & ContinueNext
    // ──────────────────────────────────────────────────────────────────────────

    [Fact]
    public void ActiveWorkflow_AutoSyncsStepsFromStore_OnInitAndResultsChanged()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            TestResultsStore.Instance.UpdateResult(TestNames.AntiFake, TestStatus.Passed, "Genuine SMBIOS");
            TestResultsStore.Instance.UpdateResult(TestNames.Physical, TestStatus.Warning, "Minor lid scuff");

            var workflowSvc = CreateInMemoryWorkflowService();
            workflowSvc.StartWorkflow(WorkflowType.UsedLaptopBuying);

            using var mainVm = new MainViewModel(null);
            var dialogMock = new Mock<IDialogService>();
            using var sut = new ActiveWorkflowViewModel(workflowSvc, mainVm, dialogMock.Object);

            sut.HasActiveWorkflow.Should().BeTrue();
            sut.CompletedCount.Should().Be(2);
            sut.TotalStepsCount.Should().Be(6);
            sut.StepCounterText.Should().Be("2/6");
            sut.HasAutoSyncedSteps.Should().BeTrue();
            sut.Steps[0].Status.Should().Be(WorkflowStepStatus.Passed);
            sut.Steps[0].IsAutoSynced.Should().BeTrue();
            sut.Steps[1].Status.Should().Be(WorkflowStepStatus.Warning);
            sut.Steps[1].IsAutoSynced.Should().BeTrue();
            sut.CurrentStep.Should().NotBeNull();
            sut.CurrentStep!.TestId.Should().Be("display");

            // Live ResultsChanged auto-syncs Display step
            TestResultsStore.Instance.UpdateResult(TestNames.Display, TestStatus.Passed, "No dead pixels");

            sut.CompletedCount.Should().Be(3);
            sut.StepCounterText.Should().Be("3/6");
            sut.Steps[2].Status.Should().Be(WorkflowStepStatus.Passed);
            sut.Steps[2].IsAutoSynced.Should().BeTrue();
            sut.CurrentStep!.TestId.Should().Be("keyboard");
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public void ActiveWorkflow_ContinueNext_OpensNextIncompleteStep_AndReportWhenAllComplete()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            TestResultsStore.Instance.UpdateResult(TestNames.AntiFake, TestStatus.Passed, "OK");
            TestResultsStore.Instance.UpdateResult(TestNames.Physical, TestStatus.Passed, "OK");

            var workflowSvc = CreateInMemoryWorkflowService();
            workflowSvc.StartWorkflow(WorkflowType.UsedLaptopBuying);

            using var mainVm = new MainViewModel(null);
            var dialogMock = new Mock<IDialogService>();
            using var sut = new ActiveWorkflowViewModel(workflowSvc, mainVm, dialogMock.Object);

            sut.ContinueNextCommand.Execute(null);
            mainVm.CurrentPage.Should().Be("Display");

            // Complete remaining steps via TestResultsStore
            TestResultsStore.Instance.UpdateResult(TestNames.Display, TestStatus.Passed, "OK");
            TestResultsStore.Instance.UpdateResult(TestNames.Keyboard, TestStatus.Passed, "OK");
            TestResultsStore.Instance.UpdateResult(TestNames.Battery, TestStatus.Passed, "OK");
            TestResultsStore.Instance.UpdateResult(TestNames.Storage, TestStatus.Passed, "OK");

            sut.IsWorkflowComplete.Should().BeTrue();
            sut.StepCounterText.Should().Be("6/6");
            sut.ProgressPercent.Should().Be(100);
            sut.HasActiveWorkflow.Should().BeTrue();

            sut.ContinueNextCommand.Execute(null);
            mainVm.CurrentPage.Should().Be("Report");
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public void WorkflowNavigationBar_AutoSyncsAndContinueNextAdvancesToNextIncompleteOrReport()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var workflowSvc = CreateInMemoryWorkflowService();
            workflowSvc.StartWorkflow(WorkflowType.UsedLaptopBuying);

            var loc = CreateEnLoc();
            var synced = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var initial = ActiveWorkflowViewModel.ComputeWorkflowNavBarState(
                workflowSvc, TestResultsStore.Instance, "antifake", loc, synced);

            initial.ShowBar.Should().BeTrue();
            initial.StepCounterText.Should().Be("0/6");
            initial.ProgressPercent.Should().Be(0);
            initial.IsAutoSynced.Should().BeFalse();

            // Simulate AntiFake + Physical completing in TestResultsStore
            TestResultsStore.Instance.UpdateResult(TestNames.AntiFake, TestStatus.Passed, "Authentic");
            TestResultsStore.Instance.UpdateResult(TestNames.Physical, TestStatus.Passed, "Clean");

            var afterSync = ActiveWorkflowViewModel.ComputeWorkflowNavBarState(
                workflowSvc, TestResultsStore.Instance, "antifake", loc, synced, initial.CompletedProgressRef);

            afterSync.IsAutoSynced.Should().BeTrue();
            afterSync.CompletedSteps.Should().Be(2);
            afterSync.StepCounterText.Should().Be("2/6");
            afterSync.ProgressPercent.Should().BeApproximately(200.0 / 6.0, 0.01);

            // ContinueNext skips completed Physical and resolves Display
            var nextTarget = ActiveWorkflowViewModel.ResolveContinueNextTarget(
                workflowSvc, TestResultsStore.Instance, "antifake", afterSync.StepIndex, synced);
            nextTarget.Should().Be("Display");

            // Complete all remaining steps and verify ContinueNext resolves Report
            TestResultsStore.Instance.UpdateResult(TestNames.Display, TestStatus.Passed, "OK");
            TestResultsStore.Instance.UpdateResult(TestNames.Keyboard, TestStatus.Passed, "OK");
            TestResultsStore.Instance.UpdateResult(TestNames.Battery, TestStatus.Passed, "OK");
            TestResultsStore.Instance.UpdateResult(TestNames.Storage, TestStatus.Passed, "OK");

            var completed = ActiveWorkflowViewModel.ComputeWorkflowNavBarState(
                workflowSvc, TestResultsStore.Instance, "antifake", loc, synced, afterSync.CompletedProgressRef);

            completed.ShowBar.Should().BeTrue();
            completed.IsWorkflowComplete.Should().BeTrue();
            completed.StepCounterText.Should().Be("6/6");

            var reportTarget = ActiveWorkflowViewModel.ResolveContinueNextTarget(
                workflowSvc, TestResultsStore.Instance, "antifake", completed.StepIndex, synced);
            reportTarget.Should().Be("Report");

            // Also verify WorkflowNavigationBar exposes the ContinueNextCommand dependency/CLR contract
            typeof(WorkflowNavigationBar).GetProperty(nameof(WorkflowNavigationBar.ContinueNextCommand)).Should().NotBeNull();
            typeof(WorkflowNavigationBar).GetField(nameof(WorkflowNavigationBar.StepCounterTextProperty)).Should().NotBeNull();
            typeof(WorkflowNavigationBar).GetField(nameof(WorkflowNavigationBar.WorkflowProgressPercentProperty)).Should().NotBeNull();
            typeof(WorkflowNavigationBar).GetField(nameof(WorkflowNavigationBar.IsAutoSyncedProperty)).Should().NotBeNull();
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    // ──────────────────────────────────────────────────────────────────────────
    // 2. ShopCheckout: Auto-sync + Peripheral & Full Report Commands
    // ──────────────────────────────────────────────────────────────────────────

    [Fact]
    public void ShopCheckout_InspectsStoreOnInit_AndAutoSyncsLiveOnResultsChanged()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            TestResultsStore.Instance.UpdateResult(TestNames.Hardware, TestStatus.Passed, "i7-1360P / 16GB");
            TestResultsStore.Instance.UpdateResult(TestNames.Keyboard, TestStatus.Warning, "1 sticky key");

            var checkoutMock = new Mock<IShopCheckoutService>();
            using var sut = new ShopCheckoutViewModel(
                checkoutMock.Object,
                localization: CreateEnLoc());

            sut.HasSyncedResults.Should().BeTrue();
            sut.SyncedTestedCount.Should().Be(2);
            sut.SyncedSummaryText.Should().Be($"2/{sut.SyncedTotalCount}");
            sut.DetailHardware.Should().Be("i7-1360P / 16GB");
            sut.Modules.Single(m => m.Key == "hardware").Status.Should().Be("Done");
            sut.VerificationItems.Single(v => v.TestKey == TestNames.Keyboard).Status.Should().Be(TestStatus.Warning);

            // Live update from TestResultsStore
            TestResultsStore.Instance.UpdateResult(TestNames.Battery, TestStatus.Failed, "0% / 6.7V abnormal");

            sut.SyncedTestedCount.Should().Be(3);
            sut.DetailBattery.Should().Be("0% / 6.7V abnormal");
            sut.Modules.Single(m => m.Key == "battery").Status.Should().Be("Error");
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public void ShopCheckout_TestPeripheralsAndOpenFullReport_NavigateToTargetPages()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var checkoutMock = new Mock<IShopCheckoutService>();
            using var mainVm = new MainViewModel(null);
            using var sut = new ShopCheckoutViewModel(
                checkoutMock.Object,
                localization: CreateEnLoc(),
                mainViewModel: mainVm);

            sut.TestPeripheralsCommand.Execute(null);
            mainVm.CurrentPage.Should().Be("QuickTest");

            sut.OpenFullReportCommand.Execute(null);
            mainVm.CurrentPage.Should().Be("Report");
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    // ──────────────────────────────────────────────────────────────────────────
    // 3. QuickTestWizard: Smart Re-test filtering & Report transition
    // ──────────────────────────────────────────────────────────────────────────

    [Fact]
    public void QuickTestWizard_SmartRetest_FiltersPassedSteps_AndRerunsWarningFailedUntested()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            TestResultsStore.Instance.UpdateResult(TestNames.Hardware, TestStatus.Passed, "CPU/RAM OK");
            TestResultsStore.Instance.UpdateResult(TestNames.Storage, TestStatus.Warning, "SMART unavailable");
            TestResultsStore.Instance.UpdateResult(TestNames.Battery, TestStatus.Failed, "0% / 6.7V");
            TestResultsStore.Instance.UpdateResult(TestNames.Display, TestStatus.Passed, "Display OK");

            var hwMock = new Mock<IHardwareService>();
            var batMock = new Mock<IBatteryTestService>();
            batMock.Setup(b => b.GetBatteryInfoAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new BatteryDetailInfo("HP", "Li-Ion", 45000, 40000, 36000, 90, 120, 88.9, 11.4, 0, "Charging", null));

            using var sut = CreateWizardSut(hwMock: hwMock, batMock: batMock);

            sut.HasSmartRetestCandidates.Should().BeTrue();
            sut.SmartRetestSkippableCount.Should().Be(2);

            sut.GetStepsToRun(smartRetest: false).Should().HaveCount(9);
            var filtered = sut.GetStepsToRun(smartRetest: true);
            filtered.Should().HaveCount(7);
            filtered.Should().NotContain(TestNames.Hardware);
            filtered.Should().NotContain(TestNames.Display);
            filtered.Should().ContainInOrder(
                TestNames.Storage,
                TestNames.Battery,
                TestNames.Keyboard,
                TestNames.Touchpad,
                TestNames.Speaker,
                TestNames.Microphone,
                TestNames.Camera);
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public async Task QuickTestWizard_SmartRetestExecution_SkipsPassedHardwareAndRerunsFailedBattery()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            TestResultsStore.Instance.UpdateResult(TestNames.Hardware, TestStatus.Passed, "Cached Hardware OK");
            TestResultsStore.Instance.UpdateResult(TestNames.Battery, TestStatus.Failed, "Old battery error");

            var hwMock = new Mock<IHardwareService>();
            var batMock = new Mock<IBatteryTestService>();
            batMock.Setup(b => b.GetBatteryInfoAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new BatteryDetailInfo("HP", "Li-Ion", 45000, 41000, 40000, 98, 45, 91.1, 12.1, 0, "Charging", null));

            using var sut = CreateWizardSut(hwMock: hwMock, batMock: batMock);
            sut.SmartRetestEnabled = true;

            var step1 = typeof(QuickTestWizardViewModel).GetMethod("RunStep1HardwareAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var step3 = typeof(QuickTestWizardViewModel).GetMethod("RunStep3BatteryAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            await (Task)step1.Invoke(sut, new object[] { CancellationToken.None })!;
            await (Task)step3.Invoke(sut, new object[] { CancellationToken.None })!;

            // Hardware was Passed -> skipped without calling IHardwareService
            hwMock.Verify(h => h.GetSystemInfoAsync(), Times.Never);
            sut.HardwareStatus.Should().Be("Passed");
            sut.HardwareResult.Should().Be("Cached Hardware OK");
            sut.Steps[0].Status.Should().Be("Passed");

            // Battery was Failed -> re-executed and synced back to TestResultsStore
            batMock.Verify(b => b.GetBatteryInfoAsync(It.IsAny<CancellationToken>()), Times.Once);
            sut.BatteryStatus.Should().Be("Passed");
            TestResultsStore.Instance.GetResult(TestNames.Battery)!.Status.Should().Be(TestStatus.Passed);
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public async Task QuickTestWizard_StartSmartRetest_WhenAllStepsPassed_TransitionsToReport()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            foreach (var name in new[]
            {
                TestNames.Hardware, TestNames.Storage, TestNames.Battery,
                TestNames.Display, TestNames.Keyboard, TestNames.Touchpad,
                TestNames.Speaker, TestNames.Microphone, TestNames.Camera
            })
            {
                TestResultsStore.Instance.UpdateResult(name, TestStatus.Passed, "Passed previously");
            }

            var hwMock = new Mock<IHardwareService>();
            using var mainVm = new MainViewModel(null);
            using var sut = CreateWizardSut(hwMock: hwMock, mainVm: mainVm);

            await sut.StartSmartRetestCommand.ExecuteAsync(null);

            hwMock.Verify(h => h.GetSystemInfoAsync(), Times.Never);
            sut.IsComplete.Should().BeTrue();
            sut.IsRunning.Should().BeFalse();
            sut.OverallScore.Should().Be(100);
            mainVm.CurrentPage.Should().Be("Report");
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    // ──────────────────────────────────────────────────────────────────────────
    // 4. XAML Contract & AutomationId Integrity
    // ──────────────────────────────────────────────────────────────────────────

    [Fact]
    public void WorkflowViews_PreserveAutomationIds_AndBindV41Resources()
    {
        var navXaml = File.ReadAllText(Path.Combine(UiRoot, "Views", "WorkflowNavigationBar.xaml"));
        navXaml.Should().Contain("WorkflowNavContinueNextButton");
        navXaml.Should().Contain("{DynamicResource Workflow.ContinueNext}");
        navXaml.Should().Contain("WorkflowNavProgressBar");
        navXaml.Should().Contain("WorkflowNavStepCounter");
        navXaml.Should().Contain("WorkflowNavPrevButton");
        navXaml.Should().Contain("WorkflowNavBackButton");
        navXaml.Should().Contain("WorkflowNavNextButton");
        navXaml.Should().Contain("WorkflowNavMarkPassedButton");
        navXaml.Should().Contain("WorkflowNavMarkFailedButton");
        navXaml.Should().Contain("WorkflowNavSkipStepButton");

        var activeXaml = File.ReadAllText(Path.Combine(UiRoot, "Views", "ActiveWorkflowView.xaml"));
        activeXaml.Should().Contain("ActiveWorkflowContinueNextButton");
        activeXaml.Should().Contain("{DynamicResource Workflow.ContinueNext}");
        activeXaml.Should().Contain("ActiveWorkflowCancelButton");
        activeXaml.Should().Contain("ActiveWorkflowGoToButton");
        activeXaml.Should().Contain("ActiveWorkflowPassButton");
        activeXaml.Should().Contain("ActiveWorkflowFailButton");
        activeXaml.Should().Contain("ActiveWorkflowSkipButton");

        var checkoutXaml = File.ReadAllText(Path.Combine(UiRoot, "Views", "ShopCheckoutView.xaml"));
        checkoutXaml.Should().Contain("ShopCheckoutTestPeripheralsButton");
        checkoutXaml.Should().Contain("{DynamicResource ShopCheckout.TestPeripherals}");
        checkoutXaml.Should().Contain("ShopCheckoutOpenFullReportButton");
        checkoutXaml.Should().Contain("{DynamicResource ShopCheckout.OpenFullReport}");
        checkoutXaml.Should().Contain("ShopCheckout.Mode.Sell");
        checkoutXaml.Should().Contain("ShopCheckout.Mode.Buy");
        checkoutXaml.Should().Contain("ShopCheckout.Start");
        checkoutXaml.Should().Contain("ShopCheckout.GoExport");
    }
}
