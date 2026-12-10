<div align="center">
  <img src="src/LaptopTesterPro.UI/Assets/app-icon-512.png" alt="LaptopTester Logo" width="96" />
  <h1>LaptopTester</h1>
  <p><strong>Comprehensive, Portable Windows Laptop Diagnostics &amp; Pre-Purchase Hardware Verification</strong></p>

  <p>
    <a href="https://github.com/anlvdt/LaptopTester/releases/latest">
      <img src="https://img.shields.io/badge/release-v5.0.0-2563eb?style=flat-square" alt="Release v5.0.0" />
    </a>
    <a href="LICENSE">
      <img src="https://img.shields.io/badge/license-GPL--3.0--only-16a34a?style=flat-square" alt="License: GPL-3.0-only" />
    </a>
    <img src="https://img.shields.io/badge/platform-Windows%2010%20%7C%2011%20(x64%20%2F%20ARM64)-0ea5e9?style=flat-square" alt="Platform: Windows 10/11 x64 & ARM64" />
    <img src="https://img.shields.io/badge/.NET-8.0%20WPF-512bd4?style=flat-square" alt=".NET 8.0 WPF" />
    <a href="https://github.com/anlvdt/LaptopTester/actions/workflows/build-wpf.yml">
      <img src="https://github.com/anlvdt/LaptopTester/actions/workflows/build-wpf.yml/badge.svg" alt="Build & Test CI" />
    </a>
  </p>
</div>

---

**Buying a used, open-box, or new laptop?** **LaptopTester** helps you inspect the entire machine in just a few minutes—so you know what you are really buying before you pay. Verify the real CPU, RAM, and SSD specs (and catch fake or altered listings), check battery wear and SSD health, test the screen, keyboard, touchpad, speakers, microphone, webcam, and Wi-Fi, then save a clean PDF or HTML report. It is **100% free, open-source, portable (no installation)**, and has zero ads, paywalls, or license keys.

---

## Quick Start (3 Steps)

