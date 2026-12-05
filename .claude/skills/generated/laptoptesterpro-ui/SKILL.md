---
name: laptoptesterpro-ui
description: "Skill for the LaptopTesterPro.UI area of LaptopTesterPro. 10 symbols across 3 files."
---

# LaptopTesterPro.UI

10 symbols | 3 files | Cohesion: 84%

## When to Use

- Working with code in `src/`
- Understanding how UpdateCheckResult, SetLocalizer, CheckForUpdateAsync work
- Modifying laptoptesterpro.ui-related functionality

## Key Files

| File | Symbols |
|------|---------|
| `src/LaptopTesterPro.UI/App.xaml.cs` | OnStartup, OnLanguageChanged, LoadLanguageResources, ConfigureServices, CreateAndShowMainWindow (+2) |
| `src/LaptopTesterPro.UI/Services/UpdateService.cs` | UpdateCheckResult, CheckForUpdateAsync |
| `src/LaptopTesterPro.Core/Models/WorkflowDefinitions.cs` | SetLocalizer |

## Entry Points

Start here when exploring this area:

- **`UpdateCheckResult`** (Class) — `src/LaptopTesterPro.UI/Services/UpdateService.cs:31`
- **`SetLocalizer`** (Method) — `src/LaptopTesterPro.Core/Models/WorkflowDefinitions.cs:10`
- **`CheckForUpdateAsync`** (Method) — `src/LaptopTesterPro.UI/Services/UpdateService.cs:56`

## Key Symbols

| Symbol | Type | File | Line |
|--------|------|------|------|
| `UpdateCheckResult` | Class | `src/LaptopTesterPro.UI/Services/UpdateService.cs` | 31 |
| `SetLocalizer` | Method | `src/LaptopTesterPro.Core/Models/WorkflowDefinitions.cs` | 10 |
| `CheckForUpdateAsync` | Method | `src/LaptopTesterPro.UI/Services/UpdateService.cs` | 56 |
| `OnStartup` | Method | `src/LaptopTesterPro.UI/App.xaml.cs` | 18 |
| `OnLanguageChanged` | Method | `src/LaptopTesterPro.UI/App.xaml.cs` | 200 |
| `LoadLanguageResources` | Method | `src/LaptopTesterPro.UI/App.xaml.cs` | 205 |
| `ConfigureServices` | Method | `src/LaptopTesterPro.UI/App.xaml.cs` | 321 |
| `CreateAndShowMainWindow` | Method | `src/LaptopTesterPro.UI/App.xaml.cs` | 139 |
| `PreWarmViewModels` | Method | `src/LaptopTesterPro.UI/App.xaml.cs` | 256 |
| `CheckForUpdatesAsync` | Method | `src/LaptopTesterPro.UI/App.xaml.cs` | 283 |

## Connected Areas

| Area | Connections |
|------|-------------|
| Views | 2 calls |
| Services | 1 calls |

## How to Explore

1. `gitnexus_context({name: "UpdateCheckResult"})` — see callers and callees
2. `gitnexus_query({query: "laptoptesterpro.ui"})` — find related execution flows
3. Read key files listed above for implementation details
