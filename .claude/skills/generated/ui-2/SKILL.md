---
name: ui-2
description: "Skill for the UI area of LaptopTesterPro. 9 symbols across 1 files."
---

# UI

9 symbols | 1 files | Cohesion: 100%

## When to Use

- Working with code in `src/`
- Understanding how CalendarDayButton_UsesTextPrimary_ForDayNumbers, CalendarDayButton_IsToday_UsesAccentColors, DatePickerPlaceholder_UsesTextSecondary_NotTextMuted work
- Modifying ui-related functionality

## Key Files

| File | Symbols |
|------|---------|
| `src/LaptopTesterPro.Tests/UI/HistoryViewUIContrastTests.cs` | CalendarDayButton_UsesTextPrimary_ForDayNumbers, CalendarDayButton_IsToday_UsesAccentColors, DatePickerPlaceholder_UsesTextSecondary_NotTextMuted, DarkIconButton_UsesTextSecondary_ForIcons, DarkIconButton_Hover_UsesTextPrimary (+4) |

## Entry Points

Start here when exploring this area:

- **`CalendarDayButton_UsesTextPrimary_ForDayNumbers`** (Method) — `src/LaptopTesterPro.Tests/UI/HistoryViewUIContrastTests.cs:26`
- **`CalendarDayButton_IsToday_UsesAccentColors`** (Method) — `src/LaptopTesterPro.Tests/UI/HistoryViewUIContrastTests.cs:43`
- **`DatePickerPlaceholder_UsesTextSecondary_NotTextMuted`** (Method) — `src/LaptopTesterPro.Tests/UI/HistoryViewUIContrastTests.cs:59`
- **`DarkIconButton_UsesTextSecondary_ForIcons`** (Method) — `src/LaptopTesterPro.Tests/UI/HistoryViewUIContrastTests.cs:80`
- **`DarkIconButton_Hover_UsesTextPrimary`** (Method) — `src/LaptopTesterPro.Tests/UI/HistoryViewUIContrastTests.cs:96`

## Key Symbols

| Symbol | Type | File | Line |
|--------|------|------|------|
| `CalendarDayButton_UsesTextPrimary_ForDayNumbers` | Method | `src/LaptopTesterPro.Tests/UI/HistoryViewUIContrastTests.cs` | 26 |
| `CalendarDayButton_IsToday_UsesAccentColors` | Method | `src/LaptopTesterPro.Tests/UI/HistoryViewUIContrastTests.cs` | 43 |
| `DatePickerPlaceholder_UsesTextSecondary_NotTextMuted` | Method | `src/LaptopTesterPro.Tests/UI/HistoryViewUIContrastTests.cs` | 59 |
| `DarkIconButton_UsesTextSecondary_ForIcons` | Method | `src/LaptopTesterPro.Tests/UI/HistoryViewUIContrastTests.cs` | 80 |
| `DarkIconButton_Hover_UsesTextPrimary` | Method | `src/LaptopTesterPro.Tests/UI/HistoryViewUIContrastTests.cs` | 96 |
| `AllPlaceholders_UseTextSecondary_ForConsistency` | Method | `src/LaptopTesterPro.Tests/UI/HistoryViewUIContrastTests.cs` | 112 |
| `Calendar_Background_ProvidesSufficientContrast` | Method | `src/LaptopTesterPro.Tests/UI/HistoryViewUIContrastTests.cs` | 133 |
| `CalculateContrastRatio` | Method | `src/LaptopTesterPro.Tests/UI/HistoryViewUIContrastTests.cs` | 149 |
| `GetRelativeLuminance` | Method | `src/LaptopTesterPro.Tests/UI/HistoryViewUIContrastTests.cs` | 164 |

## How to Explore

1. `gitnexus_context({name: "CalendarDayButton_UsesTextPrimary_ForDayNumbers"})` — see callers and callees
2. `gitnexus_query({query: "ui"})` — find related execution flows
3. Read key files listed above for implementation details
