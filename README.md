<div align="center">
  <img src="src/LaptopTesterPro.UI/Assets/app-icon-512.png" alt="LaptopTester Logo" width="96" />
  <h1>LaptopTester</h1>
  <p><strong>Comprehensive, Portable Windows &amp; WinPE Laptop Diagnostics &amp; Pre-Purchase Hardware Verification</strong></p>

  <p>
    <a href="https://github.com/anlvdt/LaptopTester/releases/latest">
      <img src="https://img.shields.io/badge/release-v5.1.0-2563eb?style=flat-square" alt="Release v5.1.0" />
    </a>
    <a href="LICENSE">
      <img src="https://img.shields.io/badge/license-GPL--3.0--only-16a34a?style=flat-square" alt="License: GPL-3.0-only" />
    </a>
    <img src="https://img.shields.io/badge/platform-Windows%2010%20%7C%2011%20(x64%20%2F%20ARM64)-0ea5e9?style=flat-square" alt="Platform: Windows 10/11 x64 & ARM64" />
    <img src="https://img.shields.io/badge/WinPE-NHV%20BOOT%20%7C%20Anhdv%20Boot%2026.5-7c3aed?style=flat-square" alt="WinPE: NHV BOOT & Anhdv Boot 26.5" />
    <img src="https://img.shields.io/badge/.NET-8.0%20WPF-512bd4?style=flat-square" alt=".NET 8.0 WPF" />
    <a href="https://github.com/anlvdt/LaptopTester/actions/workflows/build-wpf.yml">
      <img src="https://github.com/anlvdt/LaptopTester/actions/workflows/build-wpf.yml/badge.svg" alt="Build & Test CI" />
    </a>
  </p>
</div>

---

**Buying a new, open-box, or pre-owned laptop?** **LaptopTester** helps you verify genuine hardware specifications, catch spoofed or tampered components, inspect battery/SSD/screen/peripheral health, and export a shareable report in minutes—either on **Windows 10/11** or directly from a **Windows PE (WinPE)** rescue USB without booting or touching the target laptop's drive. It is **100% free, GNU GPL v3.0 open-source, portable (zero installation)**, and has no ads, paywalls, watermarks, or license keys.

---

## What's New in v5.1.0

- **Dual-Tier Cross-Verification Across All 21 Tests (`v5.1.0`):** Cross-test rules (`CT-01`..`CT-12`) plus per-test `PerTestCrossVerifier` verify every diagnostic result against independent hardware/OS signals (including pending 0%-on-AC battery confirmation `CT-01`, multi-source S.M.A.R.T. cross-check across drive switches, and localized EN/VI `CT-12` conflict summaries), downgrading explained/conflicting failures to `Warning` with plain-language `CrossCheckNote` explanations.
- **Unified Final Report, JSON & Buyer Summary Parity (`v5.1.0`):** Aligned Traffic-Light verdict priority (`hasFailedCritical` evaluated before partial-completion checks) across Report View, HTML, PDF, and Buyer Summary exports; preserved `CrossCheckNote` across Guided Check, Report Attention Highlights, and History; exported `crossCheckFindings` in JSON reports and cross-check notes (with masked serials) in Buyer Summary HTML; fixed live Microphone privacy/mute warning banner.
- **Pure WPF SVG Icons, High-DPI WinPE Polish & Online Community Sync (`v5.0.4`–`v5.0.8`):** Replaced emoji/symbol glyphs with pure WPF vector SVG (`SvgIcon` / `SvgText`) eliminating WinPE tofu boxes; hardened taskbar-aware work-area clamping on `125%` DPI Win11PE; enabled WinPE community run-counter sync when online (4-second timeout, silent offline); added `Capture-WinPE-Screen.cmd` and `--winpe-ui-e2e`.
- **Host-Isolated Deterministic Test Suite (`v5.1.0`):** `2,236 / 2,236` automated tests verified with zero host side effects (mocked battery browser/powercfg/brightness workloads, injected `StorageTestViewModel` S.M.A.R.T. reader, and `MainWindowAutomationTests` isolated without polluting global `Application.Current`), covering **`3,067` XAML** and **`3,343` C#** EN/VI localization keys (`100%` parity).

---

## Table of Contents

