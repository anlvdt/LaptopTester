# Audit toàn diện — LaptopTester (desktop + web + marketing)

**Ngày:** 2026-08-17  
**Phiên bản desktop:** 3.8.16  
**Web:** Laptopia / LaptopTester Web (đã chuyển vào `LaptopTesterPro/laptopia/`)  
**Phạm vi:** mọi view WPF, mọi service chấm điểm/phát hiện, mọi route web còn sống, landing Firebase, admin tools, brand.

Trạng thái: PR 1–3 đã implement 2026-08-17 (điểm số thống nhất + nhận diện emerald + Home POS). P0 tải xuống vẫn ⬜.

---

## 0. Việc đã làm trong phiên này

- Chuyển `/MyApps/laptopia` → `/MyApps/LaptopTesterPro/laptopia` (repo Git riêng, remote `anlvdt/laptopia`).
- Thêm `laptopia/` vào `.gitignore` của LaptopTesterPro — không vendor 2.5GB/`node_modules` vào repo WPF.
- `start-laptopia.sh` dùng đường dẫn tương đối `./laptopia`.
- Script `laptopia/video-tutorial/{build,assemble,capture,gen_omnivoice}` bỏ path `/Volumes/EXTERNAL/01_DEV_PROJECTS/MyApps/laptopia`.

GitNexus vẫn index Laptopia theo path cũ — cần `npx gitnexus analyze` lại trong `laptopia/` sau khi chuyển.

---

## 1. Điểm tổng

| Bề mặt | Điểm | Đọc nhanh |
|--------|------|-----------|
| Desktop UI visual | **6.5 / 10** | Token tốt, nhưng nhìn như Spotify clone + tile cầu vồng |
| Desktop UX shop-floor | **7.5 / 10** | Shop Checkout đúng việc; Home vẫn marketing |
| Desktop thuật toán | **5.5 / 10** | 4 máy chấm điểm độc lập; buyer checklist sai |
| Web UI (sau audit 08-16) | **7 / 10** | Token đã khớp desktop; test chrome vẫn slate/SaaS |
| Web thuật toán | **7 / 10** | P1–P5 08-16 phần lớn đúng; còn dual-formula + camera/mic |
| Marketing / conversion | **4 / 10** | Zip 3.8.16 404; screenshot v3.0 + icon bánh răng |
| Brand family (1 sản phẩm) | **5 / 10** | 4 tên: LaptopTester / Pro / Web / Laptopia |

**Kết luận:** Sản phẩm **đủ tính năng** để bán máy cũ. Cảm giác chưa “sang”: còn Spotify, emoji, vanity metric, glow. Nguy hiểm hơn cảm giác là **cùng một máy có thể ra 4 verdict khác nhau**.

---

## 2. Bản đồ sản phẩm

| Tên công khai | Vai trò | Host |
|---------------|---------|------|
| **LaptopTester** | Tên họ | `www.laptoptester.io.vn` |
| **LaptopTester Pro** | WPF Windows | GitHub `anlvdt/LaptopTester` |
| **LaptopTester Web** | Sàng lọc trình duyệt | `app.laptoptester.io.vn` |
| **Laptopia** | Tên cũ web | `laptopia.io.vn` → redirect |

Nên khóa 3 tên công khai (LaptopTester / Web / Pro). Giữ `laptopia` chỉ là tên folder/repo.

---

## 3. Desktop — UI / UX (mọi surface)

### Inventory ngắn

Chrome tốt: title bar, Ctrl+K, breadcrumb, compact nav, token dark/light, EmptyState trên History/Report.

Yếu: Home marketing, hub cầu vồng, emoji, Light theme chữ tối trên xanh, Settings còn ghi “Spotify Style / dark mode only”.

| Surface | Vấn đề chính |
|---------|----------------|
| MainWindow | Nav selected = viên xanh đặc (Spotify) |
| Dashboard | Vanity users/machines/tests + PartnerOffer + 3 CTA ngang MinHeight 32 |
| ShopCheckout | Surface tốt nhất; số bước dùng `TextPrimary` trên Accent (hỏng Light) |
| QuickTest | % 28px như bảng điểm; step circle cùng lỗi Light |
| Hardware/Device Hub | Icon box xanh/đỏ/tím/cam — “sến” nhất |
| Report | Trophy celebration; HTML fallback Arial `#ddd` |
| History | Ổn |
| Settings | Copy nói Light không tồn tại |
| Onboarding | Tip `💡📊📄⌨️` |
| Temperature | Vòng gradient tím→xanh |
| License / Hardware | ModernWpf leak |
| Compare | Empty không CTA |
| Workflow bar | Pass/Fail < 44px |
| Dialogs | Radius 12–14 + shadow nặng |
| PDF/HTML | Label cứng tiếng Việt; palette Tailwind không khớp token |

