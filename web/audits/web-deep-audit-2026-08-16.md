# Deep Audit — LaptopTester Web (app.laptoptester.io.vn)

Ngày: 2026-08-16 · Phạm vi: toàn bộ app (UI/UX, design system, thuật toán chấm điểm, cross-platform)
Nguồn design system đối chiếu: `LaptopTesterPro/src/LaptopTesterPro.UI/Styles/Theme*.xaml` (desktop WPF).

Trạng thái các mục sẽ được cập nhật khi sửa: ⬜ chưa xử lý · 🔄 đang xử lý · ✅ đã fix + verify.

---

## 1. Design system — lệch chuẩn desktop

| # | Phát hiện | Vị trí | Mức độ |
|---|-----------|--------|--------|
| D1 | `.dark` tokens đã khớp desktop (`#121212/#181818/#212121/#282828/#B3B3B3/#1DB954`) nhưng `:root` light là kiểu Vercel (`#fafafa`, primary **đen** `#171717`) — khác LightTheme.xaml của desktop (`#F4F6F5/#FFFFFF/#16A34A/#D5DDD8/#0F1A14`) | `src/app/globals.css:104-137` | Vừa |
| D2 | Lớp remap `.app-light` ~450 dòng + "blue→green hijack" ~200 dòng: markup nói màu A render màu B; 2 màu xanh lá song song (`#1DB954` và `rgba(0,217,146)` = `#00D992`) | `globals.css:336-770` | Cao |
| D3 | Sidebar test dùng **sky-blue** làm màu active — màu accent thứ 4 trên site xanh-lá | `src/app/[locale]/test/layout.tsx:378,394,469` | Cao |
| D4 | Theme mặc định theo `prefers-color-scheme`, không phải dark như desktop | `src/app/layout.tsx:84-93` | Vừa |
| D5 | Theme state quản lý 2 nơi: Navbar mutate `main.app-light` + MainThemeWrapper MutationObserver `<html>.dark` → race/flash | `Navbar.tsx:22-55`, `MainThemeWrapper.tsx` | Cao |
| D6 | Font khai báo Inter/JetBrains Mono nhưng không load — macOS/Linux rơi về system-ui/Menlo | `globals.css:14-16` | Vừa |
| D7 | 7 component shadcn chết trong `src/components/ui/`, 0 import; 2 bộ icon song song (icons.tsx + lucide) | `src/components/ui/*` | Thấp |
| D8 | Typography sprawl: `text-[9px]`, `10px`, `10.5px`, `11px`… 9px dưới ngưỡng đọc được | `test/layout.tsx:182` + rải rác | Vừa |
| D9 | Thiếu viewport `themeColor` → chrome mobile không khớp dark | `src/app/layout.tsx` | Thấp |

## 2. Viewport / scroll / fit màn hình

| # | Phát hiện | Vị trí | Mức độ |
|---|-----------|--------|--------|
| V1 | Shell scroll `#main-content` tốt, nhưng drawer Navbar dùng `100vh` (sai số đo dưới URL bar mobile Safari) | `Navbar.tsx:205` | Vừa |
| V2 | Scroll-lock khóa `document.body` trong khi scroller thật là `#main-content` → background vẫn scroll sau drawer mở | `Navbar.tsx:68-73`, `test/layout.tsx:68-77` | Cao |
| V3 | Hero `min-h-[calc(100dvh-4rem)]` không trừ `OpenOnLaptopBanner` → hero tràn 1 chút | `HeroSection.tsx` | Thấp |
| V4 | Report page dài (~800 dòng JSX): hero band + stats + inventory + 8 test rows + recommendations + disclaimers + ad → scroll nhiều, trong khi nội dung chính chỉ cần 1 màn | `report/page.tsx` | Cao |
| V5 | Touch target < 44px: sidebar collapse `h-7 w-7`, reset `h-8 w-8`, evidence chips `min-h-6` | `test/layout.tsx:134-141,297-304` | Vừa |
| V6 | `min-h-screen` thừa trong shell đã `h-dvh overflow-hidden` (guide/about) | `guide/page.tsx:132`, `about/page.tsx:89` | Thấp |