1. **Download & Extract:** Grab the latest portable `.zip` from [GitHub Releases](https://github.com/anlvdt/LaptopTester/releases/latest) and extract the `.exe` anywhere (Desktop, Downloads, or a USB drive).
2. **Run as Administrator *(Recommended)*:** Right-click the `.exe` &rarr; **Run as administrator** so Windows allows full battery wear, SSD health, and fake-spec cross-checks *(also works in standard user mode for everyday checks)*.
3. **Start Testing:** Pick **Buy / Sell Used Laptop** on the **Intent-First Dashboard** for the all-new **Unified Guided Check** (auto scan + optional 6 peripheral checks + Traffic-Light Verdict), switch between **Simple (4-tab)** and **Pro (22-tool)** modes anytime on the top bar, and export a clean PDF or HTML report.

---

## Quick Demo: Buyer Checkout &amp; Anti-Fake Check

<p align="center">
  <img src="docs/screenshots/demo-buyer-checkout.gif" alt="LaptopTester Buyer Checkout & Anti-Fake Demo Walkthrough" width="900" />
</p>

- **1-Click Overall Verdict:** **Shop / Buyer Checkout** automatically scans hardware, drivers, startup health, battery wear, and SSD health into one clear score (`0–100`) and highlights potential risks before you export a clean buyer sheet.
- **Anti-Fake Cross-Check:** Compares what Windows reports against the underlying hardware signals so tampered CPU names, inflated storage/RAM, or mismatched display panels stand out immediately.
- **Shareable Clean Report:** Export color or black-and-white **PDF / HTML** reports with sensitive serial numbers masked by default.

---

## Table of Contents

- [Quick Start (3 Steps)](#quick-start-3-steps)
- [Quick Demo: Buyer Checkout &amp; Anti-Fake Check](#quick-demo-buyer-checkout--anti-fake-check)
- [Overview &amp; Philosophy](#overview--philosophy)
- [Screenshots](#screenshots)
- [Download &amp; Verification](#download--verification)
- [Key Features](#key-features)
- [Security, Privacy &amp; Driver Policy](#security-privacy--driver-policy)
- [Build, Test &amp; Publish from Source](#build-test--publish-from-source)
- [Project Structure](#project-structure)
- [Documentation &amp; Community](#documentation--community)
- [Credits &amp; Acknowledgements](#credits--acknowledgements)
- [License](#license)

---

## Overview & Philosophy

LaptopTester combines guided buyer checklists, interactive screen/keyboard/audio/camera tests, performance benchmarks, anti-tampering checks, and printable reports into a single portable `.exe`.

- **100% Unlocked &amp; Free Forever:** Licensed under **GNU GPL v3.0** (`GPL-3.0-only`). Every diagnostic tool, benchmark, and export format is unlocked out of the box with no tiers or unlock codes.
- **Zero-Install &amp; USB / Recovery Ready:** Runs as a single portable executable (~72 MB) for Windows 10 and Windows 11 (`x64` and `ARM64`), and also boots cleanly inside **Windows PE (WinPE)** rescue USB environments without installing anything onto the tested laptop.
- **Safe Without Risky Kernel Drivers:** Uses standard Windows diagnostic interfaces only—never installs third-party kernel drivers, keeping Windows Security and corporate policies happy.
- **Offline-First:** Every hardware check and report export works 100% offline. Optional online tools (update checker and Bring-Your-Own-Key AI advisor) never get in the way.

---

## Screenshots

<p align="center">
  <img src="docs/screenshots/dashboard-dark.png" alt="LaptopTester v5.0.0 Home Dashboard (Dark Theme)" width="900" />
</p>

| Light Theme &amp; System Overview | Guided Inspection Workflows (2&times;2 Grid) |
| :---: | :---: |
| <img src="docs/screenshots/dashboard-light.png" alt="Home Dashboard (Light Theme)" width="440" /> | <img src="docs/screenshots/workflows.png" alt="Guided Inspection Workflows (2x2 Responsive Grid)" width="440" /> |
| **Hardware Diagnostics Hub (Live Tracking Badges)** | **Peripherals &amp; Connectivity Hub** |
| <img src="docs/screenshots/hardware-hub.png" alt="Hardware Diagnostics Hub with Live Badges" width="440" /> | <img src="docs/screenshots/device-hub.png" alt="Peripherals &amp; Connectivity Hub" width="440" /> |
| **Active Guided Workflow (Auto-Sync &amp; Progress)** | **Side-by-Side Comparison (Diff Badges)** |
| <img src="docs/screenshots/active-workflow.png" alt="Active Guided Workflow with Auto-Sync and Progress" width="440" /> | <img src="docs/screenshots/compare.png" alt="Side-by-Side Comparison with Diff Classification" width="440" /> |
| **Test Report &amp; Export Summary** | **Command Palette (`Ctrl+K`)** |
| <img src="docs/screenshots/report.png" alt="Test Report &amp; Export Summary" width="440" /> | <img src="docs/screenshots/command-palette.png" alt="Quick Command Palette (Ctrl+K)" width="440" /> |
| **Storage S.M.A.R.T. &amp; SSD Speed Test** | **Unified Guided Check (Traffic-Light Verdict)** |
| <img src="docs/screenshots/winpe-storage.png" alt="LaptopTester v5.0.0 S.M.A.R.T. and SSD Speed Test" width="440" /> | <img src="docs/screenshots/winpe-shopcheckout.png" alt="LaptopTester v5.0.0 Unified Guided Check Verdict" width="440" /> |

---

## Download & Verification

Download the latest portable builds from [GitHub Releases](https://github.com/anlvdt/LaptopTester/releases/latest) (`v5.0.0`):

| Architecture | Package | Notes |
| :--- | :--- | :--- |
| **Windows 10/11 x64** | `LaptopTester-v5.0.0-win-x64.zip` | Standard Intel &amp; AMD laptops |
| **Windows 10/11 ARM64** | `LaptopTester-v5.0.0-win-arm64.zip` | Snapdragon X &amp; ARM64 laptops |
| **Checksums** | `SHA256SUMS.txt` | SHA-256 hashes for all release archives &amp; binaries |
| **Malware Scan** | `MALWARE_SCAN_REPORT.txt` | ClamAV scan output published with every release |

### Verifying Your Download

Before running the downloaded archive, verify its SHA-256 hash against `SHA256SUMS.txt` in PowerShell:

```powershell
Get-FileHash .\LaptopTester-v5.0.0-win-x64.zip -Algorithm SHA256
```

### Windows SmartScreen & Built-in Auto-Updater

- **Unsigned Release Notice:** LaptopTester's code signing policy is prepared for the **SignPath Foundation** free open-source signing program (see [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md)); until Authenticode signing is active, releases ship unsigned with verifiable `SHA256SUMS.txt` checksums and ClamAV scan reports, so Windows SmartScreen may display an *"Unknown publisher"* prompt on first launch. **LaptopTester never asks users to disable Microsoft Defender.**
- **Fail-Closed Auto-Updater:** Built-in update checks query the GitHub Releases API, verify the downloaded payload's SHA-256 checksum against `SHA256SUMS.txt`, and validate the Windows PE (`MZ`) header before applying any update.

---

## Key Features

### Easy Guided Checks, Workflow Sync &amp; Fake-Spec Protection
- **Simple / Pro Mode &amp; Unified Guided Check (`v5.0.0`):** Defaults to a clean 4-tab **Simple** experience for everyday buyers on Windows (or full **Pro** 22-tool layout on WinPE), with 1-click shell toggle and a unified step-by-step **Guided Check** combining automatic diagnostics, optional peripheral tests, a Traffic-Light Verdict (`Green` / `Yellow` / `Red`), and 1-click report export.
- **Shop &amp; Buyer Checkout:** One-click pre-sale and used-laptop inspection producing an easy `0–100` score, top risk alerts, auto-synced module results, quick peripheral/full-report shortcuts, and a clean customer report.
- **Guided Workflows &amp; Smart Re-test:** Responsive 2&times;2 workflow launcher with live progress bar, auto-synced completion badges, a contextual **Continue Next Step** button, and a **Smart Re-test** mode in Quick Test that skips checks that have already passed.
- **Anti-Fake Hardware Check:** Verifies whether the advertised CPU, RAM, disk size, and screen match the real underlying hardware—helping spot tampered listings right away.

### Battery, Storage &amp; Screen Health
- **Battery Health &amp; Real Drain Test:** Shows factory capacity vs. current remaining capacity, wear %, charge cycles, and optional real-world battery drain rate under load.
- **Charger Check:** Checks AC adapter wattage and whether the battery charges smoothly without dropping power.
- **SSD Health &amp; Speed Test:** Displays drive wear/health %, power-on hours, temperature, and measures real sequential and random read/write speeds.
- **Fullscreen Screen Check:** Fullscreen color sheets and test patterns to spot dead pixels, color tinting, uneven backlighting, or banding, alongside resolution and refresh rate details.

### Keyboard, Audio, Camera, Ports &amp; Speed
- **Keyboard &amp; Touchpad:** Full visual keyboard matrix check (including function keys **without needing `Fn` lock**) and multi-touch touchpad / gesture test.
- **Speakers, Microphone &amp; Webcam:** Left/right stereo sound test, live microphone recording &amp; level meter, and instant webcam preview/obstruction check.
- **USB Ports, Wi-Fi &amp; Bluetooth:** Detects plugged-in USB devices &amp; port speeds, nearby Wi-Fi networks (up to 6 GHz), Ethernet link status, and Bluetooth readiness.
- **CPU, RAM, GPU Benchmarks &amp; System Health:** Quick real-world speed tests, live temperature monitoring, Windows license status check, faulty driver scan, startup program check, and game compatibility estimates.

### Live Tracking, Reports, History Comparison &amp; Optional AI Advisor
- **Live Hub &amp; Store Tracking:** Real-time status badges and completion counters across Hardware &amp; Device hubs (`Driver Health`, `Startup Audit`, `Windows License`, `Physical Inspection`, `Charger &amp; Adapter`, plus all 17 core diagnostic suites).
- **PDF, HTML &amp; JSON Reports:** Export colorful or printer-friendly black-and-white reports, plus concise **Buyer Summary** sheets—with an option to save directly to **History** and hide serial numbers and MAC addresses before sharing.
- **Save &amp; Compare Laptops:** Save test sessions locally, launch 1-click **Compare 2 Latest**, and view clear **Improved / Regressed / Changed** diff badges across sessions or machines.
- **Optional AI Hardware Advisor (BYOK):** Plug in your own key (Groq, Gemini, OpenAI, OpenRouter, Cloudflare AI, or local Ollama) for plain-English buying/repair recommendations.

### Bilingual &amp; Accessible UI
- **English &amp; Vietnamese:** Switch languages instantly anywhere in the app.
- **Light &amp; Dark Themes + Responsive Layout:** Fits comfortably on compact `1280×720` laptop displays as well as full desktop monitors, with quick `Ctrl+K` Command Search and `Ctrl+H` Home shortcuts.

<details>
<summary>Technical details (for technicians &amp; developers)</summary>

- **Hardware &amp; Anti-Fake Telemetry:** Cross-checks WMI (via native COM `wbemprox.dll` interop with registry/Win32 fallbacks—no `wminet_utils.dll` / .NET Framework dependency), Windows Registry, raw **SMBIOS** firmware tables, **EDID** panel descriptors, and **CPUID** leaves, with device-aware rules for Surface and Ultrabook designs.
- **Storage S.M.A.R.T. Engine:** Reads NVMe Log Page `0x02` (`IOCTL_STORAGE_QUERY_PROPERTY`), `MSFT_StorageReliabilityCounter`, and ATA WMI health/temperature attributes in user mode, alongside `MSFT_Partition` (`CIM_CHAR16`) disk mapping.
- **WinPE &amp; Legacy Media Readiness:** Automatically engages `SoftwareOnly` WPF rendering, bundled Unicode symbol font fallback, portable `Data/` &amp; `Reports/` directories, `X:\` RAM-disk exclusion, PCI ID GPU naming fallback, **VFW (`avicap32.dll` / `msvfw32.dll`)** webcam fallback alongside **Windows Media Foundation**, and bundled **Lato** PDF fonts.
- **Security &amp; Privacy Architecture:** `HardwareSensorPolicy.LegacyKernelSensorsEnabled =&gt; false` prevents loading risky kernel drivers (`WinRing0`) under VBS/HVCI or Smart App Control; optional AI keys are encrypted locally using **Windows DPAPI**; `MaskSensitiveData` redacts serial numbers and MAC addresses in shared exports; localization covers **2,951 XAML keys** and **3,159 C# keys** with CI parity checks.

</details>

---

## Security, Privacy & Driver Policy

- **Safe User-Mode Diagnostics (No Kernel Drivers):** LaptopTester intentionally avoids loading kernel-level drivers such as `WinRing0`, ensuring compatibility with Windows Security, Smart App Control, VBS/HVCI, and anti-cheat software.
- **Local-First Privacy Controls:** All diagnostics and exports stay on your machine. Optional anonymous aggregate usage metrics (`EnableAnonymousUsageMetrics`) and user feedback run against Firebase Cloud Functions (see [firebase/README.md](firebase/README.md)) and never collect personal files, browsing history, or unmasked credentials.
- **Code Signing Transparency:** Build-to-release integrity controls, checksums, malware scan reports, and third-party dependency licenses are documented in [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md).

---

## Build, Test & Publish from Source

### Prerequisites

- **Windows 10 / 11** with [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (required to run the WPF desktop UI and Windows-only tests)
- **macOS / Linux:** .NET 8.0 SDK supports cross-building with `-p:EnableWindowsTargeting=true` and running localization checks via `python3` / PowerShell (`pwsh`)
- **Python 3.12+** (optional, for XAML localization & string-length checks)
- **Node.js 20+ / 22+** (optional, for Firebase Cloud Functions tests)

### Restore, Build & Test (Windows)

```powershell
# Restore NuGet packages
dotnet restore src/LaptopTesterPro.sln

# Build in Release mode
dotnet build src/LaptopTesterPro.sln -c Release --no-restore

# Run the full test suite (1,847 tests verified — two passes to isolate WPF UI tests from headless tests)
dotnet test src/LaptopTesterPro.Tests/LaptopTesterPro.Tests.csproj -c Release --no-build --filter "FullyQualifiedName!~LaptopTesterPro.Tests.UI."
dotnet test src/LaptopTesterPro.Tests/LaptopTesterPro.Tests.csproj -c Release --no-build --filter "FullyQualifiedName~LaptopTesterPro.Tests.UI."
```

### Publish a Portable Single-File Executable

```powershell
# Windows x64
dotnet publish src/LaptopTesterPro.UI/LaptopTesterPro.UI.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish/win-x64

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
├── docs/screenshots/        # Native Windows application screenshots for README
├── firebase/                # Optional Firebase Cloud Functions & default-deny security rules
├── scripts/                 # Developer helpers, screenshot capture & localization checks
├── src/
│   ├── LaptopTesterPro.sln
│   ├── LaptopTesterPro.Core/    # Diagnostics, hardware sensors, benchmarks, AI advisor, exports
│   ├── LaptopTesterPro.UI/      # .NET 8 WPF UI, Views, ViewModels, Themes, EN/VI Resources
│   └── LaptopTesterPro.Tests/   # Unit, integration & UI automation test suites
├── CHANGELOG.md             # Release history (through v5.0.0)
├── CODE_OF_CONDUCT.md       # Contributor Covenant Code of Conduct
├── CODE_SIGNING_POLICY.md   # SignPath Foundation & artifact security policy
├── CONTRIBUTING.md          # Contribution workflow & verification guide
├── LICENSE                  # GNU General Public License v3.0 (GPL-3.0-only)
└── VERSION                  # Current release version (5.0.0)
```

---

## Documentation & Community

- [Changelog](CHANGELOG.md) — Version history and detailed `v5.0.0` improvements
- [Contributing Guide](CONTRIBUTING.md) — Setup, coding guidelines, localization checks, and PR checklist
- [Code Signing Policy](CODE_SIGNING_POLICY.md) — Release integrity, SignPath policy, privacy boundaries, and dependency licenses
- [Code of Conduct](CODE_OF_CONDUCT.md) — Community standards and reporting guidelines
- [Firebase Backend Notes](firebase/README.md) — Optional `recordUsage` and `submitFeedback` Cloud Functions overview
- [CI Workflows](.github/workflows/build-wpf.yml) — Automated build, unit tests, UI automation, ClamAV malware scanning ([release.yml](.github/workflows/release.yml), [scan-existing-release.yml](.github/workflows/scan-existing-release.yml))

---

## Credits & Acknowledgements

LaptopTester is created & maintained by **Lê Ẩn (`anlvdt`)** ([GitHub](https://github.com/anlvdt/LaptopTester) · [Facebook](https://fb.com/anlvdt)) and builds upon outstanding open-source projects:

- **Hardware & System Libraries:** [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor), [Vortice.DXGI](https://github.com/amerkoleci/Vortice.Windows), [ComputeSharp](https://github.com/Sergio0694/ComputeSharp), [NAudio](https://github.com/naudio/NAudio)
- **UI, MVVM & Reporting:** [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet), [QuestPDF](https://github.com/QuestPDF/QuestPDF), [QRCoder](https://github.com/codebude/QRCoder), [Serilog](https://github.com/serilog/serilog)
- **Inspiration:** [laptop_battery_test](https://github.com/duyluandethuong/laptop_battery_test) by Duy Luan

---

## License

Copyright &copy; 2025-2026 **Le Van An** and **LaptopTester Contributors** (<https://github.com/anlvdt/LaptopTester>).

This program is free software: you can redistribute it and/or modify it under the terms of the **GNU General Public License as published by the Free Software Foundation, either version 3 of the License, or (at your option) any later version**.

See [LICENSE](LICENSE) for the full license text.
