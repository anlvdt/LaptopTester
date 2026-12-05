# P3 Test Screen Kit (minimal high-value)

**Version**: 3.8.4+  
**Goal**: One consistent pattern for Loading / Empty / Error / Success across diagnostic screens.

## Components

| Piece | Location |
|-------|----------|
| `TestStateBanner` control | `src/LaptopTesterPro.UI/Controls/TestStateBanner.xaml` |
| Styles `TestStateBanner`, `TestDoneBar`, `TestPrimaryAction` | `Styles/Theme.xaml` |
| Strings `TestState.*` | `Strings.vi.xaml` / `Strings.en.xaml` |

## Kind values

| Kind | When | Action |
|------|------|--------|
| `Loading` | Scan / analyze in progress | Optional Cancel (outside banner) |
| `Empty` | No device / no data | Primary action e.g. Scan |
| `Error` | Failed with message | Retry command |
| `Success` | Healthy / complete | Optional Next |

## Applied first (reference)

- `DriverHealthView` — Loading + Success empty list  
- `StartupAuditView` — Loading  
- `BatteryTestView` — Loading  
- `ShopCheckoutView` — LiveSetting status + primary AutomationId  
- `QuickTestWizardView` — LiveSetting + labeled interactive buttons  

## How to apply on a new view

```xml
xmlns:controls="clr-namespace:LaptopTesterPro.UI.Controls"

<controls:TestStateBanner Kind="Loading"
    Title="{DynamicResource TestState.LoadingTitle}"
    Message="…"
    Visibility="{Binding IsBusy, Converter={StaticResource BoolToVisibilityConverter}}"/>

<controls:TestStateBanner Kind="Error"
    Title="…" Message="{Binding ErrorMessage}"
    ShowAction="True" ActionLabel="Retry"
    ActionCommand="{Binding RetryCommand}"
    Visibility="{Binding HasError, Converter={StaticResource BoolToVisibilityConverter}}"/>
```

Primary CTAs: `Style="{DynamicResource TestPrimaryAction}"` (min 44px height).

## Out of scope (later)

- Rewrite all 50+ views in one PR  
- Nested hub cards → Button  
- Full Light-theme pixel QA  