## 3. Thuật toán / logic chấm điểm

| # | Phát hiện | Vị trí | Mức độ |
|---|-----------|--------|--------|
| A1 | Fail-escalation match **chuỗi con tiếng Việt** trong reason strings (`"rất cao"`, `"quá thấp"`, `"đánh dấu lỗi"`, `"Chưa thao tác đủ"`, `"đứng hình"`) — đổi copy là silently đổi verdict | `autoScoring.ts:53,106,123,178,242` | Nghiêm trọng |
| A2 | Quick vs detailed dùng 2 công thức khác nhau cho cùng khái niệm: touchpad (40+20×3, scroll>50 vs 40+15×3+trail×15, scroll>120); keyboard coverage denominator (numpad ON mặc định ở quick, OFF ở detailed); speaker freqTotal (2 vs 6); network thresholds UI hardcode tách riêng 3 nơi | `autoScoring.ts:159-166`, `QuickTestClient.tsx:246-249`, `visuals.tsx:359,744,939-941`, `TouchpadTestClient.tsx:178-184` | Cao |
| A3 | Network quick-step auto-pass: chỉ cần `online && ≥1 ping sample`, đo tự chạy on-mount, user có thể idle và bấm "All good" | `QuickTestClient.tsx:290-295`, `visuals.tsx:898-909` | Cao |
| A4 | Ghosting `maxConcurrent ≥ 6` false-positive (6KRO bình thường); key stuck khi OS nuốt keyup (Win key/Cmd-Tab) làm hỏng `maxConcurrent` cả phiên | `keyboardAnalysis.ts:75` | Cao |
| A5 | Camera: fps thấp ở thiếu sáng → `streamStable=false` → objective **fail** (false positive với camera khỏe) | `cameraAnalysis.ts:109`, `autoScoring.ts:230-242` | Cao |
| A6 | Report phạt `testing` (test bỏ dở) giống `untested` (−4 điểm) mà không phân biệt | `report/page.tsx:151-156` | Vừa |
| A7 | Mic baseline 2s bắt đầu trước khi `getUserMedia` resolve → noise floor/SNR sai lệch | `visuals.tsx:965`, `micSession.ts` | Vừa |
| A8 | `evaluateObjective` default case trả `pass` cho test id lạ | `autoScoring.ts:280-281` | Thấp |
| A9 | Quick display: `passed = inspectedCount` — "đã mở pattern" được tính như "đạt", Inflate tín dụng so với detailed | `QuickTestClient.tsx:126-139` | Vừa |

## 4. Cross-platform (macOS vs Windows)

| # | Phát hiện | Vị trí | Mức độ |
|---|-----------|--------|--------|
| X1 | Battery API chỉ có Chrome/Edge → Safari/Firefox battery luôn E0 + warn (có fallback manual, chấp nhận được nhưng cần ghi rõ) | `hardwareDetector.ts:384-422` | Đã xử lý phần nào |
| X2 | Win key/Cmd-Tab làm key stuck (liên quan A4) — hành vi khác nhau macOS/Windows | `visuals.tsx:406-411` | Cao |
| X3 | DPR × screen.width sai trên Windows scaling 125%/150% → tier resolution có thể lệch bucket | `hardwareDetector.ts:151-159` | Vừa |
| X4 | Fullscreen API thiếu prefix `webkit` cho Safari cũ | `visuals.tsx:233`, `DisplayTestClient.tsx:36` | Thấp |
| X5 | Brand máy không bao giờ hiện từ UA trên Windows (Apple thì có) → report header "Unknown" phần lớn Windows | `hardwareDetector.ts:206-226` | Thấp (giới hạn nền tảng) |

## 5. i18n

