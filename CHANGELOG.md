# Changelog

## v5.1.0 (2026-12-24)

- Add dual-tier cross-verification (CT-01..CT-12) across all 21 diagnostic tests with localized root-cause explanations (including pending 0% battery CT-01 wording and Vietnamese CT-12 conflict summaries)
- Fix live microphone privacy/mute status banner and multi-source SMART health cross-verification across drive switches
- Align final report verdicts, counts, crossCheckFindings JSON export, Buyer Summary cross-check notes, and Guided Check/History persistence
- Fix test suite host isolation (battery stress browser/powercfg/brightness mocks, UIA test without global App.Current, Dispatcher.Invoke overload, and StorageTestViewModel SMART reader injection)

## v5.0.8 (2026-12-11)

- Enable community usage metrics sync in WinPE when internet is available (short 4-second timeout, silent when offline, live sidebar updates even on read-only USB/ISO media); upgrade sidebar community counter icon to pure WPF vector SVG (SvgIconKind.Users) so zero tofu glyphs appear on WinPE.

## v5.0.7 (2026-12-11)

- Tightened DashboardView vertical spacing so all 3 bottom How-It-Works cards fit above the taskbar on 1080p @ 125% DPI; added 1px bottom border separator to MainWindow and Topmost=True to FullScreenTestWindow; fixed SegoeMdl2Fallback forceFallback=null and bound CameraToggleButton + live status text across Camera, Speaker, Microphone, Touchpad, Battery, and Physical views directly to SvgIcon/SvgText; added Capture-WinPE-Screen.cmd.

## v5.0.6 (2026-12-11)

- Replaced all emoji/symbol icons with pure WPF SVG vector icons (SvgIcon & SvgText) so zero tofu boxes appear on WinPE; hardened taskbar-aware work-area clamping across ABM_GETTASKBARPOS, Shell_TrayWnd, DWMWA_EXTENDED_FRAME_BOUNDS, EnumWindows topmost edge-bars, and post-maximize SetWindowPos; fixed WinPE E2E owned modal dismissal in step 9c and UIA DashboardWinPeBadge exposure.

## v5.0.5 (2026-12-11)

- Fix WinPE tofu symbol boxes when seguisym.ttf is missing + rebuild app-icon.ico with 32-bit DIB BMP frames; fix maximized window sliding under taskbar on 125% DPI Win11PE (Shell_TrayWnd-aware work area); stabilize --winpe-ui-e2e CPU stress confirm dialog dismissal and WinPE badge timeout.

## v5.0.4 (2026-12-11)

