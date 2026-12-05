# Laptopia — Design System

Source of truth for layout, color, type, and component chrome.  
Tokens live in `src/app/globals.css` (`@theme inline`, `:root`, `.dark`).

Product default locale: **`vi`**. UI must stay readable when Vietnamese labels run longer than English.

---

## 1. Layout shell

| Token / pattern | Value | Role |
|-----------------|--------|------|
| Shell max width | `max-w-6xl` (72rem / **1152px**) | Navbar, footer, home sections, tools/tests grids |
| Page gutters | `px-5 sm:px-8` (20px → 32px) | Horizontal padding inside the shell |
| Static / legal pages | `max-w-3xl` + same gutters | `StaticInfoPage` prose column |
| Header height | `h-16` (64px) | Sticky navbar |

### Centering

```
mx-auto max-w-6xl px-5 sm:px-8
```

Content is **centered** with equal margin on wide screens. Do not full-bleed marketing sections past `max-w-6xl` unless intentionally edge-to-edge (rare).

---

## 2. Brand color

One brand emerald — same as desktop `Theme.Colors.xaml`. Not Spotify `#1DB954`, not mint `#00d992`.

| Token | Hex | Use |
|-------|-----|-----|
| `--color-brand-600` / accent | **`#16A34A`** | Primary brand, both themes, rings, CTAs |
| `--color-brand-500` | `#22C55E` | Hover / lighter accent |
| `--color-brand-700` | `#15803D` | Pressed / text on tinted brand surfaces |
| `--color-brand-50` / `100` | `#f0fdf4` / `#d1fae5` | Soft brand backgrounds |

**Contrast note:** solid brand CTAs use **white** text on `#16A34A` (desktop `TextOnAccent`). Success is quieter `#3D9B6A` so pass ≠ CTA.

Status palette (also in `@theme`):

| Role | Hex | Notes |
|------|-----|--------|
| Accent | `#16A34A` | Action only |
| OK / Success | `#3D9B6A` | Pass / healthy — never the same as Accent |
| Warn | `#F59E0B` | Caution, partial evidence |
| Bad | `#EF4444` | Fail / error |

---

## 3. Light / dark strategy

- Strategy: **`class` on `<html>`** — `document.documentElement.classList` toggles `dark`.
- Storage key: **`localStorage.theme`** (`"light"` \| `"dark"`).
- Fallback when unset: `prefers-color-scheme`.
- FOUC guard: blocking inline script in `src/app/layout.tsx` applies `dark` before paint (`suppressHydrationWarning` on `<html>`).
- Tailwind: `@custom-variant dark (&:is(.dark *));`
- Interior chrome uses the same tokens as the shell. Do not introduce a second `app-light` surface language.

| Surface | Light | Dark |
|---------|--------|------|
| `--background` | `#F4F6F5` | `#121212` |
| `--foreground` | `#0F1A14` | `#ffffff` |
| `--card` | `#ffffff` | `#181818` |
| `--border` | `#D5DDD8` | `#282828` |
| `--accent` / brand | `#16A34A` | `#16A34A` |
| Muted text | `#52605A` | `#B3B3B3` |
| `theme-color` | `#F4F6F5` | `#121212` (follows the class theme, not a hard-coded dark meta) |

---

## 4. Typography

| Role | Guidance |
|------|----------|
| Sans / UI | Inter stack via `--font-sans` / `--font-inter` |
| Mono | JetBrains Mono for codes, package ids, tabular data |
| Body | ~15–17px UI; relaxed leading on marketing (`leading-relaxed`) |
| Display / H1 | Hero clamp ~44px → 72px; `font-extrabold` / tight leading |
| Section titles | ~15–17px semibold + optional uppercase kickers (`tracking-widest`) |
| Numerals | `.tnum` (`font-variant-numeric: tabular-nums`) for scores, Mbps, prices |

Prefer semantic Tailwind size steps over one-off `11px` when possible. Keep primary nav/CTA labels single-line on desktop.

---

## 5. Spacing & radius

Informal **8-pt** rhythm (multiples of 4/8):

| Use | Typical classes |
|-----|-----------------|
| Control gap | `gap-1.5` / `gap-2` (6–8px) |
| Card padding | `p-5` / `p-6` (20–24px) |
| Section vertical | `mt-16`–`mt-24`, `py-10`–`py-14` |
| Shell gutters | 20 / 32px (`px-5 sm:px-8`) |

