# LaptopTester v4.0.2 — WinPE Reliability, Storage S.M.A.R.T. & Polish Release

**Release Date:** 2026-12-09  
**Version:** 4.0.2  
**Author:** Lê Ẩn (`anlvdt`)  
**License:** GNU GPL v3.0 (`GPL-3.0-only`)

---

## Highlights (v4.0.1 + v4.0.2)

### WinPE Native WMI & Media Compatibility
- **Native COM WMI Engine (`NativeWmiClient`):** Replaced `System.Management` (`wminet_utils.dll` dependency absent on WinPE) across all Core & UI services with direct COM `wbemprox.dll` (`IWbemLocator`/`IWbemServices`) interop plus Win32/Registry fallbacks (`BIOS`, `CPU`, `EnumDisplaySettings`, `GetSystemPowerStatus`), enabling full CPU, RAM, GPU, Display, Battery, Storage, USB, Wi-Fi, Temp, Anti-Fake, and Windows License checks inside **NHV BOOT** and **Anhdv Boot**.
- **WinPE Webcam Capture Fallback (`VfwCameraSession`):** Added pure Win32 Video for Windows (`avicap32.dll` + `msvfw32.dll`) live capture with `YUY2`/`UYVY`/`NV12`/`I420`/`RGB24`/`BGRA32`/`MJPG` decoding when Media Foundation is absent in WinPE, plus `IsLikelyCameraPnpDevice` filtering to eliminate audio-endpoint false positives.

### Accuracy & UI/UX Fixes
- **Storage S.M.A.R.T. `CIM_CHAR16` Fix:** Fixed `NativeWmiClient` `CIM_CHAR16` (`103`) normalization and `SmartDataService.TryExtractDriveLetter` so `MSFT_Partition.DriveLetter` maps `C:` accurately—restoring SSD health %, temperature, serial, firmware, and power-on hours on Windows and WinPE.
- **Single-Click Close (`X`) Fix:** Fixed maximized `WindowChrome` resize border hit-testing (`ResizeBorderThickness=0` when maximized, `IsHitTestVisibleInChrome="True"`, `Focusable="False"`, maximized overscan compensation, and `ShutdownMode="OnMainWindowClose"`).
- **Localized `CompareView` Rows:** Fixed `CompareViewModel` displaying raw `testName.*` keys in side-by-side comparisons.
- **Automated WinPE Self-Test & Beginner-Friendly `README.md`:** Added ViewModel-driven `--winpe-selftest` runner (`33` checks, `32` screenshots, `6` export formats) + `scripts/Run-WinPE-SelfTest.cmd`, and refreshed `README.md` with a 3-step Quick Start, 7-step `demo-buyer-checkout.gif`, and real WinPE screenshots.

---

## Official Channels
- **GitHub:** https://github.com/anlvdt/LaptopTester
- **Releases:** https://github.com/anlvdt/LaptopTester/releases
- **Facebook:** https://fb.com/anlvdt
