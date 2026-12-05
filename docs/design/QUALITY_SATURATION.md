# Quality phase — saturation declaration

**Date**: 2026-08-03  
**Branch**: `main`  
**Conclusion**: **Quality work is saturated for product ROI.** Further gains need real-device fleet data or product features, not more shell refactors.

## What was saturated

### Scan speed
| Layer | Status |
|-------|--------|
| Full hardware report | 6 subsystems parallel |
| System / RAM / Storage / Battery WMI | Parallel + projected columns |
| WMI provider hang | 12s timeout, fail-soft |
| Battery detail | 5 parallel projected queries |
| Battery drain/stress wattage | 5s throttle + 30s capacity cache |
| SMART temp LHM | Storage-only, sticky fail, 8s cache |
| USB device list | Projected columns + USB filter (not full PnP) |
| Storage speed | Diskspd preferred on target volume |

### Accuracy
| Item | Status |
|------|--------|
| Battery cycle on hardware scan | Fixed (was always 0) |
| Battery health multi-source | Design/full from root\WMI |
| WiFi Mbps sample | Longer window, larger upload, no header-add bug |
| Storage classification | MSFT_PhysicalDisk + Diskspd when present |
| Buyer privacy | Always mask serial |

### Report export
| Item | Status |
|------|--------|
| PDF/HTML on thread pool | Yes |
| Branding logo cache | Lazy static |
| PDF detail truncation | 220 chars (large SMART dumps) |
| Static VI name map | No per-row Dictionary alloc |
| QuestPDF arm64 CI | Fail-soft license init |

### UX (prior)
| Item | Status |
|------|--------|
| Shell navigation / empty / palette / theme | P0–P2 saturated |
| Test screen kit | P3 applied to key views |

## Explicitly **not** worth more code without fleet metrics

1. **PDF micro-layout** (QuestPDF) — layout is already simple; gain &lt; noise without profiling on shop hardware.  
2. **WiFi absolute Mbps calibration** — ISP/CDN variance dominates; needs field A/B.  
3. **Every residual `SELECT *`** in rare paths (USB events, stress brightness) — low frequency.  
4. **More parallel WMI** under a single COM apartment — may **slow** on some machines (contention).  
5. **Diskspd always** — optional binary; fallback path is intentional.

## How to re-open quality work

Only if measured regressions appear:

- Full scan p95 &gt; target on shop PC  
- Crash rate / hung WMI rate  
- Buyer report privacy incident  
- Battery cycle still 0 on OEM that exposes `BatteryCycleCount`

Then profile first (`Stopwatch` around `GetFullReportAsync` / export), do **not** spray more `WhenAll` blindly.

## Recommended next product focus

- Release **v3.8.4** tag + notes  
- Shop Checkout real-world timing  
- Feature work (checkout verdict, AI advice quality)  
- Or CI arm64 QuestPDF RID if publishing to ARM Windows  
