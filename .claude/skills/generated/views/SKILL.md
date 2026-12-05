---
name: views
description: "Skill for the Views area of LaptopTesterPro. 85 symbols across 20 files."
---

# Views

85 symbols | 20 files | Cohesion: 92%

## When to Use

- Working with code in `src/`
- Understanding how Show, Confirm, OpenDownloadPage work
- Modifying views-related functionality

## Key Files

| File | Symbols |
|------|---------|
| `src/LaptopTesterPro.UI/Views/KeyboardTestView.xaml.cs` | OnScrollChanged, ReapplyTestedKeyColors, GetCachedBorder, MarkKeyTestedWithFlash, FlashKey (+12) |
| `src/LaptopTesterPro.UI/Views/FullScreenTestWindow.xaml.cs` | OnKeyDown, OnBackgroundClick, NextColor, PreviousColor, UpdateBackground (+5) |
| `src/LaptopTesterPro.UI/Views/SettingsView.xaml.cs` | OpenCloudflareSignup, OpenFacebook, OpenZalo, OpenShopee, OpenUrl (+3) |
| `src/LaptopTesterPro.UI/Views/QuickTestWizardView.xaml.cs` | OnOpenKeyboardTest, OnOpenTouchpadTest, OnOpenSpeakerTest, OnOpenCameraTest, ShowTestModal (+1) |
| `src/LaptopTesterPro.UI/Views/OnboardingView.xaml.cs` | Step0_Click, Step1_Click, Step2_Click, Step3_Click, StepIndicator_KeyDown (+1) |
| `src/LaptopTesterPro.UI/Views/TouchpadTestView.xaml.cs` | OnCanvasLeftClick, OnCanvasRightClick, DrawClickIndicator, OnResetAll, ResetGestureIndicator |
| `src/LaptopTesterPro.UI/Views/MainWindow.xaml.cs` | WndProc, MonitorFromWindow, GetMonitorInfo, TitleBar_MouseLeftButtonDown, MaximizeButton_Click |
| `src/LaptopTesterPro.UI/Views/CustomDialog.xaml.cs` | Show, Confirm, SetupDialog |
| `src/LaptopTesterPro.UI/Views/WorkflowNavigationBar.xaml.cs` | OnMarkPassed, OnMarkFailed, OnSkip |
| `src/LaptopTesterPro.Core/Services/IHardwareService.cs` | StopMonitoring, RecordKeyPress, RecordKeyRelease |

## Entry Points

Start here when exploring this area:

- **`Show`** (Method) — `src/LaptopTesterPro.UI/Views/CustomDialog.xaml.cs:16`
- **`Confirm`** (Method) — `src/LaptopTesterPro.UI/Views/CustomDialog.xaml.cs:24`
- **`OpenDownloadPage`** (Method) — `src/LaptopTesterPro.UI/Services/UpdateService.cs:113`

## Key Symbols

| Symbol | Type | File | Line |
|--------|------|------|------|
| `Show` | Method | `src/LaptopTesterPro.UI/Views/CustomDialog.xaml.cs` | 16 |
| `Confirm` | Method | `src/LaptopTesterPro.UI/Views/CustomDialog.xaml.cs` | 24 |
| `OpenDownloadPage` | Method | `src/LaptopTesterPro.UI/Services/UpdateService.cs` | 113 |
| `OnKeyDown` | Method | `src/LaptopTesterPro.UI/Views/FullScreenTestWindow.xaml.cs` | 248 |
| `OnBackgroundClick` | Method | `src/LaptopTesterPro.UI/Views/FullScreenTestWindow.xaml.cs` | 269 |
| `NextColor` | Method | `src/LaptopTesterPro.UI/Views/FullScreenTestWindow.xaml.cs` | 287 |
| `PreviousColor` | Method | `src/LaptopTesterPro.UI/Views/FullScreenTestWindow.xaml.cs` | 301 |
| `UpdateBackground` | Method | `src/LaptopTesterPro.UI/Views/FullScreenTestWindow.xaml.cs` | 315 |
| `DrawPattern` | Method | `src/LaptopTesterPro.UI/Views/FullScreenTestWindow.xaml.cs` | 322 |
| `ToggleGrid` | Method | `src/LaptopTesterPro.UI/Views/FullScreenTestWindow.xaml.cs` | 340 |
| `DrawGrid` | Method | `src/LaptopTesterPro.UI/Views/FullScreenTestWindow.xaml.cs` | 350 |
| `OnOpenKeyboardTest` | Method | `src/LaptopTesterPro.UI/Views/QuickTestWizardView.xaml.cs` | 195 |
| `OnOpenTouchpadTest` | Method | `src/LaptopTesterPro.UI/Views/QuickTestWizardView.xaml.cs` | 211 |
| `OnOpenSpeakerTest` | Method | `src/LaptopTesterPro.UI/Views/QuickTestWizardView.xaml.cs` | 227 |
| `OnOpenCameraTest` | Method | `src/LaptopTesterPro.UI/Views/QuickTestWizardView.xaml.cs` | 243 |
| `ShowTestModal` | Method | `src/LaptopTesterPro.UI/Views/QuickTestWizardView.xaml.cs` | 264 |
| `CreateModalButton` | Method | `src/LaptopTesterPro.UI/Views/QuickTestWizardView.xaml.cs` | 421 |
| `Step0_Click` | Method | `src/LaptopTesterPro.UI/Views/OnboardingView.xaml.cs` | 14 |
| `Step1_Click` | Method | `src/LaptopTesterPro.UI/Views/OnboardingView.xaml.cs` | 15 |
| `Step2_Click` | Method | `src/LaptopTesterPro.UI/Views/OnboardingView.xaml.cs` | 16 |

## Execution Flows

| Flow | Type | Steps |
|------|------|-------|
| `OnKeyDown → OnPropertyChanged` | cross_community | 4 |
| `Main → CustomDialog` | intra_community | 3 |
| `Main → SetupDialog` | intra_community | 3 |

## Connected Areas

| Area | Connections |
|------|-------------|
| ViewModels | 4 calls |

## How to Explore

1. `gitnexus_context({name: "Show"})` — see callers and callees
2. `gitnexus_query({query: "views"})` — find related execution flows
3. Read key files listed above for implementation details
