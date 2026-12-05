# Quality phase plan (post-UX)

After UX P0–P3 shell/kit work, prioritize:

1. **Bugs** — crash.log, empty catch, flaky UI bindings  
2. **Scan speed** — Dashboard deferred scan, WMI batching, parallel where safe  
3. **Test accuracy** — Battery / SMART / WiFi / Storage speed (see `docs/AUDIT_REPORT_DETECTION_ACCURACY.md`)  
4. **Report** — buyer PDF completeness, privacy mask, branding, export perf  

## First scan targets (code)

| Area | Entry | Notes |
|------|--------|------|
| Hardware scan | `HardwareService`, `HardwareViewModel.ScanHardware` | Cost of full WMI vs lightweight strip |
| Dashboard | `DashboardViewModel.LoadDataAsync` | Already defers full scan — measure residual |
| SMART | `SmartDataService` | Accuracy medium on speed; health high |
| Battery | `BatteryTestService` | Multi-source already; cycle count OEM gaps |
| Report export | `ReportService*.cs` | PDF/HTML path, mask serial default for buyer |

## Success metrics

- Time to first Dashboard paint (shop PC)  
- Time to Shop Checkout suite complete  
- Battery health agreement with `powercfg /batteryreport` on sample fleet  
- Report export &lt; 3s for typical session  
- Zero unhandled UI crashes on happy path  