| # | Phát hiện | Vị trí |
|---|-----------|--------|--------|
| I1 | Copy hard-code ngoài next-intl: `IntentHub`, `IntentPresetCards`, `OpenOnLaptopBanner`, `SkipToMain`, `window.confirm` reset | nhiều file |
| I2 | Fallback tiếng Việt trong ui-primitives ("Đạt", "Cần lưu ý", "Huỷ", "Cho phép") leak sang EN | `ui-primitives.tsx:100-108,262-265` |

---

## Kế hoạch xử lý

- **P1 Design**: token `:root`/`.dark` map 1-1 desktop (LightTheme.xaml + Theme.Colors.xaml); xóa hijack blue→green; sky-blue → brand tokens; dark mặc định; 1 nguồn theme state; `next/font` Inter + JetBrains Mono; `themeColor`.
- **P2 Components**: ui-primitives khớp Theme.Buttons/Typography (radius 6/8/4, IconBox, min-height 44); xóa `components/ui/` chết; sàn font 11px; touch target ≥ 44px.
- **P3 Layout**: report → dashboard compact (score band fit 1 màn, chi tiết là grid/collapsible); test hub/detail compact; dvh đồng bộ; scroll-lock đúng host; hero trừ banner.
- **P4 Thuật toán**: cờ cấu trúc thay substring; 1 config ngưỡng dùng chung quick/detailed; clear stuck keys (blur/visibilitychange) + ghosting chỉ khi có bằng chứng; network pass cần đo xong; camera low-light → warn không fail; report phân biệt testing; mic baseline sau stream; default case → warn.
- **P5 Testing**: CI GitHub Actions windows-latest + macOS-latest chạy Playwright; local đa engine; regression cho case mới.

## Trạng thái xử lý (cập nhật 2026-08-16, sau triển khai)

- [x] **P1 — Design tokens & theme** — ✅
  - `:root` light map theo LightTheme.xaml (`#F4F6F5/#FFFFFF/#16A34A/#D5DDD8/#0F1A14`), `.dark` giữ nguyên (đã khớp desktop). D1 ✅
  - Xóa toàn bộ lớp "blue→green hijack" (~200 dòng, globals.css cũ 574-770) — không còn usage; mesh/bento glow đổi từ tím `rgba(94,106,210)` sang xanh brand. D2 ✅ (lớp `.app-light` remap đổi thành CSS-scoped `html:not(.dark) #main-content` — đúng 1 nguồn truth `<html>.dark`, không còn JS class juggling)
  - Sidebar test: sky-blue → brand tokens (desktop SidebarNav AccentSubtle). D3 ✅
  - Dark mặc định như desktop (themeInit script + Navbar + `themeColor: #121212`). D4, D9 ✅
  - Theme state 1 nguồn: bỏ MutationObserver + mutation `main.app-light` trong Navbar. D5 ✅
  - `next/font` Inter (latin/vietnamese) + JetBrains Mono, Segoe UI Variable vẫn đầu stack. D6 ✅
  - Radius tokens siết theo desktop: 4/6/8/12/16…
