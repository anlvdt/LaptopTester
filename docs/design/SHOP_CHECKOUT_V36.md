# Design Spec: Shop Checkout Flow (v3.6)

**Status:** PR1–PR5 implemented (service + wizard UI + Dashboard/Workflow entry + buyer export + History `SourceType=ShopCheckout`). Optional later: Ctrl+Shift+C, dedicated buyer PDF layout.  
**Product:** LaptopTester Pro (WPF)  
**Audience:** Cửa hàng / KTV mua–bán laptop cũ  
**Goal:** Rút ngắn đường **cắm máy → PDF cho khách** còn ~3–5 phút thao tác có hướng dẫn, verdict thống nhất, export buyer-safe mặc định.

---

## 1. Problem

Hiện tại shop phải tự ghép:

1. Chọn workflow / QuickTest / hub rời  
2. Chạy nhiều màn (Hardware, Battery, AntiFake, Driver, Startup…)  
3. Vào Report, bật mask, chọn buyer template, export  

→ Mất thời gian, quên bước, report không đồng nhất, feature v3.5.1 (Driver/Startup/Buyer) dễ bỏ sót.

## 2. Success metrics

| Metric | Target |
|--------|--------|
| Clicks từ Dashboard → PDF khách (happy path) | ≤ 6 primary actions |
| Thời gian thao tác (không tính chờ WMI/test pin dài) | ≤ 3 phút guided |
| % session dùng mask serial khi export buyer | ≥ 90% (default ON trong flow) |
| % shop flow hoàn tất (có file export) | đo được qua History flag `Source=ShopCheckout` |

## 3. User story

> Là KTV cửa hàng, tôi muốn **một quy trình “Checkout máy”**: app tự chạy các check cần thiết, hiện **1 verdict**, rồi **xuất PDF 1 trang cho khách** (đã che serial), để tôi in/gửi Zalo ngay.

## 4. Entry points

| Entry | Behavior |
|-------|----------|
| Dashboard CTA **“Checkout máy”** (primary, cạnh QuickTest) | Start flow mới |
| Workflow selection card **“Shop Checkout”** | Same flow |
| Keyboard `Ctrl+Shift+C` (optional) | Start flow |

**Non-goals v3.6:** không thay toàn bộ workflow engine; không bắt buộc admin rights; không auto-upload cloud.

## 5. Flow (happy path)

```
[Start]
   │
   ▼
① Context (30s) ── máy đang bán / đang mua?  (optional radio, default "Đang bán")
   │                 + ghi chú ngắn (SKU / biển số máy)
   ▼
② Auto-run suite (progress list)
   │  • Hardware scan (cached if fresh < 10 min)
   │  • Anti-Fake (quick)
   │  • Driver Health
   │  • Startup Audit
   │  • Battery health snapshot (no full drain)
   │  • Stability glance (optional, skip if no admin / fail soft)
   ▼
③ Verdict screen (single page)
   │  Overall score 0–100 + band (Healthy/Fair/Poor/Critical)
   │  3–5 bullet risks (from drivers, startup med, battery wear, antifake)
   │  Expandable detail sections
   ▼
④ Export for buyer
   │  Template: Buyer one-page (default)
   │  Mask serial/MAC: ON (default; toggle visible)
   │  Format: PDF (default) / HTML
   │  [Xuất & mở folder]  [Lưu History]
   ▼
[Done] → History entry + optional “Checkout máy khác”
```

### Cancel / back
- Cancel mid-suite: confirm dialog; partial results kept for Verdict if ≥1 module done.  
- Back from Verdict → re-run suite (not silent stale).

## 6. Information architecture

### New screens (minimal)

| Screen | Type | Notes |
|--------|------|-------|
| `ShopCheckoutView` | Wizard host | Steps 1–4 in one ContentControl |
| Reuse | Existing VMs/services | DriverHealth, Startup, AntiFake, Battery, Hardware, Report |

### Navigation
- Not a main tab; pushed like QuickTest (history stack).  
- Title bar: “Shop Checkout” + step indicator `2/4`.

## 7. Visual / UX

### Step chrome
- Top: linear steps (Context · Scan · Verdict · Export) with checkmarks.  
- Body: single column, large primary button bottom-right (shop floor).  
- Min primary button height **44px**.

