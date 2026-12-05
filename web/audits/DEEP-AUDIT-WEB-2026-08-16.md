# Deep Audit phiên bản Web — LaptopTester (laptopia)

**Ngày audit:** 16/08/2026 · **Tác giả:** Manus AI · **Repo:** [anlvdt/laptopia](https://github.com/anlvdt/laptopia) · **Branch sửa lỗi:** `audit/web-deep-2026-08-16` (đã push lên GitHub)

## 1. Tóm tắt điều hành

Phiên bản web (Next.js 16, React 19, Tailwind 4, đa ngôn ngữ vi/en) đã được audit toàn diện trên ba trục chính mà bạn đặt ra: khả năng hỗ trợ cả macOS lẫn Windows, khả năng scale-to-fit trên mọi kích thước màn hình, và độ chính xác của các phép đo. Kết luận tổng thể là **kiến trúc đo lường của ứng dụng đã được thiết kế đúng đắn và độc lập nền tảng** — các phép đo dùng chuẩn `KeyboardEvent.code`, canvas theo DPR, và giao thức chứng cứ E0–E4 được áp dụng thống nhất. Tuy nhiên audit phát hiện **4 lỗi cần sửa**, trong đó có một lỗi responsive toàn cục ảnh hưởng mọi trang trên màn hình nhỏ, và đã sửa cả 4 lỗi kèm kiểm thử hồi quy đầy đủ. Ngoài ra cũng xác định được một nhóm 8 test E2E **dao động không ổn định từ trước** (flaky) trên nhánh `main` — không do các thay đổi lần này gây ra.

| Hạng mục kiểm tra | Trước sửa | Sau sửa |
|---|---|---|
| Production build + typecheck | PASS | PASS |
| ESLint | PASS | PASS |
| E2E Playwright (26 test, chạy 2 lần) | 18–26 PASS (8 dao động) | **26/26 PASS** (cả 2 lần) |
| `test:security` | PASS | PASS |
| `test:diagnostics` | FAIL (lỗi loader node) | PASS |
| `test:handover` / `test:tools-hub` / `test:static-pages` | PASS | PASS |

## 2. Kết quả theo ba trục mục tiêu

### 2.1 Hỗ trợ macOS và Windows

Cơ chế cốt lõi đã đúng nền tảng (platform-agnostic). Bàn phím dùng `KeyboardEvent.code` thay vì ký tự phím nên hoạt động nhất quán trên cả macOS và Windows; phím Meta hiển thị glyph "⊞" (biểu tượng Windows) trong **cả hai hệ điều hành** — trên macOS điều này gây hiểu nhầm vì phím tương ứng là Command "⌘". Audit cũng rà toàn bộ luồng đo: Battery Status API chỉ có trên Chrome Windows (Safari macOS không hỗ trợ, ứng dụng đã xử lý bằng xác nhận thủ công), refresh rate trên Safari rơi về fallback rAF có thể báo 60 Hz thay vì 120 Hz ProMotion (được ghi nhãn "ước lượng" trong một số ngữ cảnh), và phát hiện CPU qua GPU renderer hỗ trợ Apple Silicon M1–M4.

**Sửa lỗi:** phím Meta giờ hiển thị **"⌘" trên macOS và "⊞" trên Windows** theo user-agent, đã kiểm chứng trực tiếp trong trình duyệt với cả hai UA (Windows UA → ⊞⊞; macOS UA → ⌘⌘).

### 2.2 Scale-to-fit trên mọi màn hình

Audit trực quan được thực hiện tự động qua Playwright tại các viewport 320 / 768 / 1024 / 1440 / 1920 px cho cả 8 trang test và trang chủ. Kết quả: bàn phím live mode scale đúng (CSS scale transform 0,314 @320px, 0,81 @768px, 0,74 @1024px, không bao giờ vượt container); canvas màn hình phủ đầy viewport ở mọi độ phân giải với DPR chuẩn hóa; các trang network, pin, loa, mic, touchpad đều chảy đúng luồng ở 320px.

**Sửa lỗi:** phát hiện **tràn ngang toàn cục 398px trên mọi trang khi viewport ≤ 320px** — hàng header với bộ chuyển theme + CTA + hamburger không tự co/gấp. Đã sửa bằng cách cho phép cụm phải tự gấp (flex-wrap), CTA tự co và ẩn chuyển theme dưới 360px. Kiểm chứng lại cả 13 route tại 320px: `scrollWidth == viewport width`, không còn trang nào tràn.

### 2.3 Độ chính xác phép đo

| Mô-đun đo | Đánh giá | Ghi chú |
|---|---|---|
| Bàn phím | Tốt | Keydown/keyup/hold/chatter qua `KeyboardEvent.code`; phủ ≥85% để đạt; phím hệ thống (F-keys, Meta) được tách riêng, ghi nhãn "có thể bị hệ thống giữ" |
| Màn hình | Tốt | Overlay fallback khi native fullscreen bị chặn (iOS/Android); canvas theo DPR; quét validate pattern tạo ra |
| Mạng | Tốt | 3 mẫu/endpoint, lấy median, cắt outlier; 3 endpoint độc lập (favicon, gstatic, Cloudflare) |
| Pin | Trung bình | Phụ thuộc Battery Status API (Chrome); Safari/macOS bắt buộc xác nhận thủ công — đúng thiết kế |
| Touchpad | Trung bình | `likelyTouchpad` hard-coded `false`, buộc xác nhận thủ công "tôi đang dùng touchpad tích hợp"; chấm góc 40 + các thành phần còn lại |
| Camera/Mic | Tốt | Đo fps thực tế, chặn pass nếu <3 khung hình hoặc đứng hình; tắt track khi rời bước |

Điểm đáng lưu ý nhất về độ chính xác: bộ đếm phủ bàn phím hiển thị mẫu số **0/58** ở chế độ mặc định — đây **không phải lỗi** mà là thiết kế có chủ đích (77 phím khả kiến trừ 19 phím hệ thống dự phòng = 58 phím chấm điểm; các phím dự phòng chỉ được chấm khi người dùng chủ động nhấn chúng).

## 3. Bốn lỗi đã tìm và sửa (commit `31922ee`)

**Lỗi 1 — Navbar tràn ngang tại viewport nhỏ (mức cao nhất).** Hàng header toàn app đo 398px trên màn hình 320px, gây thanh cuộn ngang và méo giao diện trên mọi trang. Sửa trong `src/components/layout/Navbar.tsx`: cụm phải `flex-wrap justify-end shrink`, header `min-w-0`, CTA `max-w-[7rem] shrink`, chuyển theme ẩn dưới 360px. Đã xác nhận bằng ảnh chụp màn hình 320px và đo `scrollWidth` trên 13 route.

**Lỗi 2 — Glyph phím Meta sai trên macOS.** `src/lib/browser-tests/keyboard/keyboardLayout.ts` xuất `metaKeyGlyph()` (⌘ cho UA Mac/iOS, ⊞ cho nền tảng khác); `KeyboardTestClient.tsx` phân giải placeholder `META_KEY` ở cả hai khối phím. Đã kiểm chứng trực tiếp: Windows UA → ⊞, macOS UA → ⌘.

**Lỗi 3 — Script `test:diagnostics` hỏng với Node 22.** File `.mjs` import thẳng file `.ts` gây `ERR_UNKNOWN_FILE_EXTENSION`. Sửa `package.json` chuyển sang `node --experimental-strip-types` (hỗ trợ gốc từ Node 22.6, không cần thêm dependency). Script giờ chạy xanh: "Diagnostics regression checks passed".

**Lỗi 4 — CSP production lộ artifact dev.** `connect-src` trong `next.config.ts` chứa `http://localhost:11434` (endpoint Ollama dùng khi phát triển) — rò rỉ cấu hình dev ra production. Đã xóa.

Trong quá trình sửa lỗi 2, một lỗi cú pháp JSX (thiếu `>` sau `title={key.code}` ở khối phím hàng đầu) đã được tạo và **phát hiện ngay bởi production build, đã sửa trước khi commit**.

## 4. Phát hiện tiền nhiệm (không do lần sửa này gây ra)

Khi chạy bộ 26 test E2E trên nhánh `main` gốc (chưa sửa gì), cùng 8 test fail; sau khi áp các bản sửa, bộ test chạy 2 lần liên tiếp đều **26/26 PASS**. Điều này xác nhận các bản sửa không gây hồi quy, đồng thời cho thấy nhóm 8 test kia **dao động theo thời gian** (flaky): handover role selector, bốn test "khối kiểm tra nhanh chặn pass cho đến khi đủ chứng cứ" (display/speaker/battery/touchpad), live report nạp session, và hai test tắt media track camera/mic. Nguyên nhân khảo sát cho thấy chủ yếu do xung đột async giữa ghi `sessionStorage` và assert timing (ví dụ overlay toàn màn hình trong bài kiểm tra nhanh phụ thuộc fullscreen API bị chặn ở headless). Khuyến nghị dài hạn: thêm `afterEach` xóa storage, dùng assert polling và tách test media track khỏi luồng có fullscreen.

Ngoài ra, ở viewport 320px live-mode bàn phím, toàn bộ chassis đã scale-to-fit tốt; vấn đề duy nhất là navbar toàn cục (đã sửa). Overlay toàn màn hình của bài kiểm tra nhanh render trong thẻ chứa (không phải portal) — hoạt động đúng với native fullscreen nhưng nên cân nhắc chuyển sang `createPortal` để đảm bảo hiển thị đúng khi trình duyệt chặn fullscreen (iOS cũ).

## 5. Khuyến nghị tiếp theo

Trước mắt, merge branch `audit/web-deep-2026-08-16` vào `main` và deploy lại laptopia.io.vn để nhận bốn bản sửa. Về trung hạn, nên ổn định 8 test E2E dao động theo khuyến nghị ở mục 4 để bộ hồi quy đáng tin hơn khi đóng góp code. Về độ chính xác, hai cải tiến có giá trị cao với chi phí thấp là hiển thị nhãn "ước lượng" rõ ràng cho refresh rate trên Safari và cho phép touchpad tích hợp được tự xác nhận qua heuristic (pointer type + vị trí con trỏ) thay vì hard-coded `false`, để giảm phụ thuộc vào thao tác thủ công của người dùng.

## Phụ lục — Bằng chứng kiểm chứng

Ảnh chụp màn hình xác nhận navbar vừa vặn tại 320px sau sửa (trang chủ, bàn phím, quick test) và glyph phím Meta trên hai user-agent được lưu tại `audits/viewport-screens/` trong repo. Log chạy toàn bộ suite kiểm tra trước/sau sửa được lưu trong `audits/audit-notes-deep-2026-08-16.md`.
