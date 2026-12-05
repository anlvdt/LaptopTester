# Code Signing Policy / Chính Sách Ký Số

## 1. Purpose & Signing Provider
Free code signing for official Windows releases of **LaptopTester** (`https://github.com/anlvdt/LaptopTester`) is prepared for **SignPath.io**, using a free open-source certificate provided by the **SignPath Foundation** (`https://signpath.org/`).

> **Current Status:** Pending SignPath Foundation application & onboarding. Until SignPath signing is integrated into `.github/workflows/release.yml`, official releases continue to be published unsigned with mandatory `SHA256SUMS.txt` and `MALWARE_SCAN_REPORT.txt` verification evidence.

## 2. Scope of Signed Artifacts
Only official LaptopTester Windows desktop executables (`LaptopTester-v*.exe` for `win-x64` and `win-arm64`) compiled directly from tagged source commits in `https://github.com/anlvdt/LaptopTester` by the automated public GitHub Actions workflow [`.github/workflows/release.yml`](.github/workflows/release.yml) are eligible for signing.

- No third-party binaries, custom local builds, or unrelated software are submitted for signing.
- Every release package is scanned before publication via `scripts/scan-release-malware.ps1`, producing `MALWARE_SCAN_REPORT.txt` and `SHA256SUMS.txt`.

## 3. Team Roles & Security Controls
- **Authors, Reviewers, and Approvers:** Repository owner and maintainer (`@anlvdt`).
- **Multi-Factor Authentication (MFA):** Enforced on GitHub and SignPath accounts with access to code repositories, release workflows, and signing policies.
- **Public Build Provenance:** All signed release artifacts are built exclusively inside clean GitHub-hosted `windows-latest` runners directly from public source code.

## 4. Open-Source License Compliance
LaptopTester is licensed under the OSI-approved **[GNU General Public License v3.0 (`GPL-3.0`)](LICENSE)**.

- **100% Open Source & Unlocked:** Zero commercial dual-licensing, zero proprietary maintainer code, zero advertisements, zero affiliate links, zero license keys/paywalls, and zero malware or potentially unwanted programs (PUPs).
- **Third-Party Libraries:** Uses standard open-source dependencies including `LibreHardwareMonitorLib` (MPL-2.0), `ModernWpfUI` (MIT), `CommunityToolkit.Mvvm` (MIT), `ComputeSharp` (MIT), `NAudio` (MIT), `OpenCvSharp4` (Apache-2.0), `QRCoder` (MIT), `Serilog` (Apache-2.0), `Vortice.DXGI` (MIT), and `QuestPDF` (`LicenseType.Community` for open-source/FOSS projects).

## 5. Privacy Policy
This program does not collect personal user information or transmit hardware serial numbers or test results to external servers by default:
- All hardware diagnostics, benchmark runs, and report exports (`PDF`/`HTML`) run locally offline on the user's machine.
- An optional, opt-out anonymous aggregate usage counter (`EnableAnonymousUsageMetrics` in Settings) transmits only SHA-256 hashed installation/machine identifiers and the application version (`recordUsage`), with no personal data or hardware specs.
- Optional in-app feedback submission (`submitFeedback`) and bring-your-own-key (BYOK) AI Advisor requests transmit data only when explicitly initiated by the user.

---
**Repository:** https://github.com/anlvdt/LaptopTester  
**License:** [GNU GPL v3.0 (`LICENSE`)](LICENSE)  
**Maintainer:** `@anlvdt`