### P0 UI

1. **Hai hệ xanh.** Brand kit `#22c55e → #16A34A` + panel `#050505`. App dark `#1DB954` Spotify. Light đã dùng `#16A34A`. Comment `Theme.Colors.xaml` còn “SPOTIFY-INSPIRED”.
2. **Home không phải POS.** Community counters + banner đối tác + card “dành cho ai” nằm trên việc “Checkout máy”.
3. **Light: chữ trên accent sai.** Step number Shop/Quick dùng `TextPrimary` (`#0F1A14`) trên `#16A34A`.
4. **Màu trạng thái hardcode hex** trong ViewModel (`#10B981/#EF4444/#F59E0B`) — không đảo Light, không khớp token.
5. **Export fallback** `GenerateSimpleHtml` = Arial 1998. PDF/HTML title cứng VI.
6. **Settings** vẫn “Spotify Style / dark mode only” cạnh radio Dark/Light/System.

### P1 UI

- Hub rainbow tiles; Success ≡ Accent.
- Emoji advisor / pin (`✅ HIỆN ĐẠI`, `🔋`).
- Radius 3…999 (token nói 8).
- CTA Home 32px; workflow Pass/Fail padding 10,5.
- Compare empty không CTA.
- Loc cứng EN (Game CPU/GPU, AntiFake headers, License “Email”).
- Tên style `Dark*` / `Flat*` / `Kiro*`.

### Ngôn ngữ hình nên dùng

Instrument trước, brand sau. HWiNFO + Linear + POS cửa hàng — không landing SaaS.

- Dark surface: `#0B0D0C / #141816 / #181C1A` (bỏ Spotify `#121212`).
- **Một** accent `#16A34A` cả hai theme; Success riêng, dịu hơn.
- Nav selected: gạch dưới / vạch 1px (`TabNavSubtle`), không viên xanh đặc.
- Hub: ô 36px `Surface` + glyph đơn sắc; màu chỉ khi fail.
- Radius: 4 control / 6 chip / 8 card. Xóa 10/12/14/20.
- Type: title 18 semibold, body 13, verdict số tối đa 22.
- Home: 1 CTA 44px “Checkout máy”; metric cộng đồng + partner xuống Settings/About.
- Verdict: câu ngắn + vạch màu. Không emoji, không ALL CAPS.

---

## 4. Desktop — logic / thuật toán (mọi engine)

### 4 máy chấm điểm (P0 kiến trúc)

| Engine | Công thức | Band | Dùng ở |
|--------|-----------|------|--------|
| `QuickTestScoreEngine` | `100 − trừ` (skip = 0) | 100 / 80 / 50 + Fail → Không mua | Quick + PDF nhanh |
| `EvaluationService` | `earned / tested × 100` | cùng bảng 80/50 | **Chết trong UI** (chỉ DI + test) |
| `ReportService` / VM | % pass không trọng số | Fail bất kỳ / hoàn thành &lt;50 / pass &lt;80 | Báo cáo đầy đủ |
| `ShopCheckoutService` | 0.25+0.15+0.25+0.25+0.10, thiếu = **70** | 80 / 60 / 40 | Checkout cửa hàng |
| `BuyerChecklistService` | pass/15, **thiếu = đạt** | 90 / 70 / 50 | Mục buyer trên PDF |

Cùng một máy: Quick “Excellent 100” (bỏ pin), Report “Insufficient”, Shop “Healthy 70”, checklist “Đáng mua”.

### P0 logic — verdict sai có thể bán nhầm