Radius tokens (`@theme`):

| Token | px |
|-------|-----|
| `sm` | 4 |
| `md` | 8 |
| `lg` | 12 |
| `xl` / `2xl` | 16 / 20 |
| Full CTAs | `rounded-full` on primary nav buttons |

Cards use **8px** radius (desktop Card). Avoid 12/14/20 and the retired `.cyber-glass-*` names.

---

## 6. Interaction / a11y floors

- Touch / click targets: **`min-h-11`** (44px) on nav links, footer links, theme/lang toggles, primary CTAs.
- Icon-only controls: **`min-h-11 min-w-11`**.
- Brand mark: use the WPF source shape (flat `#009846` tile + white laptop outline) through `/laptopia-mark.svg`; favicon, Apple icon and PWA PNGs must match it.
- Product/test icons: use `Icon` from `src/components/shared/icons.tsx`, **1.6px** rounded outline strokes, and `.app-icon-tile` for the WPF-parity **44×44px / 8px radius** tile. Lucide icons inherit the same stroke weight globally.
- Focus: `focus-visible:ring-2 focus-visible:ring-brand-500` (+ offset; dark offset uses near-black surfaces).
- Skip link: `.skip-link` in `globals.css` (visible on focus).
- Motion: respect `prefers-reduced-motion` (global reduce in CSS).
- Prefer `transform` / `opacity` for entrance animations (`.anim-fade-up`, etc.).

---

## 7. Component mapping

| Component | Path | Layout / notes |
|-----------|------|----------------|
| **Navbar** | `src/components/layout/Navbar.tsx` | `max-w-6xl px-5 sm:px-8`; sticky; `BrandMark` + wordmark; theme + locale |
| **Footer** | `src/components/layout/Footer.tsx` | Same shell; legal/tools links; `BrandMark` |
| **BrandMark** | `src/components/layout/BrandMark.tsx` | `/laptopia-mark.svg`, synced with the WPF app mark |
| **MainThemeWrapper** | `src/components/layout/MainThemeWrapper.tsx` | `#main-content` scroll host; theme is `<html>.dark` only |
| **StaticInfoPage** | `src/components/shared/StaticInfoPage.tsx` | `max-w-3xl` prose shell |
| **HeroSection** | `src/components/shared/HeroSection.tsx` | Shell + mesh gradient |
| **HowItWorksSection** | `src/components/shared/HowItWorksSection.tsx` | Optional shell steps (not mounted on the streamlined home) |
| **TrustSection** | `src/components/shared/TrustSection.tsx` | Optional shell trust cards (not mounted on the streamlined home) |
| **TestsGrid** | `src/components/shared/TestsGrid.tsx` | Shell + bento cards |
| **IntentHub** | `src/components/shared/IntentHub.tsx` | Buyer/seller handover after screening |
| **FaqSection** | `src/components/shared/FaqSection.tsx` | On-page FAQ; copy from `faqContent.ts` |
| **ui-primitives** | `src/components/shared/ui-primitives.tsx` | Buttons, badges, score ring, permission dialog |
| **DisclaimerBox** | `src/components/shared/DisclaimerBox.tsx` | Screening honesty callouts |

Home composition: Hero → Tests → FAQ. Keep the path to a test visible in the first viewport; fold supporting guidance and trust signals into compact hero facts instead of stacking introductory sections.

---

## 8. Utility classes (globals)

| Class | Purpose |
|-------|---------|
| `.bento-card` | Card surface + hover lift |
| `.mesh-gradient-bg` | Hero atmospheric blur |
| `.skeleton` / `.pulse-dot` | Loading / live status |
| `.tnum` | Tabular numbers |
| `.input-test-area` | Keyboard/touchpad test surface (no native callout) |
| `.app-icon-tile` | WPF-parity 44px emerald icon tile |

---

## 9. Change control

1. Update **this file** when layout philosophy or brand tokens change.
2. Mirror token changes in `src/app/globals.css`.
3. Prefer shell classes (`max-w-6xl px-5 sm:px-8`) over new one-off max-widths.
4. Keep screening copy honest per `docs/diagnostics-protocol.md` — design must not imply lab certification.

Last updated: 2026-08-17
