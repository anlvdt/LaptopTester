# LaptopTester audit: `main` @ `1d9b05f`

Read-only audit. No source files were changed. Every finding below comes from code I read in this worktree. Where I couldn't run something (Windows-only runtime), that's stated in §4.

---

## 1. Executive verdict

| Pillar | Grade | One-line reason |
|---|---|---|
| 1. UI/UX & novice-friendliness | **7/10** | GuidedCheck flow and plain-language advice are good. Conflicting verdicts across screens undercut them. UI was not visually inspected (see §4). |
| 2. Responsive / DPI / Auto-Fit | **6/10** | Clamps and min sizes are sound. Auto-Fit adapts twice (density from raw size plus a LayoutTransform) and draws text with `Display` formatting under a non-integer transform. |
| 3. Logic, scoring & diagnostics | **5/10** | The storage benchmark and SATA/NVMe speed grading are solid. Battery policy differs across code paths, and "abnormal battery" fires on the first sample. |
| 4. Accuracy & synchronization | **5/10** | The same laptop gets *Yellow* on screen and *"Not recommended / Do Not Buy"* in its own exported PDF, HTML and History entry. |
| 5. Reliability / resources / WinPE | **7/10** | WinPE fallbacks, read-only paths, privacy masking and `gh` arguments are fine. GuidedCheck VM lifecycle leaks and goes stale. |
| 6. Test suite | **6/10** | Large (1,005 `[Fact]/[Theory]`, 999 `[InlineData]`) and mostly behavioral. No test checks that verdicts agree across paths. 21 files assert on XAML text. |

