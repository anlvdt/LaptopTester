<div align="center">
  <img src="src/LaptopTesterPro.UI/Assets/app-icon-512.png" alt="LaptopTester Logo" width="96" />
  <h1>LaptopTester</h1>
  <p><strong>Comprehensive, Portable Windows Laptop Diagnostics &amp; Pre-Purchase Hardware Verification</strong></p>

  <p>
    <a href="https://github.com/anlvdt/LaptopTester/releases/latest">
      <img src="https://img.shields.io/badge/release-v4.0.0-2563eb?style=flat-square" alt="Release v4.0.0" />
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

**LaptopTester** is a free, open-source, portable Windows hardware inspection and diagnostics suite built for laptop buyers, technicians, refurbishers, and repair shops. Run it directly from a USB drive or local folder with zero installation—every check is unlocked out of the box with no ads, affiliate links, paywalls, license keys, watermarks, or telemetry walls.

## Table of Contents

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

Buying a new, open-box, or pre-owned laptop requires verifying dozens of hardware components and firmware signals in minutes. LaptopTester consolidates guided buyer checkout workflows, interactive input/display/audio checks, safe stress tests, anti-tampering cross-checks, and shareable audit reports into a single self-contained `.exe`.

- **100% Unlocked & Free Forever:** Licensed under **GNU GPL v3.0** (`GPL-3.0-only`). Every module, benchmark, and export format is available to everyone without tiers or unlock codes.
- **Zero-Install Portable Binary & WinPE Ready:** Ships as a lightweight self-contained single-file executable (~72 MB, ~40% smaller in v4.0.0) for `win-x64` and `win-arm64` on Windows 10, Windows 11, and **Windows PE (WinPE)**—automatically using portable `Data/` & `Reports/` fallback, `SoftwareOnly` WPF rendering, `X:\` RAM disk exclusion, and PCI ID GPU fallback.
- **No Kernel Drivers / Safe User-Mode Diagnostics:** Operates safely under Windows Smart App Control, VBS/HVCI, and Windows Defender without installing vulnerable kernel drivers such as WinRing0.
- **Offline-First:** All diagnostics, hardware verification, and report exports run completely offline. Optional online features (GitHub Releases update checks, opt-in anonymous metrics, and BYOK AI analysis) never block core testing.

---

## Screenshots

<p align="center">
  <img src="docs/screenshots/dashboard-dark.png" alt="LaptopTester v4.0.0 Home Dashboard (Dark Theme)" width="900" />
</p>

| Light Theme &amp; System Overview | Guided Inspection Workflows |
| :---: | :---: |
| <img src="docs/screenshots/dashboard-light.png" alt="Home Dashboard (Light Theme)" width="440" /> | <img src="docs/screenshots/workflows.png" alt="Guided Inspection Workflows" width="440" /> |
| **Hardware Diagnostics Hub** | **Peripherals &amp; Connectivity Hub** |
| <img src="docs/screenshots/hardware-hub.png" alt="Hardware Diagnostics Hub" width="440" /> | <img src="docs/screenshots/device-hub.png" alt="Peripherals &amp; Connectivity Hub" width="440" /> |
| **Test Report &amp; Export Summary** | **Command Palette (`Ctrl+K`)** |
| <img src="docs/screenshots/report.png" alt="Test Report &amp; Export Summary" width="440" /> | <img src="docs/screenshots/command-palette.png" alt="Quick Command Palette (Ctrl+K)" width="440" /> |

---

## Download & Verification

Download the latest portable builds from [GitHub Releases](https://github.com/anlvdt/LaptopTester/releases/latest) (`v4.0.0`):

| Architecture | Package | Notes |
| :--- | :--- | :--- |
| **Windows 10/11 x64** | `LaptopTester-v4.0.0-win-x64.zip` | Standard Intel &amp; AMD laptops |
| **Windows 10/11 ARM64** | `LaptopTester-v4.0.0-win-arm64.zip` | Snapdragon X &amp; ARM64 laptops |
| **Checksums** | `SHA256SUMS.txt` | SHA-256 hashes for all release archives &amp; binaries |
| **Malware Scan** | `MALWARE_SCAN_REPORT.txt` | ClamAV scan output published with every release |

### Verifying Your Download

Before running the downloaded archive, verify its SHA-256 hash against `SHA256SUMS.txt` in PowerShell:

```powershell
Get-FileHash .\LaptopTester-v4.0.0-win-x64.zip -Algorithm SHA256
```

### Windows SmartScreen & Built-in Auto-Updater

- **Unsigned Release Notice:** LaptopTester's code signing policy is prepared for the **SignPath Foundation** free open-source signing program (see [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md)); until Authenticode signing is active, releases ship unsigned with verifiable `SHA256SUMS.txt` checksums and ClamAV scan reports, so Windows SmartScreen may display an *"Unknown publisher"* prompt on first launch. **LaptopTester never asks users to disable Microsoft Defender.**
- **Fail-Closed Auto-Updater:** Built-in update checks query the GitHub Releases API, verify the downloaded payload's SHA-256 checksum against `SHA256SUMS.txt`, and validate the Windows PE (`MZ`) header before applying any update.

---

## Key Features

### Guided Workflows & Hardware Anti-Tampering
- **10-Step Quick Test Wizard:** Step-by-step guided inspection flow covering system identity, battery, storage, display, keyboard, touchpad, audio, camera, connectivity, and final verdict.
- **Shop & Buyer Checkout Modes:** Streamlined inspection checklists tailored for retail pickups and used-laptop handoffs.
- **Anti-Fake Hardware Verification:** Cross-checks WMI, Registry, SMBIOS, EDID, CPUID, and physical disk capacity to detect spoofed specs, mismatched panels, tampered storage capacities, or altered OS strings—with device-aware rules for Surface and Ultrabook hardware.

### Power, Storage & Display Diagnostics
- **Battery Health & Real Drain Stress Test:** Tracks design vs. full-charge capacity, wear percentage, cycle count, charge/discharge wattage, and controlled real-world drain rates.
- **Charger Assessment:** Validates AC adapter wattage stability, charging behavior under load, and battery charge curve health.
- **Storage S.M.A.R.T. & Speed Benchmarks:** Reads NVMe/SATA health via user-mode `IOCTL_STORAGE_QUERY_PROPERTY` and `MSFT_StorageReliabilityCounter` plus sequential/random read-write benchmarks.
- **Fullscreen Display Test:** Dead-pixel, color uniformity, gradient banding, backlight bleed, refresh rate, resolution, and EDID panel identification checks.

### Peripherals, Connectivity & Performance
- **Input Testing:** Full keyboard matrix test (including layout detection and **no `Fn` lock required** for function keys) and multi-touch touchpad precision test.
- **Audio & Video:** Left/right stereo speaker sweep & channel check, live microphone input level/loopback verification, and native **Windows Media Foundation** webcam preview/resolution check (supporting both `win-x64` and `win-arm64` without OpenCV bloat).
- **Ports & Wireless:** Real-time USB port insertion/link-speed detection, Wi-Fi (including **6 GHz** band support), and Bluetooth adapter/pairing diagnostics.
- **CPU, GPU, RAM & Thermals:** Multi-core CPU/RAM memory checks, GPU compute/DirectX benchmarks, thermal monitoring, driver health, startup program audit, Windows activation check (native WMI, Windows 11 24H2+ compatible), system stability, and game compatibility insights.

### Reporting, History & AI Advisor
- **Multi-Format Reports & Print-Ready B&W:** Export comprehensive reports as **PDF**, **HTML**, **JSON**, or concise **Buyer Summary** sheets—featuring true Black & White (`B&W`) print styling (`ReportPalette` grayscale + `@media print`), bundled **Lato** fonts for WinPE, and optional **`MaskSensitiveData`** redaction for serial numbers, MAC addresses, and machine identifiers before sharing.
- **History & Side-by-Side Comparison:** Save test sessions locally to compare multiple candidate laptops or track hardware degradation over time.
- **BYOK AI Hardware Advisor:** Optional Bring-Your-Own-Key hardware verdict assistant supporting **Groq**, **Cloudflare Workers AI**, **OpenRouter**, **Google Gemini**, **OpenAI**, and local **Ollama** endpoints. API keys are encrypted locally using **Windows DPAPI**.

### Accessibility & Localization
- **Bilingual UI (English & Vietnamese):** Instant switching across **2,855 localized XAML string keys** (`3,024` C# resource keys) with automated localization completeness and length validation in CI.
- **Modern UI, Responsive & Accessibility:** WCAG AA Light and Dark themes, Per-Monitor V2 DPI scaling, compact-screen responsive adaptation (verified down to `1280×720` / `125%` DPI), standardized Windows UI Automation (`AutomationId`) coverage, and fast keyboard navigation (`Ctrl+K` Command Palette, `Ctrl+H` Home).

---

## Security, Privacy & Driver Policy

- **Safe User-Mode Sensors (`LegacyKernelSensorsEnabled => false`):** Kernel-level hardware polling is disabled (`HardwareSensorPolicy.LegacyKernelSensorsEnabled => false`) so LaptopTester never loads `WinRing0` or similar drivers flagged by Windows Security or anti-cheat engines. CPU clocks, NVMe S.M.A.R.T., temperatures, and device states are gathered using `PerformanceCounter`, `IOCTL_STORAGE_QUERY_PROPERTY`, `MSFT_StorageReliabilityCounter`, WMI, SMBIOS, EDID, and CPUID.
- **Local-First Telemetry Control:** Anonymous aggregate telemetry (`recordUsage`) and user feedback (`submitFeedback`) run against optional Firebase Cloud Functions (see [firebase/README.md](firebase/README.md)) and can be toggled cleanly via `EnableAnonymousUsageMetrics`. No personal files, browsing data, or unmasked credentials are collected.
- **Code Signing Transparency:** Full build-to-release integrity controls, maintainer boundaries, and third-party license disclosures are documented in [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md).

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

# Run the full test suite (1,801 tests verified — two passes for WPF UI Automation isolation)
dotnet test src/LaptopTesterPro.Tests/LaptopTesterPro.Tests.csproj -c Release --no-build --filter "FullyQualifiedName!~MainWindowAutomation"
dotnet test src/LaptopTesterPro.Tests/LaptopTesterPro.Tests.csproj -c Release --no-build --filter "FullyQualifiedName~MainWindowAutomation"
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
├── CHANGELOG.md             # Release history (through v4.0.0)
├── CODE_OF_CONDUCT.md       # Contributor Covenant Code of Conduct
├── CODE_SIGNING_POLICY.md   # SignPath Foundation & artifact security policy
├── CONTRIBUTING.md          # Contribution workflow & verification guide
├── LICENSE                  # GNU General Public License v3.0 (GPL-3.0-only)
└── VERSION                  # Current release version (4.0.0)
```

---

## Documentation & Community

- [Changelog](CHANGELOG.md) — Version history and detailed `v4.0.0` improvements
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