### Verdict screen (hero)
```
┌─────────────────────────────────────────────┐
│  OVERALL   78   Fair          [color band]  │
│  ████████████░░░░  risks: 2 drivers, bat 82%│
│                                             │
│  • Driver: Broken Webcam (code 28)          │
│  • Startup: Medium — unknown in Temp        │
│  • Battery: Good (82%, 312 cycles)          │
│                                             │
│  [Xem chi tiết]          [Xuất cho khách →] │
└─────────────────────────────────────────────┘
```

### Score color (token only — no hex in VM)
| Band | Score | Brush key |
|------|-------|-----------|
| Healthy/Good | ≥ 80 | `Success` |
| Fair | 60–79 | `WarningLight` |
| Poor | 40–59 | `Warning` |
| Critical | &lt; 40 | `Error` |

Composite score (v1 heuristic, documented in code):
```
score = weighted avg(
  hardware_ok ? 100 : 70,      // presence of CPU/RAM/GPU
  antifake_score,
  driver_health_score,
  startup_health_score,
  battery_health_percent ?? 70
)
```
Weights: Driver 0.25, Startup 0.15, Battery 0.25, AntiFake 0.25, Hardware 0.10.

## 8. Data model (Core)

```csharp
public record ShopCheckoutSession(
    string SessionId,
    DateTime StartedAt,
    string Mode, // Sell | Buy
    string? Note,
    DriverHealthReport? Drivers,
    StartupAuditReport? Startup,
    AntiFakeReport? AntiFake,
    BatteryInfo? Battery,
    HardwareReport? Hardware,
    int OverallScore,
    string VerdictBand,
    IReadOnlyList<string> RiskBullets
);

public interface IShopCheckoutService
{
    Task<ShopCheckoutSession> RunAsync(
        IProgress<ShopCheckoutProgress> progress,
        CancellationToken ct);
}
```

History: store `SessionId`, `OverallScore`, `ExportPath`, `Masked=true`.

## 9. Export rules

| Setting | Shop Checkout default | Global Settings default |
|---------|----------------------|-------------------------|
| Buyer template | ON | unchanged |
| Mask serial/MAC | ON | still OFF for shop full reports |
| Watermark | Free/Trial rules unchanged | unchanged |

Files: `LaptopTester-Buyer-{Model}-{yyyyMMdd-HHmm}.pdf`

## 10. Localization

Keys under `shopCheckout.*` in **both** `LocalizationData` and `Strings.*.xaml` (or single pipeline if ready).  
VI-first copy, short verbs: “Bắt đầu”, “Đang quét driver…”, “Xuất cho khách”.

## 11. Accessibility

- Step list as focusable buttons/tabs.  
- Progress live region when module completes.  
- Primary actions `AutomationProperties.Name`.  
- No Border-only click for primary path (use Button).

## 12. Feature gate

| Tier | Behavior |
|------|----------|
| Free | Run suite; export watermark; buyer template if already free-allowed |
| Trial / Pro | Full export |

Do not block suite scan on Free.

## 13. Implementation plan (PRs)

| PR | Scope | Est. |
|----|-------|------|
| **PR1** | `IShopCheckoutService` + score heuristic + unit tests | ✅ |
| **PR2** | `ShopCheckoutViewModel` + View (wizard shell, progress) | ✅ |
| **PR3** | Verdict UI + risk bullets aggregation | ✅ |
| **PR4** | Export step wired to ReportService buyer + mask | ✅ |
| **PR5** | Dashboard/Workflow entry + History source flag + i18n | ✅ |

**Depends on (done in P0):** Dashboard shortcuts, score color tokens, version badge trust.

## 14. Out of scope / later

- Full battery drain in checkout  
- Auto open Zalo/Email with attachment  
- Cloud sync of sessions  
- Command palette Ctrl+K (P2 UX audit)

## 15. Open questions

1. Composite score weights — confirm with shop pilots?  
2. Include Storage SMART quick check in suite v1?  
3. Should “Buy” mode force AntiFake required vs optional?

---

## 16. Acceptance criteria

- [ ] From Dashboard, user can finish Checkout → PDF without opening Hardware Hub  
- [ ] Mask ON by default in step 4; serial not full in exported PDF  
- [ ] Cancel mid-scan does not crash; shows partial verdict if possible  
- [ ] EN/VI strings complete  
- [ ] Unit tests for score bands and bullet aggregation  
- [ ] History shows session with score + export path  

**Owner:** Product + UI  
**Target release:** v3.6.0  
