# LaptopTester brand system

## Concept

**Laptop + verified pass** — a shop diagnostics tool that proves a machine is healthy.

| Element | Meaning |
|---------|---------|
| Emerald green `#22c55e → #16a34a` | Pass / healthy / trustworthy |
| Dark panel `#050505` | Windows Pro dark UI |
| Laptop silhouette | Product category |
| Checkmark | Test passed / anti-fake confidence |
| Rounded square mark | Modern Windows app tile |

**Do not** put version numbers or “PRO” badges inside the mark — version lives in UI chrome; PRO is a product tier, not the glyph.

## Files

| File | Use |
|------|-----|
| `logo-mark.svg` | Primary app mark (512) — preferred source of truth |
| `logo-mark-flat.svg` | Smaller/favicon, simpler paths |
| `logo-horizontal.svg` | Transparent lockup (marketing) |
| `logo-horizontal-dark.svg` | Lockup on dark plate |
| `renders/*.jpg` | Concept renders (not for production UI) |

## App / web wiring

| Target | File |
|--------|------|
| WPF assets | `src/LaptopTesterPro.UI/Assets/logo.svg`, `app-icon.svg`, `icon.svg` |
| Landing | `firebase/public/logo.svg`, `icon.svg`, `logo-horizontal.svg` |

## Export checklist (Windows)

```powershell
# From Assets/convert-icon.ps1 or ImageMagick:
# Generate multi-size .ico from logo-mark.svg for MainWindow Icon
magick convert brand/logo-mark.svg -define icon:auto-resize=256,128,64,48,32,16 src/LaptopTesterPro.UI/Assets/app-icon.ico
```

## Clear space

Keep ≥ 12% of mark width as empty margin around the icon in UI and print.

## Incorrect use

- Stretching, rotating, recoloring off-palette
- Adding drop shadows that compete with the check
- Placing the mark on mid-gray (use dark or pure white only)
