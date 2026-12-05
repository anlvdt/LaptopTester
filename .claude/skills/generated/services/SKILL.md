---
name: services
description: "Skill for the Services area of LaptopTesterPro. 1002 symbols across 108 files."
---

# Services

1002 symbols | 108 files | Cohesion: 80%

## When to Use

- Working with code in `src/`
- Understanding how QuickTestScoreEngine, QuickTestScore, ScoreDeduction work
- Modifying services-related functionality

## Key Files

| File | Symbols |
|------|---------|
| `src/LaptopTesterPro.Core/Services/ExpertAdvisorService.cs` | AnalyzeCpu, DetectCpuGeneration, GetCpuUseCases, GetCpuWarnings, GetCpuRecommendation (+44) |
| `src/LaptopTesterPro.Core/Services/ReportService.cs` | ExportStressTestHtmlAsync, ExportStressTestPdfAsync, GenerateStressTestHtmlReport, GenerateSvgLineChart, GenerateStressTestPdfDocument (+42) |
| `src/LaptopTesterPro.Tests/Services/UnifiedAdvisorServiceTests.cs` | AssessCpu_KnownCpu_ShouldReturnCorrectTierCategory, AssessCpu_UnknownCpu_ShouldReturnFallback, AssessCpu_PerformancePercent_ShouldBeReasonable, AssessCpu_HighScore_ShouldHaveUseCases, AssessCpu_NewDatabaseEntry_IntelN100_ShouldBeRecognized (+35) |
| `src/LaptopTesterPro.Tests/Services/HardwareReferenceDatabaseTests.cs` | AssessRam_CapacityRating_64GB_ShouldBeWorkstation, AssessRam_CapacityBrackets_ShouldBeDistinct, AssessRam_SingleModule_ShouldBeSingleChannel, AssessRam_DualModules_ShouldBeDualChannel, AssessRam_LowRam_ShouldWarn (+27) |
| `src/LaptopTesterPro.Core/Services/AIAdvisorService.cs` | GetFormatNote, GetHealth, GetAntiHallucinationRules, AnalyzeStorageAsync, AnalyzeBenchmarkAsync (+25) |
| `src/LaptopTesterPro.Tests/Services/BenchmarkReferenceServiceTests.cs` | CompareBenchmark_KnownCpuAndGpu_ShouldReturnComparison, CompareBenchmark_ScoreOver150Percent_ShouldCapTo100, CompareBenchmark_ExactMatch_ShouldBe100Percent, CompareBenchmark_ZeroScores_ShouldBeZeroPercent, CompareBenchmark_UnknownCpuAndGpu_ShouldStillReturnComparison (+22) |
| `src/LaptopTesterPro.Core/Services/WorkloadSimulationService.cs` | GetBrowserUrls, PostMessage, SetForegroundWindow, keybd_event, StartTrackedProcess (+22) |
| `src/LaptopTesterPro.Core/Services/HardwareReferenceDatabase.cs` | GetCpuReference, AssessRam, RefRamAssessment, GetTemperatureReference, AssessTemperature (+21) |
| `src/LaptopTesterPro.Tests/Services/ExpertAdvisorServiceTests.cs` | AnalyzeCpu_ShouldClassifyCorrectTier, AnalyzeCpu_WithUnknownCpu_ShouldFallbackToBenchmarkScore, AnalyzeCpu_ShouldCalculateCorrectRating, AnalyzeCpu_ShouldDetectCorrectGeneration, AnalyzeCpu_HighEndCpu_ShouldBeGoodForGamingAndWork (+20) |
| `src/LaptopTesterPro.Core/Services/LicenseService.cs` | Deactivate, CheckTrialOnServerAsync, UpdateLastRunTime, SaveTrialToRegistry, EncryptRegistryData (+20) |

## Entry Points

Start here when exploring this area:

- **`QuickTestScoreEngine`** (Class) — `src/LaptopTesterPro.Core/Services/QuickTestScoreEngine.cs:7`
- **`QuickTestScore`** (Class) — `src/LaptopTesterPro.Core/Services/QuickTestScoreEngine.cs:153`
- **`ScoreDeduction`** (Class) — `src/LaptopTesterPro.Core/Services/QuickTestScoreEngine.cs:164`
- **`TestSession`** (Class) — `src/LaptopTesterPro.Core/Services/TestHistoryService.cs:14`
- **`HardwareSummary`** (Class) — `src/LaptopTesterPro.Core/Services/TestHistoryService.cs:42`

