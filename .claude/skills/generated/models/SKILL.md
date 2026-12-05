---
name: models
description: "Skill for the Models area of LaptopTesterPro. 6 symbols across 2 files."
---

# Models

6 symbols | 2 files | Cohesion: 90%

## When to Use

- Working with code in `src/`
- Understanding how GameRequirement, GetAll, GetByCategory work
- Modifying models-related functionality

## Key Files

| File | Symbols |
|------|---------|
| `src/LaptopTesterPro.Core/Models/GameCompatibility.cs` | GameRequirement, GetAll, GetByCategory, GetPopular |
| `src/LaptopTesterPro.Core/Models/WorkflowModels.cs` | GetResultForStep, GetStepStatus |

## Entry Points

Start here when exploring this area:

- **`GameRequirement`** (Class) — `src/LaptopTesterPro.Core/Models/GameCompatibility.cs:5`
- **`GetAll`** (Method) — `src/LaptopTesterPro.Core/Models/GameCompatibility.cs:75`
- **`GetByCategory`** (Method) — `src/LaptopTesterPro.Core/Models/GameCompatibility.cs:342`
- **`GetPopular`** (Method) — `src/LaptopTesterPro.Core/Models/GameCompatibility.cs:350`
- **`GetResultForStep`** (Method) — `src/LaptopTesterPro.Core/Models/WorkflowModels.cs:173`

## Key Symbols

| Symbol | Type | File | Line |
|--------|------|------|------|
| `GameRequirement` | Class | `src/LaptopTesterPro.Core/Models/GameCompatibility.cs` | 5 |
| `GetAll` | Method | `src/LaptopTesterPro.Core/Models/GameCompatibility.cs` | 75 |
| `GetByCategory` | Method | `src/LaptopTesterPro.Core/Models/GameCompatibility.cs` | 342 |
| `GetPopular` | Method | `src/LaptopTesterPro.Core/Models/GameCompatibility.cs` | 350 |
| `GetResultForStep` | Method | `src/LaptopTesterPro.Core/Models/WorkflowModels.cs` | 173 |
| `GetStepStatus` | Method | `src/LaptopTesterPro.Core/Models/WorkflowModels.cs` | 178 |

## How to Explore

1. `gitnexus_context({name: "GameRequirement"})` — see callers and callees
2. `gitnexus_query({query: "models"})` — find related execution flows
3. Read key files listed above for implementation details
