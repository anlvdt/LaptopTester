# LaptopTester v4.1.0 — Clean UI, Smarter Tracking & Smoother Workflows

**Release Date:** 2026-12-09  
**Version:** 4.1.0  
**Author:** Lê Ẩn (`anlvdt`)  
**License:** GNU GPL v3.0 (`GPL-3.0-only`)

---

## Highlights

### Smarter Tracking
- **Expanded Live Results Store (`TestResultsStore`):** Added `ResultsChanged`, UTC timestamps (`TimestampUtc` / `LastUpdatedUtc`), and 5 additional canonical modules (`DriverHealth`, `StartupAudit`, `License`, `Physical`, `Charger`), with their ViewModels reporting structured live outcomes.
- **Live Hub Badges & Completion Counters:** `HardwareHub` and `DeviceHub` update live as tests run, showing per-tile status pills (`Passed`, `Warning`, `Failed`, `Not Tested`) and completion counts (`X/Y tested`), while removing duplicate tiles from `DeviceHub`.
- **Dynamic Report, History & Diff Comparison:** `ReportViewModel` preserves the empty `TotalTests == 17` baseline and dynamically includes newly tracked modules as they run, adds one-click **Save to History**, and pairs with **Compare 2 Latest** (`HistoryView`) plus **Improved / Regressed / Changed / Unchanged** diff badges (`CompareView`).

### Clean UI
- **Streamlined Home Dashboard:** Removed redundant CTAs and promotional clutter in favor of clear primary actions (**Shop Checkout**, **Quick Test**, **Full Hardware Scan**), a live test-progress summary card, and responsive `1280×720` / `800×600` layout geometry.
- **2×2 Responsive Workflow Grid:** Replaced tall stacked cards on `WorkflowSelectionView` with a responsive 2×2 `UniformGrid` so all four workflows fit cleanly on `1280×720` displays with zero vertical clipping.
- **Compact Window Chrome & Localization Parity:** Trimmed redundant status hints in `MainWindow` and achieved 100% EN/VI parity (`2,878` XAML keys, `3,051` C# keys).

### Smoother Workflows
- **Guided Navigation Progress & Auto-Sync:** Added a compact progress bar, step counter (`X/N`), live `TestResultsStore` auto-sync badges, and contextual **Continue to Next Step** CTA in `WorkflowNavigationBar` and `ActiveWorkflowView`.
- **Shop Checkout Quick Actions & Quick Test Smart Re-test:** Wired `ShopCheckout` to live store updates with one-click peripheral tests and direct full-report navigation, and added **Smart Re-test** in `QuickTestWizardViewModel` to skip checks that have already passed.

---

## Verification Summary
- **Build (`dotnet build src/LaptopTesterPro.sln -c Release`):** `0 Warning(s), 0 Error(s)`
- **Test Suite (`2-pass Release`):** `1,847 / 1,847` passed (`1,745` non-UI + `102` UI, `0` failed)
- **WinPE Live Self-Test (`LaptopTester-v4.1.0.exe --winpe-selftest`):** `PASS=33, WARN=0, FAIL=0`
- **Malware Scan (`ClamAV 1.5.4`):** Included in `MALWARE_SCAN_REPORT.txt` (`Status: CLEAN`, verify against `SHA256SUMS.txt`)

---

## Official Channels
- **GitHub:** https://github.com/anlvdt/LaptopTester
- **Releases:** https://github.com/anlvdt/LaptopTester/releases
- **Facebook:** https://fb.com/anlvdt
