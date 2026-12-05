# Báo cáo tổng kết triển khai khuyến nghị — LaptopTester Web (laptopia.io.vn)

**Ngày:** 16/08/2026 · **Tác giả:** Manus AI
**Repo:** `anlvdt/laptopia` · **Branch:** `main` (đầu: `3b61a7c`)
**Phạm vi:** Phiên bản web Next.js 16.2.12 / React 19 / Tailwind 4 / next-intl (vi + en)

---

## 1. Tổng quan

Bản báo cáo này tổng kết toàn bộ quá trình **deep audit + triển khai** các khuyến nghị ngắn hạn, trung hạn và dài hạn cho phiên bản web của LaptopTester, với ba mục tiêu cốt lõi do bạn đặt ra:

1. **Hỗ trợ test chính xác trên cả macOS và Windows** (bao gồm điều tra lỗi không nhận chuột phải trên macOS).
2. **Scale-to-fit trên mọi kích thước màn hình** (từ 320px đến màn hình lớn).
3. **Độ chính xác cao nhất có thể trong các phép đo** (refresh rate, touchpad, bàn phím, màn hình).

Tất cả thay đổi đã được **commit, push lên GitHub và merge vào `main`**. Full regression suite đều **PASS**.

| Hạng mục kiểm định | Kết quả |
|---|---|
| `npm run lint` | PASS (0 lỗi, 7 cảnh báo có sẵn) |
| `npm run build` (webpack) | PASS — compiled + static pages OK |
| `npm run test:e2e` (26 tests) | **26/26 PASS, 3 lần chạy liên tiếp không flaky** |
| `npm run test:diagnostics` | PASS |
| `npm run test:security` | PASS |
| `npm run test:handover` | PASS |
| `npm run test:tools-hub` | PASS |
| `npm run test:static-pages` | PASS |
| `npm run verify` (app-light-contrast) | PASS |
| `scripts/verify-fixes.mjs` (4 kiểm tra mới) | **4/4 PASS** |

---

## 2. Chuỗi commit

| Commit | Nội dung |
|---|---|
| `66b233b` (đã push trước đó) | 5 bản sửa lỗi audit: navbar overflow 320px, ⌘/⊞ meta glyph, CSP artifact, test:diagnostics, test pipeline |
| `de3b007` | Triển khai khuyến nghị: refresh-rate estimate, portal overlays, right-click robustness, touchpad heuristic, E2E cleanup |
| `3b61a7c` | Báo cáo audit chính thức + ghi chú chi tiết (`audits/`) |

Branch `feature/2026-08-16-recommendations` đã được tạo, push và **fast-forward merge vào `main`**.

---

## 3. Chi tiết các thay đổi đã triển khai

### 3.1 Khuyến nghị trung hạn — Refresh rate ước lượng có nhãn minh bạch

Trước đây refresh rate hiển thị giá trị đo nhưng không nói rõ khi nào là ước lượng. Nay:

- `src/lib/utils/hardwareDetector.ts`: thêm `detectRefreshRateEstimate()` trả về `{hz, estimated}`; `DetectedSpecs` có trường mới `refreshRateEstimated`.
- `src/components/shared/DeviceInventoryPanel.tsx`: khi `refreshRateEstimated === true`, thông số màn hình có hậu tố **"(ước lượng)"** (en: "(estimated)") — đảm bảo parity vi/en.
- `inventory.notes` lưu evidence note `refresh-rate` để báo cáo cuối phản ánh đúng nguồn dữ liệu.

Điều này giữ nguyên yêu cầu "chính xác nhất có thể" bằng cách **không giả vờ đo chính xác** khi trình duyệt chỉ cho phép ước lượng (screen refresh-rate API không có chuẩn hóa đầy đủ trên mọi browser).

### 3.2 Khuyến nghị dài hạn — Fullscreen overlay qua `createPortal`

Vấn đề: overlay toàn màn hình của kiểm tra màn hình (cả quick và detailed) được render **bên trong card** của trang test. Khi card bị overflow-hidden hoặc bị clipping (z-index stacking context), overlay không phủ được toàn màn hình.

Giải pháp: cả hai component đều render overlay qua `createPortal(..., document.body)`:

- `src/components/quick-test/visuals.tsx` — `QuickDisplayVisual` (quick test, mẫu màu soi điểm chết).
- `src/app/[locale]/test/display/DisplayTestClient.tsx` — kiểm tra màn hình chi tiết.

Overlay nhận `className="fixed inset-0 z-[120]"` và là **con trực tiếp của `<body>`**, nên luôn phủ toàn màn hình bất kể cấu trúc card bên dưới.

### 3.3 Điều tra và khắc phục lỗi "không nhận chuột phải trên macOS"

**Kết luận điều tra:** code đếm chuột phải của ứng dụng về mặt logic là **đúng** (`onContextMenu` → R++). Tuy nhiên Safari/macOS trackpad trong một số cấu hình **không fire `contextmenu`** cho thao tác hai ngón (đặc biệt khi trackpad gửi pointer events thay vì mouse events). Ứng dụng chỉ phụ thuộc vào một event duy nhất nên trông như "không nhận".

**Khắc phục — đếm dư (redundant counting) trên 3 event, cả 2 khu vực touchpad:**

| Component | Event mới thêm |
|---|---|
| `TouchpadTestClient.tsx` (detailed) | `onPointerDown` (button === 2) và `onAuxClick` (button === 2) → R++ |
| `visuals.tsx` — `QuickTouchpadVisual` (quick) | `onPointerDown` (button === 2) và `onAuxClick` (button === 2) → R++ |
| `globals.css` | utility `.input-test-area` với `-webkit-touch-callout: none` áp dụng cho cả hai vùng test |

