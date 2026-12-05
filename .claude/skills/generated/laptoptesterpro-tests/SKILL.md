---
name: laptoptesterpro-tests
description: "Skill for the LaptopTesterPro.Tests area of LaptopTesterPro. 18 symbols across 4 files."
---

# LaptopTesterPro.Tests

18 symbols | 4 files | Cohesion: 78%

## When to Use

- Working with code in `src/`
- Understanding how AIAnalysisResult, MockAI_WhenConfiguredToFail_ReturnsError, AnalyzeCpuAsync work
- Modifying laptoptesterpro.tests-related functionality

## Key Files

| File | Symbols |
|------|---------|
| `src/LaptopTesterPro.Tests/Helpers/MockAIAdvisorService.cs` | AnalyzeCpuAsync, AnalyzeRamAsync, AnalyzeStorageAsync, AnalyzeBatteryAsync, AnalyzeGpuAsync (+5) |
| `src/LaptopTesterPro.Core/Services/AIAdvisorService.cs` | AIAnalysisResult, GetAnalyzeFor, GetPerformance, AnalyzeCpuAsync |
| `src/LaptopTesterPro.Tests/AIPromptUnitTests.cs` | MockAI_WhenConfiguredToFail_ReturnsError, MockAI_AnalyzeCpu_ReturnsSuccess |
| `src/LaptopTesterPro.Tests/AIPromptIntegrationTests.cs` | Test01_AnalyzeCpuAsync, HasVietnameseDiacritics |

## Entry Points

Start here when exploring this area:

- **`AIAnalysisResult`** (Class) — `src/LaptopTesterPro.Core/Services/AIAdvisorService.cs:1399`
- **`MockAI_WhenConfiguredToFail_ReturnsError`** (Method) — `src/LaptopTesterPro.Tests/AIPromptUnitTests.cs:73`
- **`AnalyzeCpuAsync`** (Method) — `src/LaptopTesterPro.Tests/Helpers/MockAIAdvisorService.cs:22`
- **`AnalyzeRamAsync`** (Method) — `src/LaptopTesterPro.Tests/Helpers/MockAIAdvisorService.cs:27`
- **`AnalyzeStorageAsync`** (Method) — `src/LaptopTesterPro.Tests/Helpers/MockAIAdvisorService.cs:32`

## Key Symbols

| Symbol | Type | File | Line |
|--------|------|------|------|
| `AIAnalysisResult` | Class | `src/LaptopTesterPro.Core/Services/AIAdvisorService.cs` | 1399 |
| `MockAI_WhenConfiguredToFail_ReturnsError` | Method | `src/LaptopTesterPro.Tests/AIPromptUnitTests.cs` | 73 |
| `AnalyzeCpuAsync` | Method | `src/LaptopTesterPro.Tests/Helpers/MockAIAdvisorService.cs` | 22 |
| `AnalyzeRamAsync` | Method | `src/LaptopTesterPro.Tests/Helpers/MockAIAdvisorService.cs` | 27 |
| `AnalyzeStorageAsync` | Method | `src/LaptopTesterPro.Tests/Helpers/MockAIAdvisorService.cs` | 32 |
| `AnalyzeBatteryAsync` | Method | `src/LaptopTesterPro.Tests/Helpers/MockAIAdvisorService.cs` | 37 |
| `AnalyzeGpuAsync` | Method | `src/LaptopTesterPro.Tests/Helpers/MockAIAdvisorService.cs` | 46 |
| `AnalyzeOverallAsync` | Method | `src/LaptopTesterPro.Tests/Helpers/MockAIAdvisorService.cs` | 51 |
| `AnalyzeBenchmarkAsync` | Method | `src/LaptopTesterPro.Tests/Helpers/MockAIAdvisorService.cs` | 63 |
| `AnalyzeTemperatureAsync` | Method | `src/LaptopTesterPro.Tests/Helpers/MockAIAdvisorService.cs` | 69 |
| `AnalyzeGameCompatibilityAsync` | Method | `src/LaptopTesterPro.Tests/Helpers/MockAIAdvisorService.cs` | 76 |
| `MockAI_AnalyzeCpu_ReturnsSuccess` | Method | `src/LaptopTesterPro.Tests/AIPromptUnitTests.cs` | 22 |
| `Test01_AnalyzeCpuAsync` | Method | `src/LaptopTesterPro.Tests/AIPromptIntegrationTests.cs` | 24 |
| `AnalyzeCpuAsync` | Method | `src/LaptopTesterPro.Core/Services/AIAdvisorService.cs` | 138 |
| `CreateMockResult` | Method | `src/LaptopTesterPro.Tests/Helpers/MockAIAdvisorService.cs` | 83 |
| `HasVietnameseDiacritics` | Method | `src/LaptopTesterPro.Tests/AIPromptIntegrationTests.cs` | 279 |
| `GetAnalyzeFor` | Method | `src/LaptopTesterPro.Core/Services/AIAdvisorService.cs` | 59 |
| `GetPerformance` | Method | `src/LaptopTesterPro.Core/Services/AIAdvisorService.cs` | 68 |

## Execution Flows

| Flow | Type | Steps |
|------|------|-------|
| `AnalyzeCpuAsync → NormalizeName` | cross_community | 3 |

## Connected Areas

| Area | Connections |
|------|-------------|
| Services | 10 calls |

## How to Explore

1. `gitnexus_context({name: "AIAnalysisResult"})` — see callers and callees
2. `gitnexus_query({query: "laptoptesterpro.tests"})` — find related execution flows
3. Read key files listed above for implementation details