## Key Symbols

| Symbol | Type | File | Line |
|--------|------|------|------|
| `QuickTestScoreEngine` | Class | `src/LaptopTesterPro.Core/Services/QuickTestScoreEngine.cs` | 7 |
| `QuickTestScore` | Class | `src/LaptopTesterPro.Core/Services/QuickTestScoreEngine.cs` | 153 |
| `ScoreDeduction` | Class | `src/LaptopTesterPro.Core/Services/QuickTestScoreEngine.cs` | 164 |
| `TestSession` | Class | `src/LaptopTesterPro.Core/Services/TestHistoryService.cs` | 14 |
| `HardwareSummary` | Class | `src/LaptopTesterPro.Core/Services/TestHistoryService.cs` | 42 |
| `EvaluationResult` | Class | `src/LaptopTesterPro.Core/Services/IEvaluationService.cs` | 32 |
| `EvaluationDeduction` | Class | `src/LaptopTesterPro.Core/Services/IEvaluationService.cs` | 55 |
| `HwBatteryInfo` | Class | `src/LaptopTesterPro.Core/Services/HardwareInfoService.cs` | 309 |
| `HwBiosInfo` | Class | `src/LaptopTesterPro.Core/Services/HardwareInfoService.cs` | 326 |
| `HwCpuInfo` | Class | `src/LaptopTesterPro.Core/Services/HardwareInfoService.cs` | 336 |
| `HwMemoryInfo` | Class | `src/LaptopTesterPro.Core/Services/HardwareInfoService.cs` | 358 |
| `HwMemoryModuleInfo` | Class | `src/LaptopTesterPro.Core/Services/HardwareInfoService.cs` | 373 |
| `HwMotherboardInfo` | Class | `src/LaptopTesterPro.Core/Services/HardwareInfoService.cs` | 388 |
| `HwGpuInfo` | Class | `src/LaptopTesterPro.Core/Services/HardwareInfoService.cs` | 395 |
| `HwNetworkAdapterInfo` | Class | `src/LaptopTesterPro.Core/Services/HardwareInfoService.cs` | 415 |
| `RefRamAssessment` | Class | `src/LaptopTesterPro.Core/Services/HardwareReferenceDatabase.cs` | 1285 |
| `RefTemperatureAssessment` | Class | `src/LaptopTesterPro.Core/Services/HardwareReferenceDatabase.cs` | 1340 |
| `RefBatteryAssessment` | Class | `src/LaptopTesterPro.Core/Services/HardwareReferenceDatabase.cs` | 1322 |
| `ThrottleCheckProgress` | Class | `src/LaptopTesterPro.Core/Services/ICpuThrottleCheckService.cs` | 14 |
| `ThrottleIssue` | Class | `src/LaptopTesterPro.Core/Services/ICpuThrottleCheckService.cs` | 44 |

## Execution Flows

| Flow | Type | Steps |
|------|------|-------|
| `RunBrowserWorkloadAsync → GetAllSessions` | cross_community | 7 |
| `RunOfficeWorkloadAsync → GetAllSessions` | cross_community | 7 |
| `RunBrowserWorkloadAsync → GetSystemMetrics` | cross_community | 6 |
| `RunBrowserWorkloadAsync → SetCursorPos` | cross_community | 6 |
| `RunBrowserWorkloadAsync → Mouse_event` | cross_community | 6 |
| `RevalidateAsync → Get` | cross_community | 6 |
| `GetAiAdviceAsync → Get` | cross_community | 6 |
| `AnalyzeRamAsync → Get` | cross_community | 5 |
| `GetSmartData → SmartAttribute` | cross_community | 5 |
| `GetSmartData → GetSmartThresholds` | cross_community | 5 |

## Connected Areas

| Area | Connections |
|------|-------------|
| ViewModels | 66 calls |
| LaptopTesterPro.Tests | 5 calls |
| Interfaces | 1 calls |
| Models | 1 calls |

## How to Explore

1. `gitnexus_context({name: "QuickTestScoreEngine"})` — see callers and callees
2. `gitnexus_query({query: "services"})` — find related execution flows
3. Read key files listed above for implementation details