`onContextMenu` vẫn được giữ làm kênh chính; hai kênh bổ sung bảo đảm: nếu Safari bỏ qua `contextmenu`, pointerdown/auxclick vẫn đếm được. Đã kiểm chứng bằng script `scripts/verify-fixes.mjs`: sau khi dispatch `pointerdown {button:2}` trên cả detailed và quick touchpad, bộ đếm **R = 1** trong cả hai.

### 3.4 Khuyến nghị dài hạn — Heuristic tự nhận diện touchpad (`likelyTouchpad`)

Trước đây `likelyTouchpad` được **hard-code `false`** ở cả hai trang touchpad, nghĩa là heuristic tự động nhận diện touchpad hoàn toàn không hoạt động — người dùng bắt buộc phải tick checkbox xác nhận.

Nay cả hai visual đều thống kê số lượng pointer events theo `pointerType` (`touch`/`mouse`/`pen`), và:

> `likelyTouchpad = (touch + pen) > mouse`

Cơ sở: trackpad tích hợp trên hầu hết browser macOS và Windows gửi `pointerType: "touch"`; chuột rời gửi `"mouse"`. Checkbox "tôi đang dùng touchpad tích hợp" vẫn là **xác nhận chính thức** (blocker khi đánh dấu Đạt), còn heuristic là bằng chứng bổ trợ hiển thị trong inventory và báo cáo.

### 3.5 Ổn định E2E

`tests/laptopia.spec.ts`: thêm `test.afterEach` xóa `sessionStorage` và `localStorage` giữa các test. Nguyên nhân chính của 8 test flaky từ trước là **state test-flow leaking** giữa các test chạy chung browser context. Sau khi thêm cleanup: **3 lần chạy liên tiếp 26/26 PASS**, zero flaky.

### 3.6 Script kiểm chứng hồi quy

`scripts/verify-fixes.mjs` (đã commit, chạy được bằng `node`) kiểm tra tự động 4 trường hợp vừa sửa:

1. `quick-overlay-portal` — overlay quick test là con trực tiếp của body, z-120 ✅
2. `detailed-overlay-portal` — overlay detailed test là con trực tiếp của body ✅
3. `touchpad-rightclick-pointerdown` — detailed touchpad đếm R qua pointerdown button 2 ✅
4. `quick-touchpad-rightclick-pointerdown` — quick touchpad đếm R qua pointerdown button 2 (luồng full flow, auto-skip 2 bước) ✅

### 3.7 Các bản sửa lỗi audit (đã merge trước đó, trong main)

- **Navbar 320px:** overflow 398px → `flex-wrap` + `shrink` + CTA `max-w-[7rem]`.
- **Meta key glyph:** ⌘ trên macOS, ⊞ trên Windows (keyboardLayout + KeyboardTestClient).
- **CSP:** xóa artifact `localhost:11434` khỏi `next.config.ts`.
- **test:diagnostics:** sửa `--experimental-strip-types` trong package.json.

---

## 4. Coverage khuyến nghị

| Khuyến nghị | Trạng thái |
|---|---|
| Ngắn hạn: navbar 320px overflow | ✅ Đã triển khai + verified |
| Ngắn hạn: meta key glyph macOS/Windows | ✅ Đã triển khai + verified |
| Ngắn hạn: CSP localhost artifact | ✅ Đã triển khai |
| Ngắn hạn: test:diagnostics pipeline | ✅ Đã triển khai |
| Trung hạn: refresh rate ước lượng có nhãn | ✅ Đã triển khai + verified |
| Dài hạn: portal fullscreen overlays | ✅ Đã triển khai + verified (2/2 trang) |
| Dài hạn: right-click macOS robustness | ✅ Đã triển khai + verified (2/2 trang, 3 kênh đếm) |
| Dài hạn: touchpad heuristic auto-identify | ✅ Đã triển khai (likelyTouchpad不再 hard-coded false) |
| Dài hạn: ổn định E2E | ✅ Đã triển khai + 3 lần chạy 26/26 |

## 5. Lưu ý và bước tiếp theo được đề xuất

1. **Deploy:** branch `main` đã sẵn sàng. Khi bạn deploy (`npm run publish:inet`), các thay đổi này sẽ lên laptopia.io.vn. Server production sandbox hiện đang chạy bản build mới nhất (port 3000) để bạn test trực tiếp.
2. **Right-click Safari macOS:** khắc phục bằng đếm dư trên 3 kênh là giải pháp phòng thủ; nếu trên máy thật Safari vẫn có hành vi đặc thù (ví dụ "Force Click" hoặc cử chỉ hệ thống chặn contextmenu), checkbox xác nhận thủ công vẫn là cơ chế bảo hiểm. Có thể bổ sung ghi chú UI "nếu hai ngón không thấy số tăng, thử chạm mạnh hơn" trong bản sau nếu cần.
3. **Refresh rate ước lượng:** với Chrome/Edge có thể dùng `screen.controlsInfo`/experimental API để đo chính xác hơn — hiện tại nhãn "(ước lượng)" giữ kỳ vọng minh bạch.
4. **Debug scripts:** thư mục `scripts/` còn ~40 file debug một lần (`screen-*.mjs`, `rightclick-*.mjs`, `count*.mjs`...) — không commit vào repo để giữ sạch; `verify-fixes.mjs` là script hồi quy chính thức duy nhất được giữ lại.

---

*Báo cáo audit chi tiết: `audits/DEEP-AUDIT-WEB-2026-08-16.md`. Ghi chú quá trình: `audits/audit-notes-deep-2026-08-16.md`.*
