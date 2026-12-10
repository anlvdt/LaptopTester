<div align="center">
  <img src="src/LaptopTesterPro.UI/Assets/app-icon-512.png" alt="LaptopTester Logo" width="96" />
  <h1>LaptopTester</h1>
  <p><strong>Comprehensive, Portable Windows &amp; WinPE Laptop Diagnostics &amp; Pre-Purchase Hardware Verification</strong></p>

  <p>
    <a href="https://github.com/anlvdt/LaptopTester/releases/latest">
      <img src="https://img.shields.io/badge/release-v5.0.0-2563eb?style=flat-square" alt="Release v5.0.0" />
    </a>
    <a href="LICENSE">
      <img src="https://img.shields.io/badge/license-GPL--3.0--only-16a34a?style=flat-square" alt="License: GPL-3.0-only" />
    </a>
    <img src="https://img.shields.io/badge/platform-Windows%2010%20%7C%2011%20(x64%20%2F%20ARM64)-0ea5e9?style=flat-square" alt="Platform: Windows 10/11 x64 & ARM64" />
    <img src="https://img.shields.io/badge/WinPE-NHV%20BOOT%20%7C%20Anhdv%20Boot-7c3aed?style=flat-square" alt="WinPE: NHV BOOT & Anhdv Boot" />
    <img src="https://img.shields.io/badge/.NET-8.0%20WPF-512bd4?style=flat-square" alt=".NET 8.0 WPF" />
    <a href="https://github.com/anlvdt/LaptopTester/actions/workflows/build-wpf.yml">
      <img src="https://github.com/anlvdt/LaptopTester/actions/workflows/build-wpf.yml/badge.svg" alt="Build & Test CI" />
    </a>
  </p>
</div>

---

**Buying a new, open-box, or pre-owned laptop?** **LaptopTester** helps you verify real hardware specifications, catch spoofed or tampered components, inspect battery/SSD/screen/peripheral health, and export a shareable report in minutes—either on **Windows 10/11** or directly from a **Windows PE (WinPE)** rescue USB without booting or touching the target laptop's drive. It is **100% free, GNU GPL v3.0 open-source, portable (zero installation)**, and has no ads, paywalls, watermarks, or license keys.

---

## What's New in v5.0.0

- **Simple Mode (4-Tab) & Pro Mode (22-Tool):** Defaults to a streamlined **Simple** interface (`Home`, `Guided Check`, `Report`, `History`) on standard Windows while automatically switching to the full **Pro** workspace (`22` individual tools) on **Windows PE**, with a 1-click shell toggle (`ShellUiModeToggle`), Settings switch, and Onboarding persona sync.
- **Unified Guided Check (4 Steps):** Combines automated hardware, Anti-Fake, battery, SSD, driver, and startup diagnostics (`ShopCheckoutService`) with an optional 6-item peripheral walkthrough (`Display`, `Keyboard`, `Touchpad`, `Speaker`, `Microphone`, `Camera`) featuring a zero dead-end return bar, a **Traffic-Light Verdict** (`Green` / `Yellow` / `Red`), plain-language buyer advice, and 1-click PDF/HTML export.
- **Intent-First Dashboard:** Streamlined home screen with 1 primary hero CTA + 3 situation cards (*Buy / Sell Used Laptop*, *Check My Laptop Health*, *Individual Tools (Technician)*), live test progress summary, and responsive `1280×720` / `1920×1020 @ 125% DPI` fit.
- **Report Traffic-Light Banner & 1-Click Retest:** Color-coded report summary with up to 3 top attention highlights, accurate partial-check verdicts, Light-theme KPI card parity, and direct **Retest** buttons on `Failed` or `Warning` rows.
- **Battery & Charger Reliability:** Unified abnormal battery detection (`0% on AC` or `< 6.0V`, bypassing misleading `99%` EEPROM health) across every module with clear *"Not charging"* status, 2-cell `7.4V` support, and `CallNtPowerInformation(SystemBatteryState)` accurate `0 W` AC-bypass battery-fault diagnosis.
- **First-Class WinPE & 44-Screen Polish:** Pure COM `NativeWmiClient` (`wbemprox.dll`), Win32 Video for Windows (`VfwCameraSession`) webcam fallback, `SoftwareOnly` WPF rendering, `CIM_CHAR16` S.M.A.R.T. partition mapping, `34/34 PASS` unattended `--winpe-selftest`, `2,951` XAML + `3,159` C# localization keys, and `0` duplicate UIA button names.