1. Dual Quick vs Evaluation + running score 15 vs 100.
2. Buyer: test chưa chạy = **pass**.
3. Buyer AntiFake chỉ fail khi chuỗi `"High"` — **`Critical` vẫn pass**.
4. Buyer “panel swapped” tìm `Component == "Display"`; AntiFake ghi `"Panel: …"` — **không bao giờ khớp**.
5. SMART WMI đi tuần tự ≠ `DiskIndex` — có thể chấm nhầm ổ.
6. Shop fail-soft 70 khi module lỗi — giấu hỏng.

### P1 accuracy

- Battery prediction **đếm trùng** cycle (`health` đã chứa hao mòn + trừ thêm 0.2×cycles/500).
- `CalculateBatteryLifespan` bịa 100% khi design=0 (mâu thuẫn `BatteryHealthMath`).
- “Panel swap” = panel &gt; 8 năm, không phải đổi panel.
- VM/Hyper-V = High spoof.
- CPU name-check gần như vô hiệu (i7 ≥ 2 nhân).
- Game FPS / PassMark = tra tên, không đo; không dùng `BenchmarkService`.
- Loa: VU = `Random`/sine, không capture.
- Bluetooth “scan” = liệt kê PnP, RSSI cứng −65.
- Mic Quick SNR: noise floor cứng `0.002`.
- 55/100 điểm Quick là **tự khai** (display/kb/touch/loa/mic/cam).
- Charger 65 W = “Standard” — sai ultrabook 45 W.
- Valuation `condition` **không dùng**.
- NVMe detect `model.Contains("NV")`.
- Report HTML màu bỏ qua Failed nếu pass-rate ≥ 80.
- Shop Hardware score = CPU+RAM+GPU **tồn tại**, không phải chất lượng.

### Bài “test” không đo điều chúng tuyên bố

| Tuyên bố | Thực tế |
|----------|---------|
| Loa trái/phải | Animation giả |
| Bluetooth scan | PnP đã biết |
| Camera obstruction | API unused |
| Dead pixel | Mắt người |
| Shop hardware score | Non-null names |
| Game 60–100 FPS | Lookup tên |
| % Geekbench | Loop nội bộ vs bảng GB6 |
| RAM stress pass | ≤ 512 MB |
| Buyer panel nguyên bản | Matcher gãy |

### Một nguồn sự thật đề xuất

```
Hoàn thành < 50%     → Insufficient (xám)
Fail hạng mục tới hạn (battery/storage/keyboard/antifake, theo id) → DoNotBuy
100                  → Excellent
≥ 80                 → Good / Healthy
≥ 60                 → Fair
≥ 40                 → Poor
< 40                 → Critical / DoNotBuy
```

Một bảng `TestPoints` cho Quick + Report. Shop hoặc tái sử dụng, hoặc ghi rõ “heuristic bộ suite — không phải điểm Quick Test”. Skip **loại khỏi mẫu số**, không thưởng 100 vì bỏ pin. Module lỗi = exclude + renormalize, không gán 70.

---

## 5. Web (Laptopia) — UI + thuật toán

Audit 2026-08-16 **đúng phần lớn** token/theme/severity. `design.md` **lỗi thời** (còn `#00d992`, `app-light`, cyber-glass) — agent theo file này sẽ làm hỏng token.

### Route còn sống

`/`, `/test`, `/test/quick`, 8 test chi tiết, `/report`, `/tools/handover`, about/guide/contact/privacy/terms, `/api/health`.

### Đã gỡ (còn thư mục rỗng / i18n mồ côi)

advisor, software, settings, setup, game-compat, alternatives, deals, changelog + API affiliate/live/offers. Prototype `laptopia/project/*.jsx` và `laptopia-redesign.html` chết.

### Claim 08-16 vs code hôm nay

Đúng: D1–D7, V1–V4, V6, A1, A3, A4, A8, CI đa OS.  
Chưa xong: V5 44px, A2 dual formula, A5 Quick camera, A7 mic chi tiết, A6 cùng −4, `themeColor` luôn `#121212`.

### P1 web

1. Quick camera: `streamStable === false` chặn “All good” khi thiếu sáng (objective chỉ warn).
2. Touchpad chi tiết 40+15+15+15+15 vs Quick 40+20+20+20; scroll 120 vs 50.
3. Keyboard: Quick gồm numpad, chi tiết không.
4. Mic chi tiết: baseline 2s bắt đầu **trước** `getUserMedia`.
5. FAQ: “không gửi gì đi” vs network test Cloudflare + AdSense trên report.
6. Report “Xem mục cần kiểm tra” `scrollIntoView` trên `document` trong khi scroller là `#main-content`.