- [x] **P2 — Components** — ✅ D7 (xóa `src/components/ui/` chết), D8 (floor 11px toàn app), Button/Card/Gauge khớp Theme.Buttons + QuickTestScoreEngine (verdict 80/50, #10B981/#F59E0B/#EF4444), PermissionExplainer thêm `cancelLabel` (I2 một phần)
- [x] **P3 — Layout fit màn hình** — ✅ V1 (100dvh), V2 (scroll-lock khóa `#main-content` ở Navbar + test drawer), V3 (hero trừ banner handheld), V4 (report: hero compact + grid 2 cột + inventory collapsible; scroll ratio 900px ≈ 2.78→dashboard đầu trang fit 1 màn; hub 1.81), V6 (bỏ min-h-screen thừa)
- [x] **P4 — Thuật toán** — ✅ A1 (ObjectiveReason severity cấu trúc — xóa 100% substring matching), A2 (thresholds.ts dùng chung quick/detailed + network UI đọc từ NETWORK_THRESHOLDS), A3 (network pass cần `httpLatencyMs != null` = đo xong), A4 (ghosting ≥8, `clearPressedKeys` trên blur/visibilitychange ở cả 2 client), A5 (`frameFrozen` fail / low-fps warn "thiếu sáng"), A6 (copy phân biệt "đang chạy dở"), A7 (mic baseline bắt đầu sau khi stream mở), A8 (default → warn)
- [x] **P5 — Cross-platform CI** — ✅ `.github/workflows/ci.yml`: job `checks` (ubuntu), `e2e` matrix windows×(chromium, firefox) + macos×(chromium, webkit), `build` matrix windows+macos; playwright config thêm projects firefox/webkit
- [x] **P6 — Verify** — ✅ `npm run verify` sạch (lint, build, diagnostics + 5 regression suites); Playwright e2e 26/26 pass (chromium + webkit); regression bổ sung case mới (camera frozen/low-fps, ghosting 6 vs 9 keys, missing metrics, warn-closed)

## Vòng 2 (2026-08-16): SEO + GEO + copy

- **Structured data (trước đây = 0):** `src/lib/seo/structuredData.ts` + `components/seo/TestPageJsonLd.tsx`.
  - Home: `WebApplication` (offers 0 VND, featureList, browserRequirements) + `FAQPage` (6 Q&A khớp **nguyên văn** FAQ section hiển thị — AI engine đối chiếu schema vs text).
  - 8 trang test: `BreadcrumbList` (Trang chủ → Kiểm tra laptop → tên bài).
  - Report: `robots noindex,follow` (báo cáo phiên là dữ liệu riêng tư).
- **Metadata:** `buildTestMetadata` + report layout có canonical + hreflang vi/en + OpenGraph; root description thêm "8 checks".
- **FAQ section mới** trên home (accordion `<details>`, nội dung trong DOM) — copy song ngữ trong `faq` namespace.
- **Copy GEO:** hero subtitle viết theo mẫu định-thực-thể ("LaptopTester Web kiểm tra miễn phí 8 hạng mục…"), tests.subtitle thêm số liệu; giọng văn sàng lọc trung thực giữ nguyên theo diagnostics-protocol.
- **Cross-browser e2e chạy thật trên macOS:** cài Firefox + WebKit engines; permissions camera/mic chỉ cấp cho Chromium (Firefox/WebKit không hỗ trợ permission names — 2 media-track test skip có điều kiện). Kết quả: **74 passed / 4 skipped / 0 failed** trên 3 engine.
- Home scroll ratio 2.91 → 3.52 (đổi lấy FAQ content cho SEO/GEO).

## Còn lại (đã biết, chưa xử lý — đề xuất lần sau)

- **Home marketing refresh (2026-08-16, làm sau audit):** Hero — badge/CTA xanh brand (desktop PrimaryButton) + stats strip "8 / 0đ / 0 / 100%"; HowItWorks → stepper ngang flat; Trust → trust bar 1 hàng không card; TestsGrid dày hơn (IconBox 40px r6, min-h 132, duration chip cùng hàng tên); IntentHub siết spacing + CTA xanh. Scroll ratio 3.58 → 2.91 màn desktop.

- I1: copy hard-code ngoài next-intl trong IntentHub / IntentPresetCards / OpenOnLaptopBanner / SkipToMain / window.confirm reset.
- I2 (phần còn): fallback VN trong StatusChip (không còn usage — có thể xóa hẳn).
- A9: quick display đếm `passed = inspectedCount` (đã có gate ≥3 pattern + contrast nên rủi ro thấp).
- X3: DPR × screen.width sai trên Windows scaling 125%/150% (tier resolution).
- X4: Fullscreen API thiếu prefix `webkit` cho Safari cũ.
- Quick keyboard coverage denominator mặc định gồm numpad (quick) khác detailed — chưa thống nhất default.
- Battery trên Safari/Firefox luôn E0 + warn (giới hạn nền tảng, có fallback manual).
