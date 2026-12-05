---
name: controls
description: "Skill for the Controls area of LaptopTesterPro. 17 symbols across 3 files."
---

# Controls

17 symbols | 3 files | Cohesion: 100%

## When to Use

- Working with code in `src/`
- Understanding how OnSelectedDateChanged, UpdateDateText, CalendarButton_Click work
- Modifying controls-related functionality

## Key Files

| File | Symbols |
|------|---------|
| `src/LaptopTesterPro.UI/Controls/DarkDatePicker.xaml.cs` | OnSelectedDateChanged, UpdateDateText, CalendarButton_Click, PrevMonth_Click, NextMonth_Click (+2) |
| `src/LaptopTesterPro.UI/Controls/DarkComboBox.xaml.cs` | DarkComboBox_Loaded, OnSelectedValueChanged, OnItemsChanged, OnPlaceholderChanged, UpdateSelectedText (+2) |
| `src/LaptopTesterPro.UI/Controls/AudioWaveformControl.xaml.cs` | OnLevelChanged, AddSample, DrawWaveform |

## Key Symbols

| Symbol | Type | File | Line |
|--------|------|------|------|
| `OnSelectedDateChanged` | Method | `src/LaptopTesterPro.UI/Controls/DarkDatePicker.xaml.cs` | 30 |
| `UpdateDateText` | Method | `src/LaptopTesterPro.UI/Controls/DarkDatePicker.xaml.cs` | 41 |
| `CalendarButton_Click` | Method | `src/LaptopTesterPro.UI/Controls/DarkDatePicker.xaml.cs` | 49 |
| `PrevMonth_Click` | Method | `src/LaptopTesterPro.UI/Controls/DarkDatePicker.xaml.cs` | 55 |
| `NextMonth_Click` | Method | `src/LaptopTesterPro.UI/Controls/DarkDatePicker.xaml.cs` | 61 |
| `BuildCalendar` | Method | `src/LaptopTesterPro.UI/Controls/DarkDatePicker.xaml.cs` | 67 |
| `CreateDayButton` | Method | `src/LaptopTesterPro.UI/Controls/DarkDatePicker.xaml.cs` | 103 |
| `DarkComboBox_Loaded` | Method | `src/LaptopTesterPro.UI/Controls/DarkComboBox.xaml.cs` | 48 |
| `OnSelectedValueChanged` | Method | `src/LaptopTesterPro.UI/Controls/DarkComboBox.xaml.cs` | 54 |
| `OnItemsChanged` | Method | `src/LaptopTesterPro.UI/Controls/DarkComboBox.xaml.cs` | 63 |
| `OnPlaceholderChanged` | Method | `src/LaptopTesterPro.UI/Controls/DarkComboBox.xaml.cs` | 69 |
| `UpdateSelectedText` | Method | `src/LaptopTesterPro.UI/Controls/DarkComboBox.xaml.cs` | 75 |
| `MainBorder_Click` | Method | `src/LaptopTesterPro.UI/Controls/DarkComboBox.xaml.cs` | 89 |
| `BuildOptions` | Method | `src/LaptopTesterPro.UI/Controls/DarkComboBox.xaml.cs` | 95 |
| `OnLevelChanged` | Method | `src/LaptopTesterPro.UI/Controls/AudioWaveformControl.xaml.cs` | 28 |
| `AddSample` | Method | `src/LaptopTesterPro.UI/Controls/AudioWaveformControl.xaml.cs` | 36 |
| `DrawWaveform` | Method | `src/LaptopTesterPro.UI/Controls/AudioWaveformControl.xaml.cs` | 47 |

## How to Explore

1. `gitnexus_context({name: "OnSelectedDateChanged"})` — see callers and callees
2. `gitnexus_query({query: "controls"})` — find related execution flows
3. Read key files listed above for implementation details
