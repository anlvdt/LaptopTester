---
name: interfaces
description: "Skill for the Interfaces area of LaptopTesterPro. 15 symbols across 3 files."
---

# Interfaces

15 symbols | 3 files | Cohesion: 74%

## When to Use

- Working with code in `src/`
- Understanding how ExportPdfInternalAsync, ExportToPdfAsync, ExportToPdfBWAsync work
- Modifying interfaces-related functionality

## Key Files

| File | Symbols |
|------|---------|
| `src/LaptopTesterPro.Core/Services/Interfaces/ITestServices.cs` | ExportToPdfAsync, ExportToPdfBWAsync, ExportToPdfWithNotesAsync, ExportToPdfBWWithNotesAsync, ExportToHtmlAsync (+7) |
| `src/LaptopTesterPro.UI/ViewModels/ReportViewModel.cs` | ExportPdfInternalAsync, ExportHtmlAsync |
| `src/LaptopTesterPro.UI/ViewModels/HardwareViewModel.cs` | GenerateExpertAssessments |

## Key Symbols

| Symbol | Type | File | Line |
|--------|------|------|------|
| `ExportPdfInternalAsync` | Method | `src/LaptopTesterPro.UI/ViewModels/ReportViewModel.cs` | 506 |
| `ExportToPdfAsync` | Method | `src/LaptopTesterPro.Core/Services/Interfaces/ITestServices.cs` | 270 |
| `ExportToPdfBWAsync` | Method | `src/LaptopTesterPro.Core/Services/Interfaces/ITestServices.cs` | 271 |
| `ExportToPdfWithNotesAsync` | Method | `src/LaptopTesterPro.Core/Services/Interfaces/ITestServices.cs` | 272 |
| `ExportToPdfBWWithNotesAsync` | Method | `src/LaptopTesterPro.Core/Services/Interfaces/ITestServices.cs` | 273 |
| `ExportHtmlAsync` | Method | `src/LaptopTesterPro.UI/ViewModels/ReportViewModel.cs` | 569 |
| `ExportToHtmlAsync` | Method | `src/LaptopTesterPro.Core/Services/Interfaces/ITestServices.cs` | 274 |
| `ExportToHtmlBWAsync` | Method | `src/LaptopTesterPro.Core/Services/Interfaces/ITestServices.cs` | 275 |
| `ExportToHtmlWithNotesAsync` | Method | `src/LaptopTesterPro.Core/Services/Interfaces/ITestServices.cs` | 276 |
| `ExportToHtmlBWWithNotesAsync` | Method | `src/LaptopTesterPro.Core/Services/Interfaces/ITestServices.cs` | 277 |
| `GenerateExpertAssessments` | Method | `src/LaptopTesterPro.UI/ViewModels/HardwareViewModel.cs` | 889 |
| `AnalyzeCpu` | Method | `src/LaptopTesterPro.Core/Services/Interfaces/ITestServices.cs` | 324 |
| `AnalyzeRam` | Method | `src/LaptopTesterPro.Core/Services/Interfaces/ITestServices.cs` | 325 |
| `AnalyzeGpu` | Method | `src/LaptopTesterPro.Core/Services/Interfaces/ITestServices.cs` | 327 |
| `AnalyzeOverall` | Method | `src/LaptopTesterPro.Core/Services/Interfaces/ITestServices.cs` | 331 |

## Execution Flows

| Flow | Type | Steps |
|------|------|-------|
| `ExportHtmlAsync → Get` | cross_community | 4 |
| `ExportPdfAsync → L` | cross_community | 4 |
| `ExportPdfAsync → GetSystemInfoAsync` | cross_community | 4 |
| `ExportPdfAsync → GetAllResults` | cross_community | 4 |
| `ExportPdfAsync → TestResultDisplay` | cross_community | 4 |
| `ExportHtmlAsync → L` | cross_community | 3 |

## Connected Areas

| Area | Connections |
|------|-------------|
| ViewModels | 5 calls |
| Services | 2 calls |

## How to Explore

1. `gitnexus_context({name: "ExportPdfInternalAsync"})` — see callers and callees
2. `gitnexus_query({query: "interfaces"})` — find related execution flows
3. Read key files listed above for implementation details