**Strengths I verified:** unbuffered, sector-aligned storage benchmark with a free-space guard. Interface-aware speed grading (`StorageTestViewModel.EvaluateSpeedVerdictLevel`). Excluding WinPE driver/startup modules from the score. Conservative AntiFake CPU heuristics. Perfect EN/VI key parity (3,188 C# keys and all XAML keys). Serial/MAC masking in the HTML, JSON (`ReportService.HtmlExport.cs:42,57`), Quick and Stress exports. `TestResultsStore` backed by `ConcurrentDictionary`. `TaskHelpers.SafeFireAndForget` logs faults. Zero `FontSize="N"` literals and only 8 hex colors across `Views/*.xaml`. The `"Pin"` critical-name token only matches the battery test names (checked against all `testName.*` strings).

**Not audited in depth:** individual view XAML visuals (no screenshots), `UsageMetricsService`/`UpdateService` offline behavior, camera/microphone/speaker device-lock paths. Pillar 1 and 2 grades are code-only.

**Biggest risk:** the reference machine (HP EliteBook 820 G3, 0 % battery on AC) shows **"WORTH CONSIDERING — Fixable"** in GuidedCheck. The PDF/HTML export produced from that same screen says **"Not recommended — critical test failed"**, and History records `verdictDoNotBuy`.

---

## 2. Prioritized findings

| ID | Sev | Category | File:Line · Symbol | One-line defect |
|---|---|---|---|---|
| P1-01 | P1 | Logic/Sync | `VerdictBands.cs:22-32` · `CriticalTestIds` | Failed Battery = Yellow on screen, "Do Not Buy" in PDF/HTML, History and Quick Test |
| P1-02 | P1 | Battery | `BatteryTestService.cs:747` · `IsAbnormalBatteryState` | AC + 0 % on one sample → "faulty battery", with no charge-rate or time check |
| P2-03 | P2 | Lifecycle | `MainViewModel.cs:434,1046` · `CleanupCurrentView` | GuidedCheck deactivated then reused stale; scan cancelled; VMs leak |
| P2-04 | P2 | i18n | `ServiceCollectionExtensions.cs:167-301` | 6 singleton VMs never re-localize strings they built in code |
| P2-05 | P2 | i18n | `ExpertAdvisorService.cs:737`, `AntiFakeService.cs:631` | Hardcoded English diagnostics |
| P2-06 | P2 | Storage | `ExpertAdvisorService.cs:662,670` · `DetermineStorageTier` | 355–398 MB/s SATA = "Basic" in advisor, "Good" in gauge |
| P2-07 | P2 | Layout | `MainWindow.xaml.cs:142-174`, `UiLayoutDensity.cs:162` | Density from raw size plus LayoutTransform; `Display` text under scale; 4K@100 % ≈ 1.34× |
| P2-08 | P2 | Charger | `ChargerTestService.cs:213,314` · `AssessAdapter` | Pack charge rate graded against adapter tiers, so a genuine 45 W adapter can never pass |
| P2-09 | P2 | Drivers | `GuidedCheckViewModel.cs:768` | Every ConfigManager error described as harmless "Code 28" |
| P2-10 | P2 | Sync | `ShopCheckoutViewModel.cs:1225`, `ReportService.Quick.cs:183,489` | "HP HP EliteBook…" (no vendor dedupe) |
| P2-11 | P2 | Logic | `TestSessionReportMapper.cs:52`, `GuidedCheckViewModel.cs:752` | 3 score formulas; Red cutoff 45 vs 40 |
| P3-12 | P3 | Storage | `StorageTestService.cs:757-796` · `DetectDriveType` | BusType 11 (SATA) ignored when MediaType = 0 |
| P3-13 | P3 | Concurrency | `AntiFakeViewModel.cs:60` | AntiFake/License scans can't be cancelled; Connectivity re-scans |
| P3-14 | P3 | AntiFake | `AntiFakeService.cs:246-255` | A VM is reported as High-risk spoofing |
| P3-15 | P3 | Security | `GitHubStarService.cs:99,62` | Bare `gh` lookup (CWD planting); "starred" set without a real star |
| P3-16 | P3 | Display | `DisplayTestViewModel.cs:289` · `ResolveDisplayPanelLabel` | Unknown panel type labeled "LCD" |
| P3-17 | P3 | Build | `LaptopTesterPro.Core.csproj:42-52` | Tests don't compile on macOS/Linux (`RankAdapter` missing in stub) |
| P3-18 | P3 | Architecture | `ServiceCollectionExtensions.cs:84` | Dead `IEvaluationService`, `AnalyzeDisplay`, cap wrappers |
| P3-19 | P3 | Settings | `SettingsService.cs:440-459` · `UnprotectToken` | DPAPI failure → ciphertext used as API key |
| P3-20 | P3 | A11y | `ReportService.Quick.cs:389,394` | Verdict colors 3.0–3.7:1 on white (AA needs 4.5:1) |
| P3-21 | P3 | Window | `MainWindow.xaml.cs:520-542` · `WndProc` | Min track size possibly bypassed (plausible, needs a Windows check) |

### P1-01 · Logic/Sync: Battery is "fixable Yellow" in 3 paths and "critical / Do-Not-Buy" in 5 others
- **Where:**
  - Sets the Failed status: `ShopCheckoutViewModel.cs:1263-1266` (`BuildBuyerReport`: abnormal → `TestStatus.Failed`) and `BatteryTestViewModel.cs:532-547`.
  - Treats it as fixable: `ShopCheckoutService.cs:265-266,374,387-392` (cap 74, never Critical), `GuidedCheckViewModel.cs:748-752,793`, `ReportViewModel.cs:620-637` (`hasFailedNonBatteryCritical`).
  - Treats it as critical: `VerdictBands.cs:22-32` (`CriticalTestIds`/`CriticalNameTokens` include `Battery`/`Pin`), which feeds:
    - `ReportService.Helpers.cs:41-50` (`GetOverallStatus` → `report.statusFailed`)
    - `ReportService.Buyer.cs:148-151` (`BuyerVerdict` → "Not recommended — critical test failed")
    - `TestSessionReportMapper.cs:38-49` (History: GuidedCheck/Shop items are named `Battery`/`Hardware`/`Storage`, so they take the `QuickTestScoreEngine` branch) and `:61-67` (non-Quick branch) → `verdictDoNotBuy`
    - `EvaluationService.cs:108` via `QuickTestScoreEngine.cs:24` (Quick Test → `verdictDoNotBuy`). The score is **not** capped here: `TotalScore = WeightedScore(...)`, and the only live `ApplyCriticalFloorCap` call is `ShopCheckoutService.cs:264`. So Quick Test can show e.g. "85/100 · Do Not Buy". The `QuickTestScoreEngine`/`EvaluationService.ApplyCriticalFloorCap` wrappers are dead code.
    - `BuyerChecklistService.cs:238-250`
- **Defect:** the battery exception was added only to `ReportViewModel` and ShopCheckout/GuidedCheck. `VerdictBands` still treats a failed Battery as a deal-breaker.
- **Impact / repro:** run GuidedCheck on the EliteBook (AC + 0 %).
  - On screen: Yellow.
  - "Export PDF/HTML" (`GuidedCheckViewModel.cs:1022-1029` → `BuildCombinedReport` → `ReportService`): "Not recommended".
  - "Save to History", then open it: Do Not Buy.
  - A buyer who forwards the PDF to the seller sends the opposite verdict from the one they saw.
- **Fix:** put the policy in `VerdictBands`. Split the set into `CriticalTestIds = {Hardware, Storage, Keyboard, AntiFake}` and `FixableMajorTestIds = {Battery}`. Add `GetVerdictKey(..., hasFailedFixableMajor)` → `verdictGoodWarning`/`verdictConsider` with `ApplyCriticalFloorCap(..., hasPoorFloor: true)` (≤ 59 or 74). Delete the per-VM special cases. Add one table-driven test that pushes `{Battery: Failed, everything else Passed}` through all 8 paths and asserts the same band.

### P1-02 · Battery: "abnormal / won't charge" fires on the first AC + 0 % sample
- **Where:** `BatteryTestService.cs:747-748` (`IsAbnormalBatteryState`), `:292-293`. `ITestServices.cs:185` (`BatteryInfo.IsAbnormal` is computed from it on every read).
- **Defect:** `isOnAcPower && chargePercent == 0` is enough. There is no check of charge rate, no duration, and no repeated sample. A healthy pack that was deep-discharged reads 0 % for the first 1–5 minutes after the charger goes in.
- **Impact / repro:** a seller hands over a flat laptop and the buyer plugs it in and runs GuidedCheck immediately. Battery gets marked **Failed** ("faulty, won't charge"), which P1-01 turns into "Not recommended" in exports. A real false positive on a common shop-floor scenario.
- **Fix:** treat abnormal as a time-confirmed state. Require (AC && charge == 0 && `ChargeRate ≤ 0`, or the existing `ChargerTestService` `EffectivelyCharging == false`) across at least 3 samples ≥ 60 s apart, **or** voltage < 6.0 V. Until then report `Warning: "Battery at 0 % — re-check after 3 min on charger"`. The EliteBook case (6.7 V, 13 cycles, stuck at 0 % with no charge current) still ends up *abnormal*, which is correct.

### P2-03 · Reliability: the GuidedCheck VM is deactivated, then reused while stale and leaking
- **Where:**
  - `MainViewModel.cs:1046-1049`: `CleanupCurrentView` calls `guidedVm.Deactivate()`.
  - `_activeGuidedCheck` is cleared only in `GoHome` (`:970-971`), then reused at `:434`, `:502` and `:1120`.
  - `GuidedCheckViewModel.cs:1184-1188`: `Deactivate` cancels the CTS and sets `_isDeactivated`, but doesn't unsubscribe.
  - `:189,214`: event handlers return early while `_isDeactivated`.
  - `_isDeactivated` is reset only by `StartAutoScanAsync` (`:374`).
  - Transient registration resolved from the root provider: `ServiceCollectionExtensions.cs:314`, `App.xaml.cs:216`. `Dispose()` is never called.
- **Impact / repro:**
  1. GuidedCheck scan running → click Settings in the sidebar → the scan is cancelled silently.
  2. Return to GuidedCheck → the same VM comes back with `_isDeactivated = true`, so VI ↔ EN toggles and `TestResultsStore` updates are ignored until the next scan.
  3. Each "Home" → new GuidedCheck creates another VM that stays subscribed to the singleton `LanguageChanged` and is rooted by the DI container until exit. The same container-rooting applies to `ShopCheckoutViewModel` (`:325`) and `QuickTestWizardViewModel` (`:335`).
- **Fix:** in `CleanupCurrentView`, call `Dispose()` (not `Deactivate()`) and null out `_activeGuidedCheck` when leaving for a non-peripheral page. Or keep the instance and add an `Activate()` that clears `_isDeactivated` and calls `RefreshFromStore()` in `OpenGuidedCheck`/`NavigateTo`/`GoBack`. Resolve the transient VMs from a per-navigation `IServiceScope` and dispose the scope when leaving.

### P2-04 · Localization: singleton VMs never re-localize strings they built in code
- **Where:** singletons registered at `ServiceCollectionExtensions.cs:167-301`. Zero `LanguageChanged` subscriptions in `BatteryTestViewModel`, `ChargerTestViewModel`, `StorageTestViewModel`, `DisplayTestViewModel`, `HistoryViewModel`, `AntiFakeViewModel` (e.g. `DisplayTestViewModel.cs:262` `L("display.unknownPanel")`, `ChargerTestViewModel.cs:366` `AdapterAssessmentText`, `AntiFakeViewModel.cs:75-77` `StatusMessage`).
- **Impact:** test the battery in VI, switch to EN, revisit the page: status, assessment and "Chưa rõ" text stay Vietnamese for the whole session. These VMs are singletons, so navigating away and back doesn't refresh them either.
- **Fix:** add a `LocalizedViewModelBase` that subscribes in the constructor and calls a virtual `RelocalizeComputedText()`. Store *keys plus arguments* (not formatted strings) for status fields and format them on read.

### P2-05 · Localization: hardcoded English diagnostic text in Core
- **Where:** `ExpertAdvisorService.cs:737-751` (6 storage-speed warnings), `AntiFakeService.cs:631-639` (CPU cross-check issues).
- **Impact:** Vietnamese users see English sentences in the advisor and AntiFake panels.
- **Fix:** move them to `LocalizationData.{En,Vi}.cs` keys using the `"key|arg"` convention the AntiFake indicators already use.

### P2-06 · Logic: the Expert Advisor grades the reference SATA SSD as "Basic tier"
- **Where:** `ExpertAdvisorService.cs:662,670` (SATA needs `readSpeed > 400` for Standard, and type is inferred from speed > 400 / > 1500). Compare `StorageTestViewModel.cs:201-203` (SATA Good ≥ 280).
- **Impact:** SanDisk SD6SN1M at 355–398 MB/s shows **Good** in the gauge and **Basic** in the advisor card on the same screen.
- **Fix:** have the advisor call `EvaluateSpeedVerdictLevel` (move it to Core) and map Fast→Standard+, Good→Standard, Slow→Basic. Determine the type from `DetectDriveType`/BusType only, never from speed.

### P2-07 · Layout: Auto-Fit double adaptation and blurry text under the transform
- **Where:**
  - `UiLayoutDensity.cs:162-170` (`ResolveAutoFitScale` 0.72–1.20) is applied as `Grid.LayoutTransform` (`MainWindow.xaml:153-155`).
  - `MainWindow.xaml.cs:142-174` computes `Resolve()` density, `SetViewportMode` and `ResolveFontScale` from the **raw** window size, not the post-transform layout size.
  - `MainWindow.xaml:15` / `App.xaml:47,55` set `TextOptions.TextFormattingMode="Display"`.
- **Defects:**
  - 1352×718 → `Compact` density (h < 880) **and** scaled up ×1.12.
  - 960×680 → `Dense` **and** ×0.83.
  - 4K @ 100 % → `fontScale` 1.12 × autoFit 1.20 ≈ **1.34×**, which is the "former 1.3–1.6× zoom" the comments at `UiLayoutDensity.cs:139-141` say was removed.
  - `Display` text formatting doesn't render cleanly under non-identity scale transforms, so glyphs blur at 0.83, 1.12 and similar factors.
- **Fix:** compute density and viewport mode from `width / autoScale, height / autoScale`. Make `fontScale` 1.0 whenever `autoScale ≠ 1`. Switch to `TextFormattingMode="Ideal"` on the scaled grid when `|autoScale − 1| > 0.01`. Add `ResponsiveViewportTests` cases for 1352×718, 960×680 @ 125 % and 3840×2160 @ 100 % that assert the *combined* effective scale.

### P2-08 · Charger: battery-side charge power is graded as adapter rating
- **Where:** `ChargerTestService.cs:213-218` (`WattageW = BatteryStatus.ChargeRate / 1000`, i.e. power going *into the pack*). `ChargerTestService.cs:314-357` (`AssessAdapter`: peak ≥ 65 W → Success, 45–65 → Warning `adapterLow`, 20–45 → Warning `adapterVeryLow`, < 20 → Error).
- **Defect:** pack charge power is always below the adapter's nameplate, because system load and CC/CV taper take a share. The grading tiers are adapter ratings.
- **Impact:** Success requires a *measured charge-rate peak* ≥ 65 W, so a genuine 45 W OEM adapter (standard for ultrabooks like the EliteBook 820 G3) **can never Pass**. It is always "low/very low adapter", which blames a good charger. A 65 W adapter passes only if the pack alone draws ≥ 65 W, which most ultrabook packs never do.
- **Fix:** relabel the result as "charging power" and grade it against the pack (C-rate = W ÷ `DesignCapacityWh`, e.g. ≥ 0.4C good). Only say "adapter weak" when AC is present, the battery is < 80 %, and C-rate < 0.15C for ≥ 2 min. Pass the live battery % into the `AssessAdapter(readings, percent)` overload instead of relying on the cached `_lastBatteryPercent`.

### P2-09 · Diagnostics: every driver error is described as a harmless Code 28
- **Where:** `GuidedCheckViewModel.cs:768-769` (advice: "(e.g. Code 28) — usually fixed free via Windows Update, not a hardware failure" for *any* `ProblemDeviceCount`). `DriverHealthService.cs:120-133` (equal penalty per device).
- **Impact:** a Code 43 ("device reported problems", often a failing GPU, USB controller or webcam) or Code 10 gets the same reassuring "not a hardware failure" message. That's a false negative for the buyer.
- **Fix:** sort ConfigManager codes into software/recoverable {1, 18, 22, 24, 28, 31, 37, 39, 52} and possible hardware {10, 43, 45 on internal}. Show separate advice. Weight hardware-class codes at least 2× and surface them as Warning in `BuildBuyerReport`.

### P2-10 · Sync: no manufacturer de-duplication before `"{Manufacturer} {Model}"`
- **Where:** `HardwareService.cs:130-178` keeps the chosen product string as `Model` with no vendor stripping. Concatenated at `ShopCheckoutViewModel.cs:1225` (buyer report "Hardware" line) and `ReportService.Quick.cs:183,489` (Quick PDF/HTML "Device:"). Both `Manufacturer` and `Model` are populated for those reports by `QuickTestWizardViewModel.cs:1481-1482`, `GuidedCheckViewModel.cs:1139-1140` and `ShopCheckoutViewModel.cs:1175-1176`, and History exports go through the same Quick renderer.
- **Impact:** on HP, product names already begin with "HP " (e.g. "HP EliteBook 820 G3"), so exports read "HP HP EliteBook 820 G3". Dashboard and Hardware pages show `Model` alone, so the screens disagree. I haven't checked the exact WMI strings on the device, but the code path has no dedupe.
- **Fix:** add `SystemInfo.DisplayName` that skips the manufacturer prefix when `Model.StartsWith(Manufacturer, OrdinalIgnoreCase)`, and use it everywhere.

### P2-11 · Logic: three different score formulas for "the same" verdict
- **Where:**
  - `TestSessionReportMapper.cs:52`: non-Quick History uses `passed / total`, so Warning earns 0 and Skipped counts in the denominator.
  - `VerdictBands.WeightedScore` excludes Skipped and gives Warning half credit.
  - `GuidedCheckViewModel.cs:752`: Red when score < **45**, while `VerdictBands.PoorMin` = **40** (ShopCheckout shows "Poor"/amber for 40–44, Guided shows Red). The low-score Red is also skipped whenever a battery issue exists (`&& !hasFixableBatteryIssue`).
- **Impact:** 8 Passed + 2 Skipped shows 100 on screen and 80 in History. A session with score 42 is amber in Shop Checkout and red in GuidedCheck.
- **Fix:** route every path through `VerdictBands.WeightedScore` plus `GetBand`. Drop the 45 constant. Fold into the P1-01 refactor.

### P3-12 · Storage: a known SATA bus is ignored unless MediaType is 4/5
- **Where:** `StorageTestService.cs:757-796` (`DetectDriveType`). `busType == 11` → "SATA SSD" is honored **only inside** `msftMediaType == 4 || 5`. When `MSFT_PhysicalDisk.MediaType` is 0 (Unspecified, common on older SATA drives and some OEM firmware), execution falls through to `IsNvmeByModelName` (`:712-741`), whose broad substrings (`"HFS"`, `"PM8"`, `"PCIE"`, and the "NV"+digit rule) can override the confirmed SATA bus. A SATA drive classified as NVMe is then graded against NVMe thresholds ("Slow" < 600 MB/s), which is the exact symptom the brief warns about.
- **Fix:** move `if (busType == 11) return spindle/HDD check ? "HDD" : "SATA SSD";` next to the BusType 17/7 checks at the top, so the name heuristics only run when BusType is unknown.

### P3-13 · Concurrency: AntiFake and License scans can't be cancelled on navigation
- **Where:** `AntiFakeViewModel.cs:60-72` (no token). `MainViewModel.CleanupCurrentView` has no AntiFake/License branch. `ConnectivityView.xaml.cs:21-23` re-scans on every new view instance when the machine has no radios (WinPE).
- **Fix:** add a CTS to these VMs plus `Deactivate()`. Guard Connectivity with a VM-level `HasScannedOnce` flag.

### P3-14 · AntiFake: a VM is reported as "spoofing, High risk"
- **Where:** `AntiFakeService.cs:246-255`. High maps to Failed (`AntiFakeViewModel.cs:80-82`), which makes ShopCheckout Critical.
- **Fix:** report a VM as "results not valid for a physical purchase" (Insufficient verdict), not as hardware fraud.

### P3-15 · Security hygiene: `gh` resolved by bare name; "starred" recorded without confirmation
- **Where:** `GitHubStarService.cs:99` (`FileName = "gh"`, constant args, so no injection). `CreateProcess` searches the app and current directory first, which is a binary-planting risk on shared USB media. `:62-63` sets `HasStarredRepo = true` after only opening the browser.
- **Fix:** resolve `gh.exe` from `PATH` explicitly (skipping CWD), and mark starred only on the `gh` success path.

### P3-16 · Display: unknown panel type is labeled "LCD"
- **Where:** `DisplayTestViewModel.cs:289-290` → `"LCD (BOE)"`. Correct for the EliteBook, but an OLED panel with an unknown EDID type would also be called LCD.
- **Fix:** `"Panel (BOE)"` / `"Tấm nền (BOE)"`, localized.

### P3-17 · Build: the test project doesn't compile on macOS/Linux
- **Where:** `LaptopTesterPro.Core.csproj:42-52` swaps in `GpuBenchmarkService.Unix.cs`, which lacks `internal static int RankAdapter(...)` used by `GpuBenchmarkServiceTests.cs:14-17` (4× CS0117). Windows builds aren't affected.
- **Fix:** move `RankAdapter` (pure logic) into a shared partial file compiled on all OSes.

### P3-18 · Architecture: dead registrations and APIs
- `IEvaluationService` is registered (`ServiceCollectionExtensions.cs:84`) but never resolved. `ExpertAdvisorService.AnalyzeDisplay` has no callers. The `ApplyCriticalFloorCap` wrappers in `EvaluationService`/`QuickTestScoreEngine` are never called. This makes it unclear which code is the "single source of truth" and contributed to P1-01.

### P3-19 · Settings: DPAPI failure turns the encrypted blob into the API key
- **Where:** `SettingsService.cs:440-459` (`UnprotectToken`). `DataProtectionScope.CurrentUser`; on any exception it returns `stored`, which is the `dpapi:`-prefixed ciphertext.
- **Impact:** portable USB use is a core scenario. Settings saved on machine A and opened on machine B or in WinPE can't be decrypted, and the ciphertext is then sent as the AI-advisor token, giving opaque auth failures instead of "please re-enter your key".
- **Fix:** return `""` plus a `TokenUnavailable` flag on failure, and prompt the user to re-enter the key.

### P3-20 · Reports: verdict colors fail WCAG AA as text on white
- **Where:** `VerdictBands.cs:17-19` colors used as text: `ReportService.Quick.cs:389,394` (`.score` 20px bold, `.verdict` **18px** bold). White text on them: `ReportService.Buyer.cs:56`.
- **Measured contrast vs white:** `#16A34A` 3.30:1, `#C9862A` **3.03:1**, `#DC5A5A` 3.71:1. 18px bold is below the "large text" bar (18.66px bold), so 4.5:1 applies and all three fail. That matters on printed or low-quality shop screens.
- **Fix:** use darker report-only tokens (e.g. `#15803D`, `#A16207`, `#B91C1C`, all ≥ 4.5:1).

### P3-21 · Window: custom `WM_GETMINMAXINFO` hook may bypass `MinWidth/MinHeight` (PLAUSIBLE, needs Windows check)
- **Where:** `MainWindow.xaml.cs:520-542`. The hook sets `handled = true` and fills only `ptMaxPosition/ptMaxSize`, never `ptMinTrackSize`. If this hook runs before WPF's own `Window` min/max handler (hook order is LIFO), the OS no longer enforces 640×360 and the window can be dragged smaller with content clipped. `ClampToWorkArea` (`:178-199`) also uses `SystemParameters.WorkArea`, which is primary-monitor only.
- **Fix:** set `mmi.ptMinTrackSize` from `MinWidth/MinHeight × DPI`, or leave `handled = false` after editing the struct. Use `MonitorFromWindow` for the initial clamp as well.

---

## 3. Top 5 quick wins (ROI for buyers and technicians)

1. **One verdict function** (P1-01 + P2-11). Battery becomes "fixable major" in `VerdictBands`, and every screen and export calls it. Removes the most damaging inconsistency in about 1 day.
2. **Time-confirmed abnormal battery** (P1-02). A 3-sample, 60 s debounce plus charge-rate check. Stops false "faulty battery" on flat-but-healthy packs.
3. **Code-class driver advice** (P2-09). Two advice strings and a code table. Stops reassuring buyers about Code 43 hardware faults.
4. **Re-localize on language change** (P2-04 + P2-05). A base class plus moving ~10 Core strings to keys. Fixes mixed-language screens and reports.
5. **Auto-Fit cleanup** (P2-07). Density from effective size, `Ideal` text under scale, no stacked font scale. Sharper text at 125 %/150 % and on 4K.

---

## 4. Verification log

Environment: macOS 26 (Darwin 25.6), .NET SDK 10.0.400 (only SDK installed), no PowerShell, no Windows runtime.

| Command | Result |
|---|---|
| `scripts/validate-localization.ps1` | **Not run** (no `pwsh`). Equivalent check done with grep/comm: XAML `Strings.en` vs `Strings.vi` keys: 0 missing either way. `LocalizationData.En` vs `.Vi`: 3,188 keys, 0 missing either way, 0 duplicates. |
| `dotnet build src/LaptopTesterPro.sln -c Release` (cross-targeting, `EnableWindowsTargeting=true`) | `LaptopTesterPro.Core` ✅, `LaptopTesterPro.UI` (`LaptopTester-v5.0.0.dll`) ✅, 0 warnings. `LaptopTesterPro.Tests` ❌ 4× CS0117 `RankAdapter` (macOS-only, see P3-17). Exit 1. |
| `dotnet test … !~MainWindowAutomation` | **Not run.** `net8.0-windows` WPF tests need Windows. |
| `dotnet test … ~MainWindowAutomation` | **Not run** (Windows/UIA only). |
| `LaptopTester-v5.0.0.exe --winpe-selftest` | **Not run** (Windows executable). |
| Visual inspection of views / themes | **Not done.** Pillar 1/2 findings come from code (XAML, layout math), not screenshots. |

Test inventory (static count): 158 test files, 1,005 `[Fact]/[Theory]`, 999 `[InlineData]`. That is consistent with the ~1,892 executed cases stated in the brief, though I couldn't run them. 21 files read `.xaml` source as text (e.g. `V61UxPolishTests`, `UI/ThemeResourceTests`, `UI/ResponsiveViewportTests`). Those are brittle to formatting-only edits. **Missing coverage:** no test runs a single fixture through ShopCheckout, GuidedCheck, ReportViewModel, ReportService (PDF/HTML/Buyer), TestSessionReportMapper and QuickTestScoreEngine and asserts the same band, which is exactly what would have caught P1-01.

**To finish verification on Windows:** run commands 1–5 from the brief, then reproduce P1-01 (GuidedCheck on a machine on AC at 0 %, export PDF, compare) and P2-03 (start a scan, switch to Settings, come back, toggle the language).