- [What's New in v5.1.0](#whats-new-in-v510)
- [Quick Start (3 Steps)](#quick-start-3-steps)
- [Fluent 2 Workspace & Navigation](#fluent-2-workspace--navigation)
- [First-Class Windows PE (WinPE) Support](#first-class-windows-pe-winpe-support)
- [Overview and Philosophy](#overview-and-philosophy)
- [Key Features](#key-features)
- [Screenshots](#screenshots)
- [Download, Verification and CLI Options](#download-verification-and-cli-options)
- [Security, Privacy and Driver Policy](#security-privacy-and-driver-policy)
- [Build, Test and Publish from Source](#build-test-and-publish-from-source)
- [Project Structure](#project-structure)
- [Documentation and Community](#documentation-and-community)
- [Credits and Acknowledgements](#credits-and-acknowledgements)
- [License](#license)

---

## Quick Start (3 Steps)

1. **Download & Extract:** Grab `LaptopTester-v5.1.0-win-x64.zip` (or `win-arm64.zip`) from [GitHub Releases](https://github.com/anlvdt/LaptopTester/releases/latest) and extract the portable `.exe` to a USB drive, Desktop, or rescue boot stick.
2. **Launch on Windows or WinPE:**
   - **On Windows 10/11:** Right-click `LaptopTester-v5.1.0.exe` &rarr; **Run as administrator** *(recommended)* for full battery wear, NVMe S.M.A.R.T., and Anti-Fake cross-checks *(standard user mode also works for everyday checks)*.
   - **On Windows PE (WinPE):** Double-click `LaptopTester-v5.1.0.exe` directly from your **Anhdv Boot** / **NHV BOOT** / WinPE USB—LaptopTester automatically detects WinPE, engages `SoftwareOnly` WPF rendering, excludes `X:\`, adapts scoring for OS-less environments, and writes portable `Data/`, `Reports/`, and `logs/` folders beside the `.exe`.
3. **Run & Export:** Click **Start Checkup Now** on **Checkup** (choosing *Buy / Sell Used Laptop*, *Check My Laptop Health*, or *Thorough Full Inspection*), explore **Single Tests (21)** anytime, and save or export a **PDF / HTML / JSON** report.

---

## Fluent 2 Workspace & Navigation

LaptopTester `v5.1.0` organizes every diagnostic tool inside a single Fluent 2 left-sidebar shell that stays consistent across standard Windows and WinPE:

| Navigation Area | Capabilities |
| :--- | :--- |
| **1. Checkup** | Intent-first Dashboard with real hardware summary (`CPU`, `RAM`, `SSD`, `Display`, live `Battery` status), 3 scenario presets (*Buy / Sell Used*, *Health Check*, *Full Inspection*), 6 popular quick-launch cards, and the **Unified Guided Check** (Auto Scan &rarr; Optional Peripherals &rarr; Traffic-Light Verdict &amp; Export). |
| **2. Single Tests (21)** | Full filterable diagnostic hub (**All** / **Inside the Machine** / **Screen, Input &amp; Ports**) with live `Passed` / `Warning` / `Failed` / `Not Tested` badges across all **21** individual test views (Hardware Info, Anti-Fake, Battery, Storage, Charger, Temperature, Benchmark, Game Compatibility, Driver Health, Startup Audit, BIOS, Display, Keyboard, Touchpad, Speaker, Microphone, Webcam, Wi-Fi + Bluetooth, USB Ports, Windows License, Physical). |
| **3. Export Report** | Unified Traffic-Light verdict summary banner, 5 KPI summary cards, category filter, cross-check findings and `CrossCheckNote` explanations, 1-click **Retest** buttons on failed/warning rows, **Save to History**, and **PDF / HTML / JSON / Buyer Summary / Print** exports with **True B&amp;W** print styling and `MaskSensitiveData`. |
| **4. Test History** | Local chronological test sessions with 1-click **Compare 2 Latest** side-by-side diffing (**Improved**, **Regressed**, **Changed**, **Unchanged**) and session export. |
| **Sidebar Quick Controls** | Instant **Dark / Light** switch, live **VI / EN** toggle, **Auto-Fit** scaling toggle (`112%` windowed / `120%` maximized &harr; `100%`), **Star on GitHub**, **Settings** (AI BYOK, telemetry opt-out, UI mode), and `Ctrl+K` Command Palette search across every test and page. |

> **WinPE Default Adaptation:** `AppSettings.ResolveIsSimpleMode` remains WinPE-aware in **Settings** (`Simple` by default on Windows 10/11, `Pro` by default when `WinPeEnvironment.IsWinPe == true`).

---

## First-Class Windows PE (WinPE) Support

### Why Test Laptops in WinPE?

- **Pre-OOBE New Laptop Inspection:** Verify CPU, RAM, NVMe S.M.A.R.T., display dead pixels/bleed, keyboard, touchpad, speakers, and webcam before completing Windows Out-Of-Box setup.
- **OS-Less, BitLocker, or Wiped Used Laptops:** Inspect second-hand machines with a wiped SSD, BitLocker lock, or broken Windows installation straight from a technician's bootable USB.
- **Zero Footprint on Target Hardware:** Everything runs from your USB drive (`Data/`, `Reports/`, and `logs/` stay beside `LaptopTester-v5.1.0.exe`), leaving zero files or registry changes on the tested laptop.

### Verified Rescue Environments

- **Anhdv Boot** (verified up to **26.5.0**, WinPE 10 / 11 builds)
- **NHV BOOT** (Standard &amp; Extreme WinPE builds)
- Standard **Microsoft Windows PE (WinPE)** &amp; **Windows RE (WinRE)** environments

### 3-Step WinPE USB Setup

1. Copy `LaptopTester-v5.1.0.exe` (and optionally `scripts/Run-WinPE-SelfTest.cmd`, `scripts/Run-WinPE-UI-Test.cmd`, or `scripts/Capture-WinPE-Screen.cmd`) into any folder on your bootable WinPE USB (for example, `USB:\Tools\LaptopTester\`).
2. Boot the target laptop into **Anhdv Boot**, **NHV BOOT**, or WinPE and launch `LaptopTester-v5.1.0.exe`.
3. `WinPeEnvironment` detects the `MiniNT` registry key automatically and configures rendering, WMI/camera fallbacks, low-RAM reclamation, OS-less scoring, and portable storage out of the box—no setup flags required.

### WinPE Engineering & Runtime Matrix (`v5.1.0`)

Standard .NET WPF diagnostics often crash or return empty telemetry in stripped WinPE images because `.NET Framework 4.0` `wminet_utils.dll`, Media Foundation (`mf.dll` / `mfreadwrite.dll`), `Segoe MDL2 Assets`, Explorer shell, or WDDM GPU drivers are absent. LaptopTester handles every barrier natively:

| WinPE Challenge | LaptopTester v5.1.0 Implementation |
| :--- | :--- |
| **Environment &amp; Capability Probing** | `WinPeEnvironment` checks `HKLM\SYSTEM\CurrentControlSet\Control\MiniNT` (`IsWinPe`) plus 5 live runtime probes (`HasWmi`, `HasAudio`, `HasShell`, `HasDwm`, `HasNetwork`), `IsReadOnlyMedia`, and `IsIconFontInstalled`. |
| **Missing `wminet_utils.dll` (`Win32Exception 126`)** | **`NativeWmiClient`** queries `wbemprox.dll` (`IWbemLocator` / `IWbemServices` / `IWbemClassObject`) directly on MTA COM threads—zero `System.Management` dependency—backed by Registry (`BIOS`, `CentralProcessor\0`, `ProductName`) and Win32 (`EnumDisplaySettings`, `GetSystemPowerStatus`) fallbacks. |
| **Missing Media Foundation (`mf.dll`)** | Dual-stack camera engine: **Windows Media Foundation** on full Windows plus pure Win32 Video for Windows (**`VfwCameraSession`** via `avicap32.dll` + `msvfw32.dll` supporting `YUY2`, `UYVY`, `NV12`, `I420`, `RGB24`, `BGRA32`, `MJPG`), guarded by `IsLikelyCameraPnpDevice` so audio endpoints cannot appear as phantom webcams. |
| **OS-Less Guided Check Scoring** | `ShopCheckoutService` detects `_winPe.IsWinPe` and automatically skips Windows-installed **Driver Health** &amp; **Startup Audit** scans (rather than penalizing a clean or wiped drive) while accurately grading CPU, Anti-Fake, Battery, and SSD S.M.A.R.T. |
| **Low-RAM &amp; `X:\` RAM Disk Safety** | Excludes `X:\` WinPE RAM disks from storage checks/benchmarks, caps Memory Benchmark buffers at `&lt;= 25%` of physical free RAM (`ComputeSafeMemoryBufferSizeBytes`), and proactively compacts/reclaims the **LOH** immediately after Memory Benchmark &amp; RAM Stress tests (`~161 MB` Private after 2 runs) for `4–8 GB` rescue boots. |
| **WinPE-Safe Battery Stress &amp; Exports** | `BatteryTestService.Stress` skips Browser/Office/YouTube workloads in WinPE while running pure compute drain measurement; report saving falls back cleanly to portable `<ExeDir>\Reports\` even when Explorer (`HasShell == false`) is stripped. |
| **Offline-First Silence &amp; Online Sync** | Skips background GitHub release update checks in WinPE so air-gapped rescue environments stay silent; when internet is reachable, anonymous community run-counter sync runs with a short 4-second timeout (silent when offline and safe on read-only USB/ISO media). |
| **Tier-0 Graphics, Fonts &amp; S.M.A.R.T.** | Engages `RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly`, renders pure WPF vector SVG icons (`SvgIcon` / `SvgText` — zero tofu glyphs even without `segmdl2.ttf` or `seguisym.ttf`), clamps maximized windows above the taskbar on `125%` DPI Win11PE, bundles **QuestPDF Lato** TTF fonts, maps `CIM_CHAR16` (`103`) drive letters alongside NVMe Log Page `0x02`, and resolves `Data/` across 4 tiers (`<ExeDir>\Data` &rarr; `%LOCALAPPDATA%` &rarr; `%TEMP%` &rarr; in-memory read-only). |

### Real WinPE Screenshot

<p align="center">
  <img src="docs/screenshots/winpe-storage.png" alt="LaptopTester Storage S.M.A.R.T. and Speed Test running live inside WinPE" width="760" />
  <br />
  <sub><em>Storage S.M.A.R.T. &amp; speed benchmark running live inside WinPE with <code>X:\</code> excluded and internal SATA SSD + USB drives mapped accurately.</em></sub>
</p>

### Unattended WinPE Self-Test (`--winpe-selftest`)

Technicians and contributors can verify diagnostics, screenshots, exports, and window closure automatically inside WinPE or Windows using the ViewModel-driven runner (`WinPeSelfTestRunner`):

```cmd
:: Double-click helper placed beside LaptopTester-v*.exe:
Run-WinPE-SelfTest.cmd

:: Or invoke directly from cmd.exe / PowerShell:
LaptopTester-v5.1.0.exe --winpe-selftest --force-start --selftest-out="X:\Logs"
```

- Executes `34` automated ViewModel checks across diagnostic screens, captures **`32`+ populated PNG screenshots** (`ExpectedScreenshotCount = 32`), exports **6 report formats**, verifies single-click `Close (X)` via UI Automation, and checks for zero `[ERR]` / `[FTL]` dispatcher faults.
- Outputs `winpe-selftest-report.txt`, `winpe-selftest-report.json`, `selftest-exports/`, and `selftest-screenshots/`.
- Additional WinPE helpers in `scripts/`: `Run-WinPE-UI-Test.cmd` (launches `--winpe-ui-e2e`) and `Capture-WinPE-Screen.cmd`.

---

## Overview and Philosophy

LaptopTester consolidates guided buyer checklists, interactive screen/input/audio/camera tests, safe stress tests, anti-tampering cross-checks, and shareable audit reports into a single self-contained `.exe`.

- **100% Unlocked &amp; Free Forever:** Licensed under **GNU GPL v3.0** (`GPL-3.0-only`) by **Lê Ẩn (`anlvdt`)**. Every diagnostic module, benchmark, and export format is unlocked out of the box—no Pro paywall, no ads, no affiliate links, no license keys, and no watermarks.
- **Zero-Install Portable Single-File Binary:** Ships as a self-contained single-file executable for Windows 10 and Windows 11—**`71.13 MiB` (`74,586,984` bytes, `win-x64`)** and **`65.59 MiB` (`68,771,933` bytes, `win-arm64`)**—using native Windows Media Foundation and VFW instead of bulky third-party video binaries.
- **No Kernel Drivers / Safe User-Mode Diagnostics:** Operates cleanly under Windows Defender, Smart App Control, VBS/HVCI, and corporate security policies without ever loading vulnerable kernel drivers such as `WinRing0`.
- **Offline-First:** Every diagnostic, anti-fake cross-check, history comparison, and report export runs 100% offline. Optional online features (GitHub Releases update checks, opt-in anonymous usage metrics, and BYOK AI advisor) never block local testing.

---

## Key Features

### Guided Checkup, Buyer Verification & Anti-Fake Protection
- **Unified Guided Check (`Checkup`):** Streamlined flow—choose a preset (*Buy / Sell Used Laptop*, *Check My Laptop Health*, *Thorough Full Inspection*), run automated hardware, Anti-Fake, battery, SSD, driver, and startup scans, optionally test 6 peripherals (*Display*, *Keyboard*, *Touchpad*, *Speaker*, *Microphone*, *Camera*) with a zero dead-end return bar, and review a calibrated **Traffic-Light Verdict** (`Green` / `Yellow` / `Red`) with plain-language buyer recommendations.
- **Dual-Tier Cross-Verification (`CT-01`..`CT-12`):** Cross-checks all 21 diagnostic tests against complementary hardware/OS signals (e.g., pending 0%-on-AC battery confirmation `CT-01`, multi-source S.M.A.R.T. checks, and localized EN/VI `CT-12` conflict summaries), downgrading explained or conflicting failures to `Warning` with plain-language `CrossCheckNote` explanations.
- **Anti-Fake Hardware Verification:** Cross-checks WMI (`NativeWmiClient`), Registry, raw **SMBIOS**, **EDID**, **CPUID**, and physical disk geometry to catch spoofed CPU strings, swapped LCD panels, multi-partition fake-capacity SSDs, or altered OS strings—with device-aware rules for Microsoft Surface and Intel U/G7 Ultrabooks.

### Battery, Charger, Storage & Display Diagnostics
- **Battery Health &amp; Abnormal Battery Guard:** Reports factory vs. full-charge capacity, wear %, cycle count, 2-cell `7.4V` support, and controlled drain tests. Detects `0% on AC` / `&lt; 6.0V` abnormal battery faults across every screen (avoiding false `99%` EEPROM readings), confirms `0%-on-AC` after 2 minutes, and treats replaceable battery issues fairly.
- **Capacity-Aware Charger Assessment:** Uses `CallNtPowerInformation(SystemBatteryState)` to grade adapter wattage against battery capacity (`45W` OEM chargers no longer fail unfairly) and diagnose `0 W` AC-bypass battery faults accurately.
- **Storage S.M.A.R.T. &amp; Unbuffered Benchmarks:** Reads NVMe Log Page `0x02` (`IOCTL_STORAGE_QUERY_PROPERTY`), `MSFT_StorageReliabilityCounter`, and ATA WMI health/temperature in user mode (classifying SATA vs. NVMe SSDs accurately alongside `CIM_CHAR16` drive mapping) with multi-source S.M.A.R.T. cross-verification across drive switches, plus sequential/random benchmarks.
- **Fullscreen Display Check:** Dead-pixel solid colors, uniformity, gradient banding, backlight bleed, refresh rate, resolution, and localized EDID panel info.

### Peripherals, Connectivity & System Benchmarks
- **Keyboard &amp; Touchpad:** Full visual keyboard matrix test (including function keys **without needing `Fn` lock**), held-key cleanup, and multi-touch touchpad precision test.
- **Speakers, Microphone &amp; Webcam:** Left/right stereo sweep &amp; passive `PHÁT STEREO` indicator, live microphone waveform/loopback check with privacy/mute warning banner (quiet-room captures graded as `Warning` instead of false `Failed`), and webcam preview via Media Foundation + Win32 VFW fallback (`x64`, `ARM64`, and WinPE).
- **USB Ports, Wi-Fi, Bluetooth &amp; Speed Test:** Real-time USB insertion &amp; link-speed detection, nearby Wi-Fi diagnostics (up to **6 GHz**), Ethernet link status, Bluetooth readiness, and stabilized network speed testing.
- **CPU, RAM &amp; DX12 GPU Benchmarks:** Multi-core CPU, memory bandwidth/latency, and DirectX 12 compute GPU benchmarks with real-time temperature/clock telemetry and immediate LOH compaction after completion so repeated runs keep memory minimal.
- **Driver Health, Startup Audit, BIOS &amp; License:** Detects `Code 10/43` hardware faults separately from `Code 28` missing software drivers, filters `#0` false positives, audits startup apps, inspects BIOS/UEFI details, and probes native Windows license + ACPI `MSDM`.

### Live Tracking, Reports, History Compare & BYOK AI Advisor
- **21-Tool Hub Live Sync (`TestResultsStore`):** Live status pills (`Passed`, `Warning`, `Failed`, `Not Tested`) across all **21** individual tools in **Single Tests**.
- **Multi-Format Exports:** Export **PDF**, **HTML**, **JSON**, **Buyer Summary**, or Print views with aligned `hasFailedCritical` Traffic-Light verdict priority, `crossCheckFindings` in JSON, masked-serial Buyer Summary cross-check notes, **True Black-and-White** support (bundled QuestPDF **Lato** fonts for WinPE), and `MaskSensitiveData` redaction for serials and MAC addresses.
- **Save to History &amp; Compare 2 Latest:** One-click **Save to History** and status-aware **Compare 2 Latest** diffing (**Improved / Regressed / Unchanged**).
- **Optional BYOK AI Advisor:** Supports **Groq**, **Cloudflare Workers AI**, **OpenRouter**, **Google Gemini**, **OpenAI**, and local **Ollama** endpoints with keys encrypted via **Windows DPAPI**.

### Bilingual, Responsive & Accessible UI
- **100% English &amp; Vietnamese Parity:** Live instant language switching across **`3,067` XAML keys** and **`3,343` C# keys** validated in CI (including live `Storage`, `Battery`, `Settings`, and `EDID` relocalization).
- **Continuous Auto-Fit &amp; DPI Scaling:** Automatically scales cleanly for `1280×720`, `1690×898` (`112%`), and `1920×1020` maximized (`120%`) with 1-click toggle back to `100%`, single-click maximized Close (`X`), and `Ctrl+K` Command Palette.

---

## Screenshots (`v5.1.0`)

<p align="center">
  <img src="docs/screenshots/dashboard-dark.png" alt="LaptopTester v5.1.0 Fluent 2 Dashboard (Dark Theme)" width="900" />
</p>

| Light Theme &amp; System Overview | Guided Check Verdict &amp; Buyer Advice |
| :---: | :---: |
| <img src="docs/screenshots/dashboard-light.png" alt="LaptopTester v5.1.0 Dashboard (Light Theme)" width="440" /> | <img src="docs/screenshots/guided-verdict.png" alt="LaptopTester v5.1.0 Guided Check Traffic-Light Verdict" width="440" /> |
| **Single Tests Hub (21 Diagnostic Modules)** | **CPU / DX12 GPU / Memory Benchmark** |
| <img src="docs/screenshots/hardware-hub.png" alt="LaptopTester v5.1.0 Single Tests Hub (21 Modules)" width="440" /> | <img src="docs/screenshots/benchmark.png" alt="LaptopTester v5.1.0 System Benchmark" width="440" /> |
| **Test Report (KPIs &amp; Multi-Format Export)** | **Side-by-Side History Compare** |
| <img src="docs/screenshots/report.png" alt="LaptopTester v5.1.0 Test Report" width="440" /> | <img src="docs/screenshots/compare.png" alt="LaptopTester v5.1.0 Side-by-Side History Compare" width="440" /> |

---

## Download, Verification and CLI Options

Download the latest portable builds from [GitHub Releases](https://github.com/anlvdt/LaptopTester/releases/latest) (`v5.1.0`):

| Architecture | Package | Size | Notes |
| :--- | :--- | :--- | :--- |
| **Windows 10/11 x64 &amp; WinPE** | `LaptopTester-v5.1.0-win-x64.zip` | `71.13 MiB` | Standard Intel &amp; AMD laptops + WinPE x64 |
| **Windows 10/11 ARM64** | `LaptopTester-v5.1.0-win-arm64.zip` | `65.59 MiB` | Snapdragon X &amp; ARM64 laptops |
| **Checksums** | `SHA256SUMS.txt` | — | SHA-256 hashes for all release archives &amp; binaries |
| **Malware Scan** | `MALWARE_SCAN_REPORT.txt` | — | ClamAV scan output (`0` infected files) published with every release |

### Verifying Your Download

Verify the archive SHA-256 hash against `SHA256SUMS.txt` in PowerShell before running:

```powershell
Get-FileHash .\LaptopTester-v5.1.0-win-x64.zip -Algorithm SHA256
```

### Windows SmartScreen & Built-in Auto-Updater

- **Unsigned Release Notice:** LaptopTester's code signing policy is prepared for the **SignPath Foundation** free open-source signing program (see [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md)); until Authenticode signing is active, releases ship unsigned with verifiable `SHA256SUMS.txt` checksums and ClamAV scan reports, so Windows SmartScreen may display an *"Unknown publisher"* prompt on first launch. **LaptopTester never asks users to disable Microsoft Defender.**
- **Fail-Closed Auto-Updater:** Built-in update checks query the GitHub Releases API, verify the downloaded payload's SHA-256 checksum against `SHA256SUMS.txt`, and validate the Windows PE (`MZ`) header before applying any update.

### Command-Line Options

| Flag | Purpose |
| :--- | :--- |
| `--winpe-selftest` | Runs the automated ViewModel-driven self-test suite (`34` checks), captures `32`+ screenshots, exports 6 report formats, and exits cleanly. |
| `--winpe-ui-e2e` | Runs the headless UI Automation E2E suite using the bundled `agent-desktop` helper with zero PowerShell dependency. |
| `--selftest-out=<dir>` | Sets the output directory for `--winpe-selftest` reports, exports, and screenshots (also accepts `--selftest-out <dir>`). |
| `--force-start` / `/force` | Bypasses stale single-instance mutex locks when recovering from an interrupted restart or update. |

---

## Security, Privacy and Driver Policy

- **Safe User-Mode Diagnostics (No Kernel Drivers):** `HardwareSensorPolicy.LegacyKernelSensorsEnabled => false` ensures LaptopTester never loads `WinRing0` or similar drivers flagged by Windows Defender, Smart App Control, VBS/HVCI, or anti-cheat software.
- **Local-First Privacy Controls:** Diagnostics, history sessions, and exports stay local. Optional anonymous aggregate usage metrics (`EnableAnonymousUsageMetrics`) and user feedback run against Firebase Cloud Functions (see [firebase/README.md](firebase/README.md)), remain disabled in WinPE, and never collect personal files or unmasked credentials.
- **Code Signing Transparency:** Build-to-release integrity controls, checksums, malware scan reports, and third-party dependency licenses are documented in [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md).

---

## Build, Test and Publish from Source

### Prerequisites

- **Windows 10 / 11** with [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (required to run the WPF desktop UI and Windows test suites)
- **macOS / Linux:** .NET 8.0 SDK supports cross-building with `-p:EnableWindowsTargeting=true` and running localization validation via `python3` / PowerShell (`pwsh`)
- **Python 3.12+** (optional, for XAML localization &amp; Vietnamese string-length checks)
- **Node.js 20+ / 22+** (optional, for Firebase Cloud Functions tests)

### Restore, Build & Test (Windows)

```powershell
# Restore NuGet packages
dotnet restore src/LaptopTesterPro.sln

# Build in Release mode (0 warnings, 0 errors)
dotnet build src/LaptopTesterPro.sln -c Release --no-restore

# Run the full test suite (2,236 / 2,236 tests verified — 2,235 Non-UIA + 1 UIA)
dotnet test src/LaptopTesterPro.Tests/LaptopTesterPro.Tests.csproj -c Release --no-build --filter "FullyQualifiedName!~MainWindowAutomation"
dotnet test src/LaptopTesterPro.Tests/LaptopTesterPro.Tests.csproj -c Release --no-build --filter "FullyQualifiedName~MainWindowAutomation"

# Or run all 2,236 tests in a single unfiltered pass
dotnet test src/LaptopTesterPro.Tests/LaptopTesterPro.Tests.csproj -c Release --no-build
```

### Publish a Portable Single-File Executable

```powershell
# Windows x64 (also compatible with WinPE x64)
dotnet publish src/LaptopTesterPro.UI/LaptopTesterPro.UI.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish/win-x64

# Or use the compressed WinPE Portable profile
dotnet publish src/LaptopTesterPro.UI/LaptopTesterPro.UI.csproj -p:PublishProfile=WinPE-Portable

# Windows ARM64
dotnet publish src/LaptopTesterPro.UI/LaptopTesterPro.UI.csproj -c Release -r win-arm64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish/win-arm64
```

### Cross-Platform Build & Validation (macOS / Linux)

```bash
# Quick compile check helper on macOS
./scripts/dev-macos.sh

# Direct Windows-targeting build on macOS/Linux
dotnet build src/LaptopTesterPro.sln -c Release -p:EnableWindowsTargeting=true

# Validate localization keys & Vietnamese string lengths
python3 scripts/check-vi-length.py
pwsh ./scripts/validate-localization.ps1

# Test optional Firebase Cloud Functions
cd firebase/functions && npm install && npm test
```

---

## Project Structure

```text
LaptopTesterPro/
├── .github/workflows/       # CI/CD workflows (build-wpf.yml, release.yml, capture-screenshots.yml, e2e-agent-desktop.yml)
├── docs/screenshots/        # Native Windows & WinPE application screenshots for README
├── firebase/                # Optional Firebase Cloud Functions & default-deny security rules
├── scripts/                 # Developer helpers, Run-WinPE-SelfTest.cmd, screenshot capture & localization checks
├── src/
│   ├── LaptopTesterPro.sln
│   ├── LaptopTesterPro.Core/    # Diagnostics, NativeWmiClient, VfwCameraSession, WinPeEnvironment, exports
│   ├── LaptopTesterPro.UI/      # .NET 8 WPF Fluent 2 UI, GuidedCheck, Auto-Fit shell, WinPeSelfTestRunner, EN/VI
│   └── LaptopTesterPro.Tests/   # 2,236 unit, integration, WinPE & UI automation tests
├── CHANGELOG.md             # Release history (through v5.1.0)
├── CODE_OF_CONDUCT.md       # Contributor Covenant Code of Conduct
├── CODE_SIGNING_POLICY.md   # SignPath Foundation & artifact security policy
├── CONTRIBUTING.md          # Contribution workflow & verification guide
├── LICENSE                  # GNU General Public License v3.0 (GPL-3.0-only)
└── VERSION                  # Current release version (5.1.0)
```

---

## Documentation and Community

- [Changelog](CHANGELOG.md) — Version history and detailed `v5.0.0`–`v5.1.0` release notes
- [Contributing Guide](CONTRIBUTING.md) — Setup, coding guidelines, localization checks, and PR checklist
- [Code Signing Policy](CODE_SIGNING_POLICY.md) — Release integrity, SignPath policy, privacy boundaries, and dependency licenses
- [Code of Conduct](CODE_OF_CONDUCT.md) — Community standards and reporting guidelines
- [Firebase Backend Notes](firebase/README.md) — Optional `recordUsage` and `submitFeedback` Cloud Functions overview
- [CI Workflows](.github/workflows/build-wpf.yml) — Automated build, unit tests, `agent-desktop` Windows E2E ([e2e-agent-desktop.yml](.github/workflows/e2e-agent-desktop.yml)), and ClamAV malware scanning ([release.yml](.github/workflows/release.yml), [scan-existing-release.yml](.github/workflows/scan-existing-release.yml))

---

## Credits and Acknowledgements

LaptopTester is created and maintained by **Lê Ẩn (`anlvdt`)** ([GitHub](https://github.com/anlvdt/LaptopTester) · [Facebook](https://fb.com/anlvdt)) and builds upon outstanding open-source projects:

- **Hardware &amp; System Libraries:** [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor), [Vortice.DXGI](https://github.com/amerkoleci/Vortice.Windows), [ComputeSharp](https://github.com/Sergio0694/ComputeSharp), [NAudio](https://github.com/naudio/NAudio)
- **UI, MVVM &amp; Reporting:** [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet), [QuestPDF](https://github.com/QuestPDF/QuestPDF), [QRCoder](https://github.com/codebude/QRCoder), [Serilog](https://github.com/serilog/serilog)
- **Inspiration:** [laptop_battery_test](https://github.com/duyluandethuong/laptop_battery_test) by Duy Luan

---

## License

Copyright &copy; 2025-2026 **Le Van An** and **LaptopTester Contributors** (<https://github.com/anlvdt/LaptopTester>).

This program is free software: you can redistribute it and/or modify it under the terms of the **GNU General Public License as published by the Free Software Foundation, either version 3 of the License, or (at your option) any later version**.

See [LICENSE](LICENSE) for the full license text.
