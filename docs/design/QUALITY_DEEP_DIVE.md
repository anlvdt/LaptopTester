# Quality deep dive — findings & fixes

**Date**: 2026-08-03  
**Commits**: post-P3 quality phase  

## 1. Bugs / resilience

| Finding | Fix |
|---------|-----|
| `WindowsWmiService` default path **rethrows** while scoped path **swallows** — inconsistent | Unified fail-soft: log + empty list (callers already handle empty) |
| Empty `catch { }` on RAM WMI | Log via `Debug.WriteLine` |
| Hung WMI provider freezes shop scan | `EnumerationOptions.Timeout = 12s` |

## 2. Scan speed

| Finding | Fix |
|---------|-----|
| `SELECT *` on Processor / DiskDrive / Video / ComputerSystem / BIOS | **Projected columns** only |
| `GetSystemInfoAsync` 4 queries sequential | Already parallel (prior commit) |
| `GetRamInfoAsync` modules then array sequential | **`Task.WhenAll`** |
| `GetStorageInfoAsync` Storage then Disk sequential | **`Task.WhenAll`** |
| `GetBatteryInfoAsync` 3 sequential + no cycle | **`Task.WhenAll`** 4 queries |
| `GetFullReportAsync` | Already `WhenAll` on 6 subsystems |

## 3. Accuracy

| Finding | Fix |
|---------|-----|
| Hardware scan battery **`CycleCount` always 0** | Read `BatteryCycleCount` from `root\WMI` |
| Health already uses root\WMI design/full | Kept + parallel |
| Buyer report always masks serial | Confirmed (`ReportService.Buyer`) |
| Shop Checkout mask default ON | Confirmed (`MaskSensitiveData = true`) |

## 4. Report

| Finding | Status |
|---------|--------|
| Buyer one-pager always privacy mask | OK |
| Shop Checkout PDF respects toggle; default mask ON | OK |
| Export perf (PDF gen) | Not changed this pass — next: measure `ExportToPdfAsync` |

## 5. Pass 2 (continued)

| Area | Change |
|------|--------|
| BatteryTestService.GetBatteryInfoAsync | 5 parallel projected WMI via `IWmiService`; no double Win32_Battery |
| SmartDataService LHM | Disable unused sensors; sticky init fail; **8s temp cache** |
| Report PDF export | Unified core path; mask+logo warm on thread pool; QuestPDF static init fail-soft (arm64 CI) |

## 6. Pass 3 (ordered backlog)

| Area | Change |
|------|--------|
| Battery drain/stress | WMI DischargeRate every **5s** (not 1s); full capacity cache **30s** |
| WiFi speed | Fixed Header Add bug; 8s download samples; 4MB upload; max of samples |
| Storage | Prefer Diskspd when present; file on **target drive**; `-c256M` pre-create |

## 7. Remaining backlog (quality)

1. Full PDF layout perf on large sessions (QuestPDF)  
2. WiFi field validation vs known ISP plan (manual fleet)

## Metrics to watch

- Full hardware scan wall-clock on shop laptop  
- Battery cycle non-zero rate on real hardware fleet  
- Crash rate / hung scan (timeout 12s)  