---

## Table of Contents

- [What's New in v5.0.0](#whats-new-in-v500)
- [Quick Start (3 Steps)](#quick-start-3-steps)
- [Quick Demo: Buyer Checkout and Anti-Fake Check](#quick-demo-buyer-checkout-and-anti-fake-check)
- [Simple Mode vs. Pro Mode](#simple-mode-vs-pro-mode)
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

1. **Download & Extract:** Grab `LaptopTester-v5.0.0-win-x64.zip` (or `win-arm64.zip`) from [GitHub Releases](https://github.com/anlvdt/LaptopTester/releases/latest) and extract the single `.exe` to a USB drive, Desktop, or rescue boot stick.
2. **Launch on Windows or WinPE:**
   - **On Windows 10/11:** Right-click the `.exe` &rarr; **Run as administrator** *(recommended)* for full battery wear, NVMe S.M.A.R.T., and Anti-Fake cross-checks *(standard user mode also works for everyday checks)*.
   - **On Windows PE (WinPE):** Double-click the `.exe` directly from your **NHV BOOT** / **Anhdv Boot** / WinPE USB—LaptopTester automatically switches to **Pro Mode** (`22` tools), software WPF rendering, and portable `Data/` &amp; `Reports/` storage alongside the `.exe`.
3. **Run & Export:** Click **Buy / Sell Used Laptop** on the Intent-First Dashboard for the 4-step **Unified Guided Check**, switch between **Simple** and **Pro** anytime on the top bar, and export a clean **PDF** or **HTML** report.

---

## Quick Demo: Buyer Checkout and Anti-Fake Check

<p align="center">
  <img src="docs/screenshots/demo-buyer-checkout.gif" alt="LaptopTester v5.0.0 Buyer Checkout & Anti-Fake Demo Walkthrough" width="900" />
</p>

- **1-Click Overall Verdict:** **Unified Guided Check** and **Shop / Buyer Checkout** automatically scan hardware, drivers, startup health, battery wear, and SSD health into a `0–100` score and **Traffic-Light Verdict** (`Green` / `Yellow` / `Red`).
- **Anti-Fake Cross-Check:** Compares Windows-reported specs against SMBIOS, EDID, CPUID, Registry, and raw physical disk geometry so tampered CPU strings, mismatched panels, or inflated SSDs stand out immediately.
- **Shareable Clean Report:** Export color or printer-friendly black-and-white **PDF / HTML** reports with sensitive serial numbers and MAC addresses redacted by default (`MaskSensitiveData`).

---

## Simple Mode vs. Pro Mode

`AppSettings.UiMode` (`Auto` by default) adapts the workspace automatically to the user and environment, and can be switched anytime via the top-bar toggle pill (`ShellUiModeToggle`), **Settings**, or **Onboarding**:

| Aspect | Simple Mode (4 Tabs) | Pro Mode (22 Tools) |
| :--- | :--- | :--- |
| **Target Users** | Everyday laptop buyers, sellers, and quick checkups | Technicians, refurbishers, repair shops, and WinPE boot kits |
| **Default Environment** | Standard **Windows 10 / 11** (`UiMode = Auto`) | **Windows PE (WinPE)** automatically (`WinPeEnvironment.IsWinPe == true`) |
| **Navigation Layout** | 4 focused tabs: **Home**, **Guided Check**, **Report**, **History** | Full 6-tab workspace (`Workflows`, `Hardware Hub`, `Devices Hub`, `Report`, `History`) unlocking all **22** diagnostic modules |
| **Guided Experience** | 4-step **Unified Guided Check** (Preset &rarr; Auto Scan &rarr; Optional 6 Peripherals &rarr; Traffic-Light Verdict) | Guided workflows (`2×2` grid) + direct access to every individual sensor, benchmark, and audit view |
| **Switching** | 1-click pill on the top shell bar (`ShellUiModeToggle`), **Settings**, or **Onboarding** | Instant 1-click toggle back to Simple Mode anytime without losing test results |

---

## First-Class Windows PE (WinPE) Support

### Why Test Laptops in WinPE?

- **Pre-OOBE New Laptop Inspection:** Verify CPU, RAM, NVMe S.M.A.R.T., display dead pixels/bleed, keyboard, touchpad, speakers, and webcam before completing Windows Out-Of-Box setup.
- **OS-Less or Wiped Used Laptops:** Inspect second-hand machines with a wiped SSD, BitLocker lock, or broken Windows installation straight from a technician's bootable USB.
- **Zero Footprint on Target Hardware:** Everything runs in memory from your USB drive (`Data/`, `Reports/`, and `logs/` stay on the USB alongside the `.exe`), leaving zero files or registry changes on the tested laptop.

### Verified Rescue Environments

- **NHV BOOT** (Standard &amp; Extreme WinPE builds)
- **Anhdv Boot** (WinPE 10 / 11 rescue builds)
- Standard **Microsoft Windows PE (WinPE)** &amp; **Windows RE (WinRE)** environments

### 3-Step WinPE USB Setup

1. Copy `LaptopTester-v5.0.0.exe` (and optionally `scripts/Run-WinPE-SelfTest.cmd`) onto any folder on your bootable WinPE USB (e.g., `USB:\Tools\LaptopTester\`).
2. Boot the target laptop into **NHV BOOT**, **Anhdv Boot**, or WinPE and launch `LaptopTester-v5.0.0.exe`.
3. LaptopTester detects the `MiniNT` registry key (`WinPeEnvironment`), automatically enables **Pro Mode**, engages `SoftwareOnly` WPF rendering, excludes the `X:\` RAM disk from storage benchmarks/checks, and stores settings, history, logs, and exported PDF/HTML reports in portable folders right next to the `.exe`.

### WinPE Engineering Matrix

Standard .NET WPF diagnostics often crash or return empty telemetry in stripped WinPE images because `.NET Framework 4.0` `wminet_utils.dll`, Media Foundation (`mf.dll` / `mfreadwrite.dll`), `Segoe MDL2 Assets`, or GPU drivers are absent. LaptopTester solves each barrier natively:

| WinPE Challenge | LaptopTester v5.0.0 Architecture |
| :--- | :--- |
| **Missing `wminet_utils.dll` (`Win32Exception 126`)** | **`NativeWmiClient`** calls `wbemprox.dll` (`IWbemLocator` / `IWbemServices` / `IWbemClassObject`) directly via native COM interop, paired with Registry (`BIOS`, `CentralProcessor\0`, `ProductName`) and Win32 (`EnumDisplaySettings`, `GetSystemPowerStatus`) fallbacks. |
| **Missing Media Foundation (`mf.dll`)** | Dual-stack camera engine: **Windows Media Foundation** on full Windows plus pure Win32 Video for Windows (**`VfwCameraSession`** via `avicap32.dll` + `msvfw32.dll` supporting `YUY2`, `UYVY`, `NV12`, `I420`, `RGB24`, `BGRA32`, `MJPG`), guarded by `IsLikelyCameraPnpDevice` to prevent phantom audio endpoints. |
| **Missing WDDM GPU Driver / Tier-0 Graphics** | Automatically sets `RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly` when `WinPeEnvironment.IsWinPe` or `RenderCapability.Tier == 0`, with PCI ID GPU naming fallback. |
| **Missing Icon &amp; PDF Fonts** | **`SegoeMdl2Fallback`** registers a GPL-safe Unicode symbol fallback when `segmdl2.ttf` is absent, and **QuestPDF** bundles **Lato** TTF fonts directly inside the binary for clean PDF exports in WinPE. |
| **Read-Only Media &amp; `X:\` RAM Disk** | Excludes `X:\` WinPE RAM disks from storage checks and uses **`AppDataPathResolver`** 4-tier resolution: `<ExeDir>\Data` (portable USB) &rarr; `%LOCALAPPDATA%\LaptopTesterPro` &rarr; `%TEMP%\LaptopTesterPro` &rarr; safe in-memory read-only mode (for locked ISOs/CDs). |
| **Storage S.M.A.R.T. Partition Mapping** | User-mode `IOCTL_STORAGE_QUERY_PROPERTY` (NVMe Log Page `0x02`) + `MSFT_StorageReliabilityCounter` with `NativeWmiClient` `CIM_CHAR16` (`103`) normalization so `MSFT_Partition.DriveLetter` (`C:`) maps accurately in WinPE. |

### Real WinPE Screenshots

| Storage S.M.A.R.T. &amp; SSD Speed Test (WinPE) | Unified Guided Check &amp; Verdict (WinPE) |
| :---: | :---: |
| <img src="docs/screenshots/winpe-storage.png" alt="LaptopTester v5.0.0 Storage S.M.A.R.T. and Speed Test in WinPE" width="440" /> | <img src="docs/screenshots/winpe-shopcheckout.png" alt="LaptopTester v5.0.0 Unified Guided Check Verdict in WinPE" width="440" /> |

### Unattended WinPE Self-Test (`--winpe-selftest`)

Technicians and contributors can verify every screen and export format automatically inside WinPE or Windows using the ViewModel-driven runner (`WinPeSelfTestRunner`):

```cmd
:: Double-click helper located beside LaptopTester-v*.exe:
Run-WinPE-SelfTest.cmd

:: Or invoke directly from cmd.exe / PowerShell:
LaptopTester-v5.0.0.exe --winpe-selftest --force-start --selftest-out="X:\Logs"
```

- Drives **34 end-to-end ViewModel checks** (`34/34 PASS`, `0 WARN`, `0 FAIL` verified on `v5.0.0`), captures **32 populated PNG screenshots**, exports **6 report formats**, verifies single-click `Close (X)` via UI Automation, and checks for zero `[ERR]` / `[FTL]` dispatcher faults.
- Outputs `winpe-selftest-report.txt`, `winpe-selftest-report.json`, `selftest-exports/`, and `selftest-screenshots/`.

---

## Overview and Philosophy

LaptopTester consolidates guided buyer checklists, interactive screen/input/audio/camera tests, safe stress tests, anti-tampering cross-checks, and shareable audit reports into a single self-contained `.exe`.

- **100% Unlocked &amp; Free Forever:** Licensed under **GNU GPL v3.0** (`GPL-3.0-only`) by **Lê Ẩn (`anlvdt`)**. Every diagnostic module, benchmark, and export format is unlocked out of the box—no Pro paywall, no ads, no affiliate links, no license keys, and no watermarks.
- **Zero-Install Portable Single-File Binary:** Ships as a self-contained single-file executable for Windows 10 and Windows 11—**`70.71 MiB` (`~70.7 MB`, `win-x64`)** and **`65.20 MiB` (`~65.2 MB`, `win-arm64`)**—using native Windows Media Foundation and VFW instead of bulky third-party video binaries.
- **No Kernel Drivers / Safe User-Mode Diagnostics:** Operates cleanly under Windows Defender, Smart App Control, VBS/HVCI, and corporate security policies without ever loading vulnerable kernel drivers such as `WinRing0`.
- **Offline-First:** Every diagnostic, anti-fake cross-check, history comparison, and report export runs 100% offline. Optional online features (GitHub Releases update checks, opt-in anonymous usage metrics, and BYOK AI advisor) never block local testing.

---

## Key Features

### Guided Workflows, Intent-First Home & Anti-Fake Protection
- **Unified Guided Check (`v5.0.0`):** A 4-step buyer &amp; technician flow—(1) choose scenario preset (*Buy Used* / *Health Check* / *Full Inspection*), (2) run automated hardware, Anti-Fake, battery, SSD, driver, and startup scans, (3) optionally step through 6 interactive peripheral tests (*Display*, *Keyboard*, *Touchpad*, *Speaker*, *Microphone*, *Camera*) with a zero dead-end return bar, and (4) review a **Traffic-Light Verdict** (`Green` / `Yellow` / `Red`) with plain-language buying advice and 1-click PDF/HTML export.
- **Intent-First Dashboard:** Clean home screen featuring 1 hero CTA + 3 situation cards (*Buy / Sell Used Laptop*, *Check My Laptop Health*, *Individual Tools (Technician)*) alongside live `TestResultsStore` progress.
- **Shop &amp; Buyer Checkout:** Streamlined pre-sale and retail handoff inspection producing a `0–100` score, top risk alerts, live store sync, 1-click peripheral/full-report shortcuts, and a clean buyer summary sheet.
- **Guided Workflows (`2×2` Grid) &amp; Smart Re-test:** Responsive `2×2` workflow launcher designed to fit `1280×720` screens without clipping, featuring a progress bar, live auto-sync badges, contextual **Continue Next Step** CTA, and **Smart Re-test** in the 10-step Quick Test Wizard to skip checks that have already passed.
- **Anti-Fake Hardware Verification:** Cross-checks WMI (`NativeWmiClient`), Registry, raw **SMBIOS**, **EDID**, **CPUID**, and physical disk geometry to catch spoofed CPU names, swapped LCD panels, multi-partition fake-capacity SSDs, or altered OS strings—with device-aware rules for Microsoft Surface and Intel U/G7 Ultrabooks.

### Battery, Charger, Storage & Display Diagnostics
- **Battery Health, Abnormal Battery Guard &amp; Real Drain Test:** Reports factory vs. full-charge capacity, wear %, cycle count, 2-cell `7.4V` support, and controlled real-world drain rates. Unified abnormal battery detection flags **`0% on AC` or `< 6.0V`** across all modules (preventing misleading `99%` EEPROM health readings) with clear *"Not charging"* status.
- **Charger Assessment (`CallNtPowerInformation`):** Uses `CallNtPowerInformation(SystemBatteryState)` to measure AC adapter wattage stability, charging behavior under load, and accurately diagnose `0 W` AC-bypass battery-fault conditions.
- **Storage S.M.A.R.T. &amp; Unbuffered Speed Benchmarks:** Reads NVMe Log Page `0x02` (`IOCTL_STORAGE_QUERY_PROPERTY`), `MSFT_StorageReliabilityCounter`, and ATA WMI health/temperature in user mode (with `CIM_CHAR16` drive-letter mapping), plus sequential and random read/write benchmarks.
- **Fullscreen Display Check:** Dead-pixel solid colors, uniformity, gradient banding, backlight bleed, refresh rate, resolution, and EDID panel identification checks.

### Peripherals, Connectivity & System Performance
- **Keyboard &amp; Touchpad:** Full visual keyboard matrix test (including function keys **without needing `Fn` lock**), held-key cleanup, and multi-touch touchpad precision test.
- **Speakers, Microphone &amp; Webcam:** Left/right stereo sweep &amp; passive `PHÁT STEREO` indicator, coalesced live microphone level/loopback check, and webcam preview via Windows Media Foundation + Win32 VFW fallback (`x64`, `ARM64`, and WinPE).
- **USB Ports, Wi-Fi &amp; Bluetooth:** Real-time USB port insertion &amp; link-speed detection, nearby Wi-Fi diagnostics (up to **6 GHz**), Ethernet link status, and Bluetooth readiness.
- **CPU, RAM, Hybrid GPU Benchmarks &amp; System Health:** Multi-core CPU/RAM stress checks, DirectX/Compute GPU benchmarks (auto-selecting discrete GPUs on hybrid laptops), live thermals/fan RPM, **Driver Health** (`#0` false-positive filtered), **Startup Audit**, **Windows License** (native WMI + ACPI `MSDM` OEM probe, Windows 11 24H2+ compatible), system stability, and game compatibility insights.

### Live Tracking, Traffic-Light Reports, History Comparison & BYOK AI Advisor
- **22-Module Live Hub Tracking (`TestResultsStore`):** Real-time status pills (`Passed`, `Warning`, `Failed`, `Not Tested`) and completion counters across **Hardware Hub** and **Device Hub**, tracking `DriverHealth`, `StartupAudit`, `License`, `Physical`, `Charger`, and all 17 core diagnostic suites.
- **Report Traffic-Light Banner &amp; 1-Click Retest:** Top summary banner highlighting up to 3 critical findings, accurate partial-check verdicts (*All tested items passed*), Light-theme KPI borders, and direct **Retest** buttons on any `Failed` or `Warning` row.
- **Multi-Format &amp; True Black-and-White Exports:** Export **PDF**, **HTML**, **JSON**, or concise **Buyer Summary** sheets—supporting printer-friendly **True B&amp;W** styling (with bundled **Lato** fonts for WinPE) and **`MaskSensitiveData`** redaction for serial numbers, MAC addresses, and machine IDs.
- **Save to History &amp; Compare 2 Latest:** One-click **Save to History** directly from Report plus **Compare 2 Latest** side-by-side diffing with **Improved / Regressed / Changed / Unchanged** badges.
- **Optional BYOK AI Hardware Advisor:** Supports **Groq**, **Cloudflare Workers AI**, **OpenRouter**, **Google Gemini**, **OpenAI**, and local **Ollama** endpoints; API keys are encrypted locally with **Windows DPAPI**.

### Bilingual & Accessible UI
- **100% English &amp; Vietnamese Parity:** Instant language switching across **`2,951` XAML keys** and **`3,159` C# keys** validated in CI.
- **Accessible &amp; DPI-Aware Design:** WCAG AA Light and Dark themes, Per-Monitor V2 DPI scaling tested at `1280×720` and `1920×1020 @ 125% DPI`, `Ctrl+K` Command Palette, `Ctrl+H` Home shortcut, single-click maximized Close (`X`), and `0` duplicate UIA button names across 44 screens.

<details>
<summary>Technical details (for technicians &amp; developers)</summary>

- **Native COM WMI &amp; Anti-Fake Engine:** `NativeWmiClient` queries `wbemprox.dll` (`IWbemLocator` / `IWbemServices`) directly on MTA threads—no `System.Management` or `wminet_utils.dll` dependency—cross-checking Registry, raw **SMBIOS**, **EDID**, and **CPUID** leaves with Ultrabook/Surface guards.
- **User-Mode Storage S.M.A.R.T.:** Reads NVMe Log Page `0x02` via `IOCTL_STORAGE_QUERY_PROPERTY`, `MSFT_StorageReliabilityCounter`, and ATA attributes alongside `CIM_CHAR16` `MSFT_Partition.DriveLetter` mapping.
- **WinPE &amp; Portable Runtime:** Detects `HKLM\SYSTEM\CurrentControlSet\Control\MiniNT` (`WinPeEnvironment`), sets `RenderMode.SoftwareOnly`, registers `SegoeMdl2Fallback`, resolves `Data/` / `Reports/` / `logs/` via `AppDataPathResolver`, excludes `X:\`, and uses `VfwCameraSession` when Media Foundation is unavailable.
- **Security &amp; Privacy Architecture:** `HardwareSensorPolicy.LegacyKernelSensorsEnabled =&gt; false` prevents loading `WinRing0`; BYOK AI keys use Windows DPAPI; `MaskSensitiveData` redacts serials/MACs in exports; `WinPE-Portable.pubxml` supports single-file compressed WinPE builds.

</details>

---

## Screenshots

<p align="center">
  <img src="docs/screenshots/dashboard-dark.png" alt="LaptopTester v5.0.0 Intent-First Home Dashboard (Dark Theme)" width="900" />
</p>

| Light Theme &amp; System Overview | Guided Inspection Workflows (2&times;2 Grid) |
| :---: | :---: |
| <img src="docs/screenshots/dashboard-light.png" alt="Home Dashboard (Light Theme)" width="440" /> | <img src="docs/screenshots/workflows.png" alt="Guided Inspection Workflows (2x2 Responsive Grid)" width="440" /> |
| **Hardware Diagnostics Hub (Live Badges)** | **Peripherals &amp; Connectivity Hub** |
| <img src="docs/screenshots/hardware-hub.png" alt="Hardware Diagnostics Hub with Live Badges" width="440" /> | <img src="docs/screenshots/device-hub.png" alt="Peripherals &amp; Connectivity Hub" width="440" /> |
| **Active Guided Workflow (Auto-Sync &amp; Progress)** | **Side-by-Side Comparison (Diff Badges)** |
| <img src="docs/screenshots/active-workflow.png" alt="Active Guided Workflow with Auto-Sync and Progress" width="440" /> | <img src="docs/screenshots/compare.png" alt="Side-by-Side Comparison with Diff Classification" width="440" /> |
| **Test Report (Traffic-Light Banner &amp; Retest)** | **Command Palette (`Ctrl+K`)** |
| <img src="docs/screenshots/report.png" alt="Test Report with Traffic-Light Banner and 1-Click Retest" width="440" /> | <img src="docs/screenshots/command-palette.png" alt="Quick Command Palette (Ctrl+K)" width="440" /> |

> **WinPE Screenshots:** See [Real WinPE Screenshots](#real-winpe-screenshots) above for `winpe-storage.png` and `winpe-shopcheckout.png` captured live inside Windows PE.

---

## Download, Verification and CLI Options

Download the latest portable builds from [GitHub Releases](https://github.com/anlvdt/LaptopTester/releases/latest) (`v5.0.0`):

| Architecture | Package | Size | Notes |
| :--- | :--- | :--- | :--- |
| **Windows 10/11 x64 &amp; WinPE** | `LaptopTester-v5.0.0-win-x64.zip` | `70.71 MiB` | Standard Intel &amp; AMD laptops + WinPE x64 |
| **Windows 10/11 ARM64** | `LaptopTester-v5.0.0-win-arm64.zip` | `65.20 MiB` | Snapdragon X &amp; ARM64 laptops |
| **Checksums** | `SHA256SUMS.txt` | — | SHA-256 hashes for all release archives &amp; binaries |
| **Malware Scan** | `MALWARE_SCAN_REPORT.txt` | — | ClamAV scan output (`0` infected files) published with every release |

### Verifying Your Download

Verify the archive SHA-256 hash against `SHA256SUMS.txt` in PowerShell before running:

```powershell
Get-FileHash .\LaptopTester-v5.0.0-win-x64.zip -Algorithm SHA256
```

### Windows SmartScreen & Built-in Auto-Updater

- **Unsigned Release Notice:** LaptopTester's code signing policy is prepared for the **SignPath Foundation** free open-source signing program (see [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md)); until Authenticode signing is active, releases ship unsigned with verifiable `SHA256SUMS.txt` checksums and ClamAV scan reports, so Windows SmartScreen may display an *"Unknown publisher"* prompt on first launch. **LaptopTester never asks users to disable Microsoft Defender.**
- **Fail-Closed Auto-Updater:** Built-in update checks query the GitHub Releases API, verify the downloaded payload's SHA-256 checksum against `SHA256SUMS.txt`, and validate the Windows PE (`MZ`) header before applying any update.

### Command-Line Options

| Flag | Purpose |
| :--- | :--- |
| `--winpe-selftest` | Runs the automated 34-check ViewModel-driven self-test suite, captures 32 screenshots, exports 6 report formats, and exits with summary codes. |
| `--selftest-out=<dir>` | Sets the output directory for `--winpe-selftest` reports, exports, and screenshots (also accepts `--selftest-out <dir>`). |
| `--force-start` / `/force` | Bypasses stale single-instance mutex locks when recovering from an interrupted restart or update. |

---

## Security, Privacy and Driver Policy

- **Safe User-Mode Diagnostics (No Kernel Drivers):** `HardwareSensorPolicy.LegacyKernelSensorsEnabled => false` ensures LaptopTester never loads `WinRing0` or similar drivers flagged by Windows Defender, Smart App Control, VBS/HVCI, or anti-cheat software.
- **Local-First Privacy Controls:** Diagnostics, history sessions, and exports stay local. Optional anonymous aggregate usage metrics (`EnableAnonymousUsageMetrics`) and user feedback run against Firebase Cloud Functions (see [firebase/README.md](firebase/README.md)) and never collect personal files, browsing history, or unmasked credentials.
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

# Run the full test suite (1,866 / 1,866 tests verified — two passes isolate WPF UI tests from non-UI tests)
dotnet test src/LaptopTesterPro.Tests/LaptopTesterPro.Tests.csproj -c Release --no-build --filter "FullyQualifiedName!~LaptopTesterPro.Tests.UI."
dotnet test src/LaptopTesterPro.Tests/LaptopTesterPro.Tests.csproj -c Release --no-build --filter "FullyQualifiedName~LaptopTesterPro.Tests.UI."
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
│   ├── LaptopTesterPro.UI/      # .NET 8 WPF UI, GuidedCheck, Simple/Pro shell, WinPeSelfTestRunner, EN/VI resources
│   └── LaptopTesterPro.Tests/   # 1,866 unit, integration, WinPE & UI automation tests
├── CHANGELOG.md             # Release history (through v5.0.0)
├── CODE_OF_CONDUCT.md       # Contributor Covenant Code of Conduct
├── CODE_SIGNING_POLICY.md   # SignPath Foundation & artifact security policy
├── CONTRIBUTING.md          # Contribution workflow & verification guide
├── LICENSE                  # GNU General Public License v3.0 (GPL-3.0-only)
└── VERSION                  # Current release version (5.0.0)
```

---

## Documentation and Community

- [Changelog](CHANGELOG.md) — Version history and detailed `v5.0.0` improvements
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
