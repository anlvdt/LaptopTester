# UX Research & Enhancement — LaptopTesterPro

**Date**: 2026-08-03  
**Version baseline**: v3.8.3 (`main` @ `42cdec8`)  
**Stack**: WPF · .NET 8 · MVVM · Spotify-inspired dark theme · VI/EN i18n  

---

## 1. Product context

LaptopTesterPro is a **professional laptop diagnostic tool** for:

| Persona | Primary job-to-be-done | Success metric |
|---------|------------------------|----------------|
| **Shop tech** | Checkout used laptops fast, produce buyer-safe report | Time-to-verdict &lt; 15 min, few clicks |
| **Buyer of used laptop** | Detect fake specs / weak battery before paying | Clear pass/fail + risk bullets |
| **Seller** | Prove quality with branded PDF/HTML | One-click export, serial/MAC mask |
| **Power user / hobbyist** | Deep hardware tests (storage, thermal, devices) | Discoverability without overwhelm |

Core flows already shipped: **Shop Checkout** (4-step wizard), **Quick Test**, **Workflows**, **Hardware/Device hubs**, **Reports**, **History**.

---

## 2. Research method

1. Codebase audit of `Views/*.xaml`, `Theme.xaml`, `MainWindow`, navigation, localization.  
2. Existing `docs/AUDIT_REPORT_UI_UX.md` (2026-01, score ~8/10 visual, 6/10 a11y).  
3. Heuristic evaluation (Nielsen) + diagnostic-tool patterns (HWiNFO / CrystalDiskInfo / shop SOPs).  
4. Gap analysis vs goals: **speed-to-action**, **orientation**, **empty states**, **feedback**, **accessibility**.

---

## 3. Heuristic findings (priority)

| # | Heuristic | Finding | Severity |
|---|-----------|---------|----------|
| H1 | Visibility of system status | Dashboard shows specs but weak “what should I do next?” after load | High |
| H2 | Match real world | Shop Checkout is strong; Home still marketing-heavy for shop floor | High |
| H3 | User control | Back + F-keys exist; content transition only on first load | Medium |
| H4 | Consistency | Theme tokens good; some hardcoded labels (Model/CPU/…) on Dashboard | Medium |
| H5 | Error prevention | Shop Checkout binding fixes (3.8.3) good | Low |
| H6 | Recognition vs recall | 8 quick actions without priority hierarchy beyond primary CTA | Medium |
| H7 | Flexibility | Keyboard shortcuts F1–F7; not surface-hinted on chrome | Medium |
| H8 | Aesthetic minimalism | Dense but clean; Home needs scroll on small heights | Medium |
| H9 | Help / recovery | History empty state has no CTA | High |
| H10 | Accessibility | Many AutomationProperties added; Border-as-button still on History rows | Medium |

---

## 4. Journey maps (compressed)

### Shop checkout (primary)

```
Open app → Home → Checkout máy → Context → Scan → Verdict → Export → History
```

**Friction**: Home competes with 8 equal quick tiles; no scan-status chip; first-time users may open marketing panel instead of Checkout.

### Empty history (secondary)

```
Nav History → “No history” → ???
```

**Friction**: Dead end — no button to start a test.

### Navigation feedback

```
Switch tab → view swaps instantly
```

**Friction**: Fade only on `Loaded` of ContentControl (once), so later navigations feel abrupt.

---

## 5. Competitive / domain patterns

| Pattern | Why it matters | App today |
|---------|----------------|-----------|
| **Primary CTA above the fold** | Shop PCs need one obvious path | Shop Checkout CTA ✅ |
| **Status strip** | “Scanned / Not scanned / Last verdict” | Partial (specs only) |
| **Empty state + next action** | Prevents abandonment | History missing CTA |
| **Progressive disclosure** | 17+ tests → hubs/workflows | ✅ Hubs |
| **Keyboard power user** | Floor techs use keyboard | F-keys ✅, low visibility |
| **Instant visual feedback** | Page change animation | Broken on re-nav |

---

## 6. Design principles (for this product)

1. **Job first, brand second** — Home answers “start checkout / scan / quick test” before product pitch.  
2. **One primary action per surface** — Shop Checkout remains primary; Quick Test secondary.  
3. **Never strand the user** — every empty state has a CTA.  
4. **Tokens only** — no raw hex in chrome (except brand payment colors).  
5. **Localize every label** — including Model/OS/CPU.  
6. **Motion for orientation** — short fade on *every* page change (≤150ms).  
7. **Accessible by default** — focus ring, AutomationProperties, 44px targets.

---

## 7. Implementation plan (this iteration)

### P0 — shipped

| ID | Change | Status |
|----|--------|--------|
| UX-01 | Design primitives: EmptyState, StatusChip, MetricLabel, RecommendCard | ✅ |
| UX-02 | Dashboard: localize metrics, ScrollViewer, recommended path, scan status | ✅ |
| UX-03 | History empty state + CTA | ✅ |
| UX-04 | Content fade on every navigation | ✅ |
| UX-05 | Status bar + shortcut discovery | ✅ |
| UX-06 | Free badge theme token | ✅ |

### P1 — shipped (saturation pass)

| ID | Change | Status |
|----|--------|--------|
| UX-07 | **Ctrl+K command palette** (search all destinations) | ✅ |
| UX-08 | **Breadcrumb** `Hub › Page` in status bar | ✅ |
| UX-09 | **Dashboard skeleton** while `IsLoading` | ✅ |
| UX-10 | **Responsive nav** icon-only under 1180px | ✅ |
| UX-11 | History filter-empty state + clear filters | ✅ |
| UX-12 | Report empty state + CTAs | ✅ |
| UX-13 | Hub a11y: TabStop + AutomationProperties + Ctrl+K hint | ✅ |
| UX-14 | Theme: CommandPalette*, ClickableCardButton | ✅ |

### P2 — shipped (v3.8.4)

| ID | Change | Status |
|----|--------|--------|
| UX-15 | Theme Dark / Light / System + LightTheme brush parity | ✅ |
| UX-16 | High-contrast boost when Windows HighContrast is on | ✅ |
| UX-17 | What's New dialog after version bump | ✅ |
| UX-18 | Onboarding persona shop vs buyer → landing path | ✅ |
| UX-19 | Command palette Recent destinations | ✅ |

### Residual backlog

- Hub cards Border→Button (nested button constraint with Delete actions)
- Palette favorites / pinned
- Full visual QA of every diagnostic screen in Light theme

---

## 8. Success metrics

| Metric | Baseline (qualitative) | Target |
|--------|------------------------|--------|
| Time to first productive action (shop) | ~30–60s (discover CTA) | &lt; 15s |
| History empty bounce | High (no CTA) | CTA click available |
| Perceived navigation smoothness | Abrupt | 150ms fade every switch |
| Localization completeness (Dashboard chrome) | Hardcoded EN labels | 100% VI/EN |

---

## 9. Risks

- Extra Home content increases vertical scroll — mitigated with `ScrollViewer`.  
- Status bar reduces content height slightly (~28px) — acceptable on 800px+ windows.  
- Animation must not block input or leave Opacity=0 on error — use short duration + complete to 1.0.

---

## 10. References (internal)

- `docs/AUDIT_REPORT_UI_UX.md`  
- `docs/design/SHOP_CHECKOUT_V36.md`  
- `src/LaptopTesterPro.UI/Styles/Theme.xaml`  
- Nielsen Norman Group: 10 usability heuristics  
- Windows App Design / Fluent focus visuals (partially applied)  