### P2 web

- Hai ngôn ngữ hình: home tokenized vs test `#0F172A` / `rounded-2xl` / blur.
- Mesh `#1ED760`, class `cyber-glass-*`, `gradient-text-blue`, pulse-dot, Sparkles.
- Touch target collapse `h-7`, reset `h-8`.
- i18n cứng trong IntentHub / presets / confirm reset.
- Handover = form dài, không wizard.
- Footer `mt-24` thừa trên trang ngắn.
- Quick header dùng raw `/laptopia-mark.svg` thay `BrandMark`.

---

## 6. Marketing / admin / brand

### P0 conversion

1. Nút tải `LaptopTester-v3.8.16-win-x64.zip` — **GitHub không có tag 3.8.16** (latest public 3.8.15).
2. `robots.txt` / `sitemap.xml` **404 trên www** dù có file local.
3. Canonical `laptoptester.io.vn` nhưng production 301 → `www`.

### P1

- Screenshot landing = v3.0 + icon bánh răng; hero bọc khung macOS.
- OG image = favicon 192px; lockup ngang không dùng.
- Changelog public nhảy 3.8.16 → 3.8.7, còn dòng “Laptopia”.
- Admin: link `/` gãy trên `file://`; shortcut vẫn “Laptopia”.
- `UpdateService` poll `laptoptester.web.app/version.json` (host legacy, URL zip hỏng).
- README gốc còn “Phiên bản 3.0” + link `QUICKSTART.md` / `USER_GUIDE.md` / portable không tồn tại.

---

## 7. Hướng “sang, không sến”

Sang ở đây = **ít hơn, chính xác hơn, một hệ màu**.

1. Một xanh lá `#16A34A`, một mặt tối gần đen lục, không Spotify, không mint thứ hai.
2. Bớt card, bớt glow, bớt gradient chữ, bớt trophy/emoji.
3. Một việc mỗi màn: Home = checkout; Web home = Quick Test; Report = điểm + 8 hàng + 1 hành động.
4. Honesty là sang: FAQ khớp privacy; bài tự khai ghi “người dùng xác nhận”; VU giả / BT giả không gọi là đo.
5. Một điểm số, một bảng band, một bộ token — desktop, web, PDF, landing.

---

## 8. Thứ tự PR (nên làm)

| PR | Việc | Phụ thuộc |
|----|------|-----------|
| **0** | Publish zip 3.8.16 **hoặc** rollback `version.json` về 3.8.15; deploy robots/sitemap | — |
| **1** | Một `VerdictBands` + wire Quick/Report/Shop; sửa buyer Critical/panel/untested | — |
| **2** | Token dark = brand emerald; Success tách Accent; TextOnAccent; xóa copy Spotify | — |
| **3** | Home POS: 1 CTA 44px; bỏ vanity + partner khỏi fold | 2 |
| **4** | Hub đơn sắc; hex VM → brush; bỏ emoji advisor | 2 |
| **5** | Web: đóng A2/A5/A7; một chrome token; FAQ honest; cập nhật `design.md` | 2 |
| **6** | PDF/HTML localize; xóa Arial fallback; SMART instance match | 1 |
| **7** | Reshoot landing/OG/FB từ app hiện tại; một bảng tên công khai | 0, 2 |
| **8** | Dọn `Dark*`/`Kiro*`/`cyber-glass`; prototype JSX; i18n mồ côi | 4, 5 |

---

## 9. Không regress

- Shop Checkout 4 bước + LiveSetting.
- Token DynamicResource + Free badge contrast.
- History/Report empty + CTA.
- Ctrl+K, breadcrumb, compact nav.
- Web: severity cấu trúc (không match chuỗi), dark default, empty report ≠ demo.
- QuestPDF layout (chỉ cần bỏ fallback + cứng VI).
- Diagnostics protocol: screening ≠ lab.

---

*Nguồn: đọc trực tiếp source 2026-08-17 + đối chiếu `docs/AUDIT_REPORT_*.md`, `docs/design/UX_RESEARCH_AND_IMPROVEMENTS_2026-08.md`, `laptopia/audits/web-deep-audit-2026-08-16.md`.*
