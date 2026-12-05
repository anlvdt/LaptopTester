---
name: viewmodels
description: "Skill for the ViewModels area of LaptopTesterPro. 577 symbols across 70 files."
---

# ViewModels

577 symbols | 70 files | Cohesion: 78%

## When to Use

- Working with code in `src/`
- Understanding how QuickTestResult, AiAdviceSection, StorageDisplayItem work
- Modifying viewmodels-related functionality

## Key Files

| File | Symbols |
|------|---------|
| `src/LaptopTesterPro.UI/ViewModels/QuickTestWizardViewModel.cs` | OnKeyPressedInQuickTest, L, InitializeSteps, StopTest, ConfirmDisplayOk (+39) |
| `src/LaptopTesterPro.Core/Services/Interfaces/ITestServices.cs` | RunCpuBenchmarkAsync, RunGpuBenchmarkAsync, RunMemoryBenchmarkAsync, GenerateReportAsync, ExportToJsonAsync (+36) |
| `src/LaptopTesterPro.UI/ViewModels/BenchmarkViewModel.cs` | L, AiAdviceSection, StartRealtimeMonitoring, StopRealtimeMonitoring, UpdateRealtimeStats (+21) |
| `src/LaptopTesterPro.Tests/ViewModels/HistoryViewModelPropertyTests.cs` | SortingByDateDesc_ProducesCorrectOrder, SortingByDateAsc_ProducesCorrectOrder, SortingByMachineName_ProducesCorrectOrder, SortingByStatus_FailedFirst, SearchFilter_OnlyReturnsMatchingSessions (+20) |
| `src/LaptopTesterPro.UI/ViewModels/BatteryTestViewModel.cs` | OnCycleCountChanged, OnChargingStatusChanged, OnWattageChanged, OnBatteryOriginWarningChanged, OnAiSectionsChanged (+19) |
| `src/LaptopTesterPro.UI/ViewModels/SpeakerTestViewModel.cs` | ConfirmPassed, ConfirmFailed, SkipTest, L, ResetButtonLabels (+16) |
| `src/LaptopTesterPro.UI/ViewModels/CameraTestViewModel.cs` | ConfirmPassed, ConfirmFailed, SkipTest, L, OnObstructionDetected (+16) |
| `src/LaptopTesterPro.UI/ViewModels/TouchpadTestViewModel.cs` | ConfirmPassed, ConfirmFailed, SkipTest, L, InitializeGestureTests (+14) |
| `src/LaptopTesterPro.UI/ViewModels/StorageTestViewModel.cs` | OnAiSectionsChanged, OnPowerOnHoursChanged, OnPowerOnCountChanged, OnTotalBytesWrittenChanged, OnTotalBytesReadChanged (+14) |
| `src/LaptopTesterPro.UI/ViewModels/HardwareViewModel.cs` | OnAiSectionsChanged, AiAdviceSection, ScanHardwareAsync, IsInternalDrive, CreateStorageDisplayItem (+14) |

## Entry Points

Start here when exploring this area:

- **`QuickTestResult`** (Class) — `src/LaptopTesterPro.UI/Services/QuickTestNavigationService.cs:62`
- **`AiAdviceSection`** (Class) — `src/LaptopTesterPro.UI/ViewModels/BenchmarkViewModel.cs:81`
- **`StorageDisplayItem`** (Class) — `src/LaptopTesterPro.UI/ViewModels/StorageDisplayItem.cs:5`
- **`AiAdviceSection`** (Class) — `src/LaptopTesterPro.UI/ViewModels/HardwareViewModel.cs:61`
- **`AiAdviceSection`** (Class) — `src/LaptopTesterPro.UI/ViewModels/BatteryTestViewModel.cs:137`

## Key Symbols