- - Report missing device drivers clearly (No

## v5.0.3 (2026-12-10)

- Proactively compact and reclaim Large Object Heap (LOH) memory after Memory Benchmark and RAM Stress tests to prevent transient 1GB+ RAM spikes on repeated runs
- Ensure RAM Stress test always clears allocated chunks on completion, cancellation, or OOM
- Dispose legacy QuickTestWizardViewModel cleanly when navigating away, returning home, or closing the app

## v5.0.2 (2026-12-10)

- - Fix Light-mode icon contrast on Dashboard checkup intent cards
- - Refresh Dashboard Storage and Battery strings live on VI/EN language switch
- - Sync Settings keyboard shortcut labels with current sidebar navigation
- - Fix double bullets in Anti-Fake, hide empty Class label in Driver Health, and wrap USB speed badges
- - Prevent Connectivity SpeedTest clicks during initial scan and accept high-throughput link samples
- - Record quiet-room Microphone captures as Warning instead of false Failed
- - Stop History Compare from flagging identical statuses with different details as Changed

## v5.0.1 (2026-12-10)

- **Battery verdict consistency**: A failed battery is now treated as a replaceable part and caps the verdict at Fair (Yellow) across GuidedCheck, Report, History cards, Buyer Checklist, and exports, instead of Do

## v5.0.0 (2026-12-09)

- **Simple & Pro Mode (`ShellUiModeToggle`)**: Added `AppSettings.UiMode` (`Auto`: Simple 4-tab mode on standard Windows, full 22-tool Pro mode automatically on WinPE) with a 1-click mode toggle pill on the top shell bar, `Settings` toggle, and persona sync in `Onboarding`.
- **Unified Guided Check (`GuidedCheckViewModel` / `GuidedCheckView`)**: Merged automatic diagnostics (`ShopCheckoutService`) with optional 6-item peripheral checks (`Display`, `Keyboard`, `Touchpad`, `Speaker`, `Microphone`, `Camera`) and a zero dead-end return bar when launching peripheral tools, producing a Traffic-Light Verdict (`Green` / `Yellow` / `Red`), plain-language buyer recommendations, and 1-click PDF/HTML export.
- **Intent-First Dashboard**: Streamlined `DashboardView` to 1 single hero CTA + 3 intent cards (*Buy / Sell Used Laptop*, *Check My Laptop Health*, *Individual Tools (Technician)*) while preserving live test progress and author attribution.
- **Report Traffic-Light Banner & 1-Click Retest**: Added a Traffic-Light summary banner with top 3 attention highlights at the top of `ReportView` plus a direct `Retest` button on any `Failed` or `Warning` row.
- **Battery & Charger Diagnostic Reliability**: Unified abnormal battery detection (`0% on AC` / `< 6.0V`, bypassing misleading `99%` EEPROM health) across `BatteryTest`, `QuickTest`, `ShopCheckout`, `GuidedCheck`, `Dashboard`, and `HardwareAdvisory`, and added `CallNtPowerInformation(SystemBatteryState)` + accurate `0 W` AC-bypass battery-fault diagnosis in `ChargerTest`.
- **Full 44-Screen UI/UX & UIA Polish (`P1`–`P3`)**: Fixed Pro Mode `Quy Trình` navigation routing (`WorkflowSelection` vs `GuidedCheck`), partial-pass Report Traffic-Light banner & Light-theme KPI borders, abnormal battery `"Không nhận sạc"` status clarity, `125% DPI` viewport fit on `Dashboard` / `Touchpad` / `Display`, `Temperature` empty `--°C` ghost row removal, active `ShellSettings` gear contrast (`TextOnAccent`), `CommandPalette` subtitle wrapping, `Keyboard`/`Microphone`/`Speaker` tip cleanup with passive `PHÁT STEREO` indicator, `100%` VI/EN localization parity (`2,951` XAML + `3,159` C# keys), and `0` duplicate UIA visible button names (`WorkflowNavSkip*`, `Physical` 19×3, `Benchmark`, `Temperature`, `Speaker`, `DeviceHub`).

## v4.1.0 (2026-12-09)

- **Clean UI**: Streamlined `DashboardView` by removing duplicate Shop Checkout / Quick Test CTAs and excessive promotional marketing copy while keeping Shop Checkout, Quick Test, Full Hardware Scan, Guided Workflows, and a live `TestResultsStore` summary indicator; converted `WorkflowSelectionView` from 4 tall stacked cards to a responsive 2×2 `UniformGrid` so all 4 cards remain completely visible on `1280×720`; and trimmed redundant shortcut hints & banner chrome in `MainWindow`.
- **Smarter Tracking**: Extended `TestResultsStore` with `ResultsChanged` and 5 additional canonical modules (`DriverHealth`, `StartupAudit`, `License`, `Physical`, `Charger`), wired those 5 ViewModels to report live results, added live hub completion counters and tile status badges (removing duplicate Anti-Fake/BIOS tiles from `DeviceHub`), enabled dynamic Report inclusion (preserving the empty `TotalTests == 17` invariant) + `Save to History`, and added 1-click `Compare 2 Latest` + diff classification (`Improved` / `Regressed` / `Changed` / `Unchanged`).
- **Smoother Workflows**: Added compact progress bar, step counter, `ResultsChanged` auto-sync, and contextual `Continue Next Step` CTA across `WorkflowNavigationBar` / `ActiveWorkflowView`; wired `ShopCheckout` to live `TestResultsStore` sync with 1-click peripheral quick-check and direct full-report navigation; and added `Smart Re-test` (skip already-`Passed` items) in `QuickTestWizardViewModel`.
- **Full Localization Parity & Version Bump**: Added all v4.1.0 EN/VI keys across `Strings.*.xaml` and `LocalizationData.*.cs` with 100% parity and updated version metadata to `4.1.0`.

## v4.0.2 (2026-12-09)

- **WinPE Webcam Capture Fallback (`VfwCameraSession`) & PnP Camera Guard**: Added pure Win32 Video for Windows (`avicap32.dll` + `msvfw32.dll`) enumeration, preview stream capture, and `YUY2`/`UYVY`/`NV12`/`I420`/`RGB24`/`BGRA32`/`MJPG` decoding fallback inside `CameraTestService` when Media Foundation (`mf.dll` / `mfreadwrite.dll`) is unavailable on Windows PE (NHV BOOT & Anhdv Boot); fixed `IsLikelyCameraPnpDevice` case-sensitivity (`PNPClass == "MEDIA"`) so audio devices cannot appear as phantom cameras.
- **Single-Click Close (`X`) Fix**: Fixed `WindowChrome` maximized hit-testing (`ResizeBorderThickness=0` when maximized, `WindowChrome.IsHitTestVisibleInChrome="True"` on titlebar controls, `Focusable="False"` on caption buttons, maximized overscan margin compensation, `TitleBar_MouseLeftButtonDown` button guard, and `ShutdownMode="OnMainWindowClose"` in `App.xaml`).
- **Storage S.M.A.R.T. `CIM_CHAR16` Fix**: Added `CIM_CHAR16` (`103`) normalization in `NativeWmiClient` and `SmartDataService.TryExtractDriveLetter` so `MSFT_Partition.DriveLetter` maps `C:` accurately on both Windows and WinPE, restoring S.M.A.R.T. health, temperature, serial number, firmware, and power-on hours.
- **`CompareView` Localized Test Names**: Injected `ILocalizationService` into `CompareViewModel` (`ResolveTestDisplayName`) so side-by-side comparison rows display localized labels instead of raw `testName.*` keys while preserving session result matching.
- **Full ViewModel-Driven WinPE Self-Test & Documentation**: Added `--winpe-selftest` E2E verification (`WinPeSelfTestRunner`: 33 checks across real ViewModel commands, 32 PNG screenshots, 6 report exports, single-click close assertion) + pure `cmd.exe` launcher `scripts/Run-WinPE-SelfTest.cmd`; updated `README.md` with beginner-friendly Quick Start, 7-step `demo-buyer-checkout.gif` walkthrough, and real WinPE screenshots.

## v4.0.1 (2026-12-09)

- **WinPE Native COM WMI Fix (NHV BOOT & Anhdv Boot)**: Replaced all `System.Management.ManagementObjectSearcher` / `ManagementScope` calls across Core (`WindowsWmiService`, `WinPeEnvironment`, `AntiFakeService`, `BatteryTestService.Stress`, `BluetoothTestService`, `CameraTestService`, `ChargerTestService`, `CpuThrottleCheckService`, `DisplayTestService`, `LicenseCheckService`, `MicrophoneTestService`, `SmartDataService`, `SpeakerTestService`, `StorageTestService`, `SystemSettingsManager`, `TemperatureService`, `TouchpadTestService`, `USBTestService`, `WiFiTestService`) and UI (`DashboardViewModel`, `VmDetectionService`, `BenchmarkViewModel`, `ConnectivityViewModel`) with `NativeWmiClient` calling `wbemprox.dll` (`IWbemLocator`/`IWbemServices`) directly via COM interop — eliminating `.NET Framework 4.0` `wminet_utils.dll` (`Win32Exception 126`) failures on Windows PE.
- **Win32 & Registry Defense-in-Depth Fallbacks**: Added `HardwareService` Registry fallbacks (`HKLM\HARDWARE\DESCRIPTION\System\BIOS` & `CentralProcessor\0`), `DashboardViewModel` `EnumDisplaySettings` + `GetSystemPowerStatus` + Registry `ProductName` fallbacks, and direct `MSFT_StorageReliabilityCounter WHERE DeviceId = '{diskIndex}'` querying in `SmartDataService`.

## v4.0.0 (2026-12-09)

- **Author Attribution & Official Channels**: Unified attribution for **Lê Ẩn (`anlvdt`)** across `OfficialSources`, status bar chip, Dashboard brand card, Onboarding, Settings About card (GitHub / Facebook / Releases), What's New & Update dialogs, and PDF/HTML/JSON report metadata & clickable footer links
- **Diagnostic & Scoring Accuracy (9 P0 Fixes)**: Fixed EDID physical height bitmask and zero-clock descriptor guard, NVMe wear & IOCTL buffer sizing, ATA 187/188 AFR clamps and SATA SSD wear parsing, unbuffered Storage speed reads & SMART-unavailable handling (`QuickTest` & `StorageTest`), CPU throttle Phase 3 recovery physics, 2-cell 7.4V battery support & `0xFFFFFFFF` WMI sentinel guards, Windows license word-boundary match + ACPI `MSDM` OEM probe, discrete GPU selector for hybrid laptops, ShopCheckout Storage SMART + critical floor caps, and unified `AiResponseParser`
- **Reports & UI/UX Polish**: Added real Black & White print styling (`ReportPalette` grayscale + `@media print`) for PDF & HTML exports, bundled Lato TTF registration for WinPE, 100% localized EN/VI Battery Stress reports, JSON `generator` metadata, localized `CompareView` status, responsive `QuickTestWizardView`, pinned `ShopCheckoutView` footer & `WrapPanel` export buttons, and persistent hub/Settings navigation active states
- **WinPE First-Class Support & Footprint Optimization**: Added `WinPeEnvironment` + `AppDataPathResolver` portable/read-only fallback, software WPF rendering in WinPE, `X:\` RAM disk exclusion, PCI ID GPU fallback, native Media Foundation camera capture (replacing `OpenCvSharp4`), WMI/COM/MMDevice handle hygiene, and ~40–50% binary footprint reduction
- **Post-Audit UI Polish**: Balanced 2-column responsive Grid layout on `SettingsView` (elevating the About / Lê Ẩn card to top-right at `>= 900px` and stacking cleanly below), friendly Registry-backed OS display name on `DashboardView` (e.g. `Windows 11 Pro`), and aligned `History › Compare` shell breadcrumb

## v3.9.3 (2026-12-08)

- Responsive small-screen layout fixes (`1280×720` / `1536×864` / 125% DPI) preventing button clipping across Keyboard, Touchpad, Battery, Speaker, Benchmark, Game Compatibility, and Temperature views
- Hardware & sensor accuracy: Hardware Advisor (eliminated raw `advisor.*` keys & contradicting bullets), DriverHealth (`#0` false-positive filter), Battery abnormal voltage/0% alerts, Storage SMART telemetry, WiFi/BT connectivity, and Benchmark/GameCompatibility calibration
- UIA & accessibility polish: readable `ToString()` overrides across display models & `SourceComparison`/`SpoofingIndicator`, unique `AutomationLabel` on `HistorySessionsListBox` unblocking `CompareView`, accessible `TabNavButton` mode switchers on `ShopCheckoutView`, and `DeviceHub` breadcrumb for `LicenseCheckView`

## v3.9.2 (2026-12-08)

- - Fix Core service concurrency, SMART parsing, hardware/Anti-Fake accuracy, battery stress restoration, and duplicate localization keys
- - Upgrade MainWindow navigation and Settings tabs to UIA-native Buttons, standardize AutomationIds across 43 views, and fix UI layout clipping and icon glyphs
- - Harden ViewModel lifecycles, Quick Test cancellation/reset, onboarding navigation, and shutdown guards
- - Replace 40 smoke test stubs with comprehensive Core/ViewModel unit tests, add Firebase Cloud Functions tests, and add headless agent-desktop Windows E2E CI

## v3.9.1 (2026-12-08)

- - Fix infinite KeyTested <-> GetCurrentReport feedback loop and multi-GB RAM spike after exiting Keyboard Test in Quick Test
- - Forward KeyUp releases on Quick Test Step 5, clear held keys on StopTest, and guard StartTestAsync state reset
- - Harden camera frame Dispatcher backpressure, ShopCheckoutViewModel localization unsubscribe on Deactivate, thread-safe NAudio disposal, coalesced mic level updates, and non-blocking TemperatureViewModel UI updates
- - Add regression tests for keyboard stuck-key loop prevention, stop cleanup, Quick Test key release, ShopCheckout deactivation, and inactive camera frames

## v3.9.0 (2026-12-05)

- - LaptopTester 3.9 milestone release — OSI-approved GNU GPL v3.0 (100% unlocked) with SignPath Code Signing Policy
- - Core & Diagnostics: user-mode NVMe SMART & CPU clock fallbacks, fixed SmartThresholds (ID 10/184), fixed Anti-Fake false positives on Intel U/G7 ultrabooks & Microsoft Surface, fixed multi-partition SSD capacity checks, and fail-closed SHA-256 + PE MZ updater verification
- - ViewModels & Reports: lifecycle-safe Camera/Speaker/QuickTestWizard/Temperature/Charger singletons, synced Display/Touchpad/Storage health to TestResultsStore, unified battery health grading, vi-VN SVG charts, and full MAC/serial ReportPrivacyHelper masking
- - UI/UX & Accessibility: WCAG AA Light/Dark contrast fixes, TempToColorConverter & fan RPM fixes, full-width DarkComboBox hit area, animated loading banners, responsive Grid text wrapping, and 100% localized EN/VI AutomationProperties

## v3.8.21 (2026-12-05)

- - Open-source GNU GPL v3.0 (100% unlocked) with SignPath Code Signing Policy
- - Core & Diagnostics: user-mode NVMe SMART & CPU clock fallbacks, fixed SmartThresholds (ID 10/184), fixed AntiFake false positives on Intel U/G7 ultrabooks & Microsoft Surface, fixed multi-partition SSD fake-capacity alerts, fixed fail-closed SHA-256 + PE validation in auto-updater
- - ViewModels & Reports: fixed Singleton Camera/Speaker/QuickTestWizard/Temperature/Charger lifecycles, synced Display/Touchpad/Storage health to TestResultsStore, unified battery thresholds & ReportViewModel, fixed vi-VN SVG charts and full ReportPrivacyHelper masking
- - UI/UX & Accessibility: fixed Light/Dark WCAG AA contrast, fixed TempToColorConverter (80-94C) & fan RPM display, fixed DarkComboBox full-width hit area, animated loading banners, responsive Grid text wrapping & localized AutomationProperties

## v3.8.20 (2026-12-05)

- - Security hardening: SHA-256 fail-closed updater verification, HTTP(S)-only UrlHelper, Authenticode-verified DiskSpd execution, atomic DPAPI Settings save
- - Reliability & Windows 11 24H2+: unified LibreHardwareMonitor provider, IDisposable across audio/battery/AI/benchmark services, native WMI Windows license check (no wmic/VBScript required)
- - Privacy & Open Source: added anonymous usage telemetry opt-out toggle in Settings, removed legacy web/landing dependencies, and switched auto-updater directly to GitHub Releases

## v3.8.19 (2026-09-12)

- Fix false i9 detection and improve hardware verification accuracy
- Fix DiskSpd parsing, benchmark volume selection, and honest skipped-test scoring
- Harden updater, release workflow, RAM cancellation, and release packaging
- Add Windows ARM64 and x64 release verification coverage

## v3.8.18 (2026-08-25)

- Đồng bộ Trial 7 ngày trên client, Firebase Functions và website
- Làm rõ Free, Trial, Pro và Shop: quyền tính năng, quảng cáo, watermark và branding báo cáo
- Đóng đường vòng cho phép Free chạy Anti-Fake nâng cao qua Shop Checkout
- Giữ license theo USB: Trial/Pro 1 USB, Shop 5 USB, không giới hạn máy test
- Giá niêm yết Pro 199.000đ và Shop Early Adopter 499.000đ

## v3.8.17 (2026-08-25)

- License chuyển hoàn toàn sang USB slots: Trial/Pro 1 USB, Shop 5 USB, không giới hạn máy test
- Lease USB và session grant ký ECDSA P-256; một phiên hoạt động đồng thời cho mỗi USB
- Heartbeat 120 giây, TTL 10 phút, chặn hồi sinh session hết hạn và chống lùi đồng hồ bằng monotonic deadline
- Trial chống reset theo USB + email + giới hạn IP; paid USB slot có cooldown nhả 24 giờ
- Admin, màn License và landing page đồng bộ quota USB/session; giữ protocol máy cũ chỉ để tương thích
- Banner hỗ trợ tối đa 3 ảnh tĩnh được kiểm duyệt và xác minh SHA-256
- Carousel native crossfade 320 ms mỗi 10–30 giây; tự dừng khi hover, mất focus hoặc giảm chuyển động
- Admin upload ảnh bất biến theo revision vào Firebase Storage với mô tả VI/EN
- Khóa media về host first-party, PNG/JPEG ≤512 KB, tối đa 2.5 MP và không theo redirect
- Nhận diện panel theo EDID/provenance, bổ sung tư vấn RAM/SSD/HDD và khả năng nâng cấp
- Sửa vòng đời bài test bàn phím, trạng thái dừng giữa chừng và khôi phục phím tắt điều hướng
- Tối ưu Report/Settings về một vùng cuộn ngoài; cân lại header, mô tả và nhịp dọc toàn ứng dụng
- Shop được tùy biến logo và thông tin cửa hàng trên báo cáo; nội dung tư vấn game hiển thị đầy đủ
- Feedback gửi qua backend bảo vệ tới Gmail; SMTP credential chỉ lưu trong Firebase Secret Manager
- Đã build x64/ARM64 và smoke test bản ARM64 trên Windows 11 ARM qua VMware Fusion
- Bản portable chưa ký Authenticode; Windows SmartScreen có thể hiển thị “Unknown publisher”

## v3.8.16 (2026-08-21)

- Đại tu UI/UX toàn ứng dụng, tối ưu từ 720p đến 4K và scale 100–175%
- Sửa lỗi tab Quy trình, tương phản giao diện tối và icon Maximize/Restore
- Chuẩn hóa khu vực quảng cáo, spacing và bố cục các màn hình chính
- Khóa chặt xác minh license bằng ECDSA P-256, khôi phục validation Firebase và retry HTTP
- Đã kiểm thử 1.363/1.363 test và xác minh trực tiếp gói x64 trên Windows 11 ARM64
- Phát hành gói Windows x64 và ARM64 portable

## v3.8.15 (2026-08-04)

- Whats New dialog respects Vietnamese language (was English-only fallbacks).


## v3.8.14 (2026-08-04)

- UI layout: zoom-to-fit (cap font scale 1.08, denser defaults) — all screens, less scroll.


## v3.8.13 (2026-08-04)

- Fix startup crash: duplicate UiFontScale key in Theme.xaml (XamlParseException).
- Ship extracted arm64/x64 folders under dist/.


## v3.8.12 (2026-08-04)

- Update dialog: changelog/status text no longer clipped (Grid wrap layout).
- Includes 3.8.11 mutex startup recovery.


## v3.8.11 (2026-08-04)

- Fix startup blocked by sticky single-instance mutex / zombies after update; never refuse to start; --force-start recovery.


## v3.8.10 (2026-08-04)

- Auto-update restart: detached PowerShell apply (EncodedCommand), Environment.Exit after unlock, dual logs.


## v3.8.9 (2026-08-04)

- Update dialog: true rounded corners (clip children to CornerRadius).
- Includes 3.8.8 auto-update restart fix.


## v3.8.8 (2026-08-04)

- Fix auto-update restart: detach apply script, release mutex, hardened apply-update.cmd + logs/update-apply.log.


## v3.8.7 (2026-08-04)

- Algorithm accuracy: battery no invent-100%, SMART AFR, VRAM registry QWORD, anti-fake CPUID/SMBIOS/kernel.
- DX12 GPU bench + honest disclaimer; Shop Checkout parallel modules; WMI TTL cache.
- Anti-fake verdict disclaimer (not 100%); stress tests skip when charge unknown (desktops/VMs).

## v3.8.6 (2026-08-04)

- Auto-update: download, install, and restart without user clicks.
- Larger fonts on high-resolution / low-DPI-scaling displays.
- Safer official download host allowlist for updates.
## v3.8.5 (2026-08-04)

- Layout density cho laptop 720p–1080p shop (ít scroll thừa).
- Legends Driver/Startup + tip test camera/micro/touchpad/loa.
- Hướng dẫn bản quyền Windows cho mọi user + link Shopee chính hãng.
- Cảnh báo nguồn tải chính thức: laptoptester.io.vn và fb.com/anlvdt.
- CPU throttle song ngữ EN/VI đầy đủ.
- Publish win-x64 và win-arm64.
## v3.8.4 (2026-08-03) — UX research, saturation & P2

### P0–P1
- Deep UX research: `docs/design/UX_RESEARCH_AND_IMPROVEMENTS_2026-08.md`.
- Design system: EmptyState, StatusChip, MetricLabel, RecommendCard, StatusBar, CommandPalette*, ClickableCardButton.
- **Ctrl+K / Ctrl+P command palette** — search & jump; recent destinations first.
- **Breadcrumb** status bar; responsive icon-only nav under 1180px.
- Dashboard: scan status, recommended path, skeleton loading, localized metrics.
- History/Report empty CTAs; filter-empty History; hub a11y.

### P2
- **Theme**: Dark / Light / System (Windows AppsUseLightTheme) + high-contrast brush boost.
- **What's New** dialog after version bump (skips first-run onboarding).
- **Onboarding persona** shop vs buyer → lands on Checkout or Quick Test.
- Settings theme radio group; LightTheme brush parity (skeleton, brands, aliases).

### P3 (test-screen kit)
- Shared `TestStateBanner` control + `TestPrimaryAction` styles (`docs/design/P3_TEST_SCREEN_KIT.md`).
- Applied Loading/Success banners: Driver Health, Startup Audit, Battery.
- Shop Checkout / Quick Test: LiveSetting status, AutomationId / labeled primary actions.
- Update dialog chrome uses theme tokens (Light-safe).

### Quality deep dive
- WMI: 12s timeout, fail-soft, projected columns (no `SELECT *` on hot paths).
- Parallel RAM / storage / battery WMI; battery **cycle count** from `root\WMI` (was always 0 on hardware scan).
- Battery detail path: 5 parallel WMI via `IWmiService` (was sequential `SELECT *`).
- SMART: LHM storage-only sensors, sticky fail, 8s temp cache.
- PDF export: unified thread-pool path; QuestPDF license init fail-soft on unsupported runtimes.
- Docs: `docs/design/QUALITY_DEEP_DIVE.md`.
- Battery drain/stress: throttle WMI wattage (5s) + capacity cache (30s).
- WiFi speed: stable HttpClient headers; longer samples; larger upload; best-of samples.
- Storage: prefer Diskspd on target volume when `diskspd.exe` is present.
- Saturation pass: PDF message truncate + static name map; HTML/JSON off UI thread; USB/temp WMI projected; `QUALITY_SATURATION.md`.

## v3.8.3 (2026-08-03)

- Khắc phục lỗi Shop Checkout bị thoát do binding StepIndicator hai chiều vào thuộc tính chỉ đọc.
- Thêm kiểm tra hồi quy cho binding Shop Checkout và ổn định kiểm tra Startup Audit trên CI.

## v3.8.2 (2026-08-03)

- Khắc phục lỗi XAML thiếu resource AnimatedFadeIn làm các màn chẩn đoán báo lỗi liên tục.
- Thêm kiểm tra hồi quy cho resource animation dùng chung.

## v3.8.1 (2026-08-03)

- Khôi phục phần giới thiệu và tính năng trên Dashboard.
- Cải thiện nhận diện SSD/HDD bằng Windows Storage metadata.
- Lọc trạng thái Driver tạm thời, thêm timeout quét và không đóng app vì lỗi UI cục bộ.

## v3.8.0 (2026-08-03)

- UI optimization + landing page update
- Dashboard quick actions + CPU reference scores
- Licensing, startup speed, detection accuracy, shop Home UX

## v3.6.0 (2026-07-17)

### Shop Checkout wizard
- Dashboard **Checkout máy** + Workflow card → 4-step wizard (Context → Scan → Verdict → Export)
- Suite via `IShopCheckoutService`: Hardware, Anti-Fake, Driver Health, Startup Audit, Battery snapshot
- Verdict: overall score 0–100, band (Healthy/Fair/Poor/Critical), risk bullets
- Export buyer PDF/HTML with **mask serial/MAC ON by default**; History `SourceType=ShopCheckout`
- i18n VI/EN (`shopCheckout.*`)

### Includes (from 3.5.x)
- Report logo branding (PDF/HTML Full/Quick/Stress/Buyer)
- Multi-provider AI + free presets (Groq, Cloudflare, OpenRouter, Gemini)
- Release pipeline rebase-before-push; web UX polish

## v3.5.4 (2026-07-17)

### Brand & reports
- **Logo trên PDF/HTML reports** — header logo cho Full, Quick, Stress, Buyer reports (`ReportBranding` + embedded PNG)
- Landing nav/footer + favicon/apple-touch dùng brand mark mới

### AI (ship binary)
- Free/public LLM presets one-tap: **Groq**, Cloudflare Workers AI, **OpenRouter** free, **Google Gemini**

## v3.5.3 (2026-07-17)

### AI multi-provider
- Bring your own LLM key: **Cloudflare**, **OpenAI**, **Grok (xAI)**, **NVIDIA NIM**, **Custom** OpenAI-compatible
- **Free / public presets** (one-tap in Settings): **Groq**, Cloudflare Workers AI, **OpenRouter** free router, **Google Gemini** (AI Studio)
- API key still DPAPI-encrypted on disk; Account ID only for Cloudflare; Base URL for Custom/Ollama
- Env: `AI_PROVIDER`, `AI_API_KEY`, `AI_MODEL`, `AI_BASE_URL` (Cloudflare also `CF_ACCOUNT_ID` / `CF_API_TOKEN`)

### Web
- Landing: free API suggestions section + copy no longer Cloudflare-only
- Changelog page: full v3.5.3 notes + free API links

## v3.5.2 (2026-07-17)

### UX (P0)
- Title-bar version badge binds to UpdateService (no more stale v3.3)
- Main nav tooltips localized (EN/VI) + AutomationProperties
- Dashboard shortcuts: Driver Health, Startup Audit, Buyer Report
- Driver Health / Startup Audit verdict & score colors use theme tokens

### Shop Checkout foundation (PR1)
- `IShopCheckoutService` / `ShopCheckoutService`: suite orchestration + weighted score + risk bullets
- Unit tests for scoring bands, fail-soft, cancellation
- DI registration (wizard UI = v3.6 PR2+)

## v3.5.1 (2026-07-16)

### Features
- **Driver Health** — PnP/Device Manager scan, health score, Hardware Hub UI
- **Startup Audit** — Run/RunOnce, Startup folders, logon Scheduled Tasks & third-party auto services (read-only)
- **Buyer Summary** — one-page buyer-facing report + Report view export button
- **Report privacy** — optional mask serial/MAC on export (Settings / Export dialog)

### Security
- DPAPI encryption for Cloudflare AI token on disk
- Firebase Functions: `GITHUB_TOKEN` via Secret Manager (`defineSecret`); removed `functions.config()`
- Functions runtime Node.js 22

### Quality / Ops
- Log previously empty catch blocks
- Stop tracking `release/` build artifacts in git
- Landing page version badges + changelog page (`/changelog.html`)
- Release pipeline: GitHub Release (`anlvdt/LaptopTester`) + Firebase Hosting

## v3.5.0 (2026-06-19)

- Freemium licensing: 14-day trial, export watermark, Shop tier
- Admin portal: automated release from Command Center
- CI pipeline: build, GitHub Release, Firebase Hosting deploy
- Marketing hub: free Laptopia web + Windows Pro positioning

## v3.4.0 (2026-03-19)

### 🔧 Code Quality & Error Handling
- **Replace ~30+ empty catch blocks** across all device ViewModels with Serilog structured logging
  - SpeakerTestViewModel (7), ConnectivityViewModel (7), CameraTestViewModel (3)
  - TemperatureViewModel (3), USBTestViewModel (1), TouchpadTestViewModel (1)
  - ChargerTestViewModel (1), MicrophoneTestViewModel (1)
  - QuickTestWizardViewModel (3), LicenseViewModel (2), UpdateService (1)
- **Remove 54 redundant `OnPropertyChanged` calls** in Hub ViewModels
  - HardwareHubViewModel (-22), DeviceHubViewModel (-32)
- **QuickTest Wizard localization cleanup**
  - Replace 7 hardcoded Vietnamese strings in code-behind with `ILocalizationService`
  - Localize modal buttons (Đạt/Tốt, Có Vấn Đề, Bỏ Qua)
  - Localize modal titles (Kiểm Tra Bàn Phím / Touchpad / Loa / Camera)
  - Localize "Fn Lock OFF" and "Health" labels

### 🐛 Bug Fixes
- **Fix Duy Luân credit link** on Dashboard — changed to correct repository URL

### 🌐 Localization
- Add 10 new localization keys (vi + en) for QuickTest and Storage health

## v3.3.3

- Initial versioned release