| Symbol | Type | File | Line |
|--------|------|------|------|
| `QuickTestResult` | Class | `src/LaptopTesterPro.UI/Services/QuickTestNavigationService.cs` | 62 |
| `AiAdviceSection` | Class | `src/LaptopTesterPro.UI/ViewModels/BenchmarkViewModel.cs` | 81 |
| `StorageDisplayItem` | Class | `src/LaptopTesterPro.UI/ViewModels/StorageDisplayItem.cs` | 5 |
| `AiAdviceSection` | Class | `src/LaptopTesterPro.UI/ViewModels/HardwareViewModel.cs` | 61 |
| `AiAdviceSection` | Class | `src/LaptopTesterPro.UI/ViewModels/BatteryTestViewModel.cs` | 137 |
| `AiAdviceSection` | Class | `src/LaptopTesterPro.UI/ViewModels/StorageTestViewModel.cs` | 160 |
| `AiAdviceSection` | Class | `src/LaptopTesterPro.UI/ViewModels/GameCompatibilityViewModel.cs` | 75 |
| `QuickTestSession` | Class | `src/LaptopTesterPro.Core/Models/QuickTestModels.cs` | 8 |
| `QuickTestResultItem` | Class | `src/LaptopTesterPro.Core/Models/QuickTestModels.cs` | 24 |
| `AiAdviceSection` | Class | `src/LaptopTesterPro.UI/ViewModels/TemperatureViewModel.cs` | 95 |
| `WorkflowStepDisplayItem` | Class | `src/LaptopTesterPro.UI/ViewModels/ActiveWorkflowViewModel.cs` | 265 |
| `ThrottleIssueDisplay` | Class | `src/LaptopTesterPro.UI/ViewModels/CpuThrottleCheckViewModel.cs` | 254 |
| `CompareRow` | Class | `src/LaptopTesterPro.UI/ViewModels/CompareViewModel.cs` | 74 |
| `CompareResult` | Class | `src/LaptopTesterPro.UI/ViewModels/CompareViewModel.cs` | 80 |
| `OnKeyPressedInQuickTest` | Method | `src/LaptopTesterPro.UI/ViewModels/QuickTestWizardViewModel.cs` | 389 |
| `OnKeyPressedInQuickTest_WhenNotWaiting_DoesNothing` | Method | `src/LaptopTesterPro.Tests/ViewModels/QuickTestWizardViewModelTests.cs` | 267 |
| `UpdateResult` | Method | `src/LaptopTesterPro.UI/Services/TestResultsStore.cs` | 37 |
| `CanAccess_WhenProUser_ShouldReturnTrue` | Method | `src/LaptopTesterPro.Tests/Services/FeatureGateServiceTests.cs` | 106 |
| `CanAccess_WhenFreeUser_ShouldReturnFalse` | Method | `src/LaptopTesterPro.Tests/Services/FeatureGateServiceTests.cs` | 125 |
| `RefreshWorkflowState` | Method | `src/LaptopTesterPro.UI/Views/WorkflowNavigationBar.xaml.cs` | 153 |

## Execution Flows

| Flow | Type | Steps |
|------|------|-------|
| `StartStressTestAsync → Get` | cross_community | 6 |
| `RevalidateAsync → Get` | cross_community | 6 |
| `GetAiAdviceAsync → Get` | cross_community | 6 |
| `AnalyzeRamAsync → Get` | cross_community | 5 |
| `RunAllBenchmarksAsync → Get` | cross_community | 5 |
| `RunCpuBenchmarkAsync → Get` | cross_community | 5 |
| `RunGpuBenchmarkAsync → Get` | cross_community | 5 |
| `RunMemoryBenchmarkAsync → Get` | cross_community | 5 |
| `ExportQuickReportPdfAsync → ScoreDeduction` | cross_community | 5 |
| `ExportQuickReportPdfAsync → GetDeductionReason` | cross_community | 5 |

## Connected Areas

| Area | Connections |
|------|-------------|
| Services | 55 calls |
| Views | 2 calls |
| Interfaces | 1 calls |

## How to Explore

1. `gitnexus_context({name: "QuickTestResult"})` — see callers and callees
2. `gitnexus_query({query: "viewmodels"})` — find related execution flows
3. Read key files listed above for implementation details
