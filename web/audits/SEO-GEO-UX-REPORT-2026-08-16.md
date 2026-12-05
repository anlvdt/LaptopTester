# Báo cáo đánh giá SEO, GEO và cải tiến UX — LaptopTester Web (2026-08-16)

**Tác giả:** Manus AI · **Repo:** anlvdt/laptopia · **Branch:** `main` (merge commit `2cedd98`, feature `feature/2026-08-16-seo-geo-ux`)

## 1. Đánh giá hiện trạng trước cải tiến

Phiên bản web đã có nền tảng SEO kỹ thuật cơ bản tốt. Kiểm chứng bằng việc fetch trực tiếp HTML server-rendered từ production build trên sandbox cho thấy: toàn bộ trang quan trọng (homepage, test hub, quick test, guide) đều render đầy đủ nội dung phía server — không phải SPA thuần client, nên các crawler truyền thống và AI đều đọc được nội dung ngay lần đầu. Canonical tuyệt đối (`https://app.laptoptester.io.vn/...`) đúng chuẩn, `hreflang` vi/en/x-default được khai báo, sitemap 18 route × 2 locale, robots cho phép mọi crawler, Open Graph và Twitter cards đầy đủ, và AdSense đã xác minh.

Tuy nhiên, audit phát hiện các lỗ hổng chính ảnh hưởng trực tiếp đến **GEO (Generative Engine Optimization)** — khả năng được AI trả lời tổng hợp (ChatGPT, Perplexity, Google AI Overviews, Claude) trích dẫn làm nguồn:

| # | Vấn đề | Mức độ | Ảnh hưởng GEO |
|---|---|---|---|
| 1 | Không có bất kỳ JSON-LD structured data nào (`grep` xác nhận zero match) | **Cao** | AI engines ưu tiên nội dung có schema; thiếu WebApplication/FAQPage/HowTo làm giảm đáng kể khả năng được trích dẫn |
| 2 | Robots.txt không có luật cho phép tường minh cho AI crawlers (GPTBot, ClaudeBot, PerplexityBot, Google-Extended) | **Cao** | Một số nền tảng AI tuân thủ danh sách allow tường minh; thiếu danh sách này là tín hiệu tiêu cực |
| 3 | Homepage nội dung mỏng (~1,4k chars) — chỉ là marketing landing | Trung bình | Khó cạnh tranh từ khóa "kiểm tra laptop cũ", "dead pixel test" |
| 4 | `sitemap` `lastmod` cũ (2026-06-07) | Thấp | Giảm tín hiệu "trang mới cập nhật" |
| 5 | Không có FAQ structured data dù guide page có 15,5k chars nội dung phong phú | **Cao** | FAQ schema là đầu vào trực tiếp cho câu hỏi — trả lời của AI |
| 6 | Cursor hover không đổi trên các nút CTA (người dùng báo cáo) | UX | Gây cảm giác "không bấm được" ở first-run |

## 2. Cải tiến SEO/GEO đã triển khai

### 2.1 JSON-LD structured data (lỗ hổng GEO lớn nhất — đã vá)

Tạo thư viện `src/lib/seo/structuredData.ts` với 5 builder schema đạt chuẩn schema.org, và `src/lib/seo/faqContent.ts` chứa nội dung FAQ + HowTo song ngữ vi/en (đảm bảo parity):

| Trang | Schema áp dụng | Ý nghĩa GEO |
|---|---|---|
| Homepage (`/vi`, `/en`) | `WebApplication` + `Organization` + `FAQPage` (6 câu hỏi) + đoạn FAQ hiển thị thật trong HTML | AI hiểu đây là một ứng dụng web, biết tổ chức đứng sau, và trích dẫn được FAQ |
| Quick test (`/test/quick`) | `HowTo` (10 bước) | AI trả lời "làm sao kiểm tra laptop trong 2–3 phút" có thể trích dẫn từng bước |
| Guide (`/guide`) | `FAQPage` (3 câu) + `BreadcrumbList` | Câu hỏi — trả lời về giao dịch mua/bán laptop cũ |
| Test hub (`/test`) | `BreadcrumbList` | Cấu trúc điều hướng máy-readable |

Điểm quan trọng: khối FAQ trên homepage là **nội dung HTML hiển thị thật** (không ẩn), vì Google và AI engines đều phạt schema trùng nội dung ẩn (hidden content).

### 2.2 Robots.txt cho AI crawlers

`robots.ts` bổ sung luật cho phép tường minh: `GPTBot`, `ChatGPT-User`, `OAI-SearchBot`, `ClaudeBot`, `PerplexityBot`, `Google-Extended` — kèm ghi chú cho người vận hành biết cách chặn nếu cần.

### 2.3 Sitemap và metadata

`lastmod` refresh về ngày hiện tại và chuyển sang **dynamic theo từng build** (không bao giờ stale nữa). Homepage bổ sung `keywords` meta vi/en; `src/lib/seo/testMetadata.ts` thêm keywords cho từng trang test chi tiết.

### 2.4 Kết quả xác minh (script `scripts/verify-seo-geo.mjs`, **19/19 PASS**)

- JSON-LD `WebApplication`, `FAQPage`, `HowTo`, `BreadcrumbList`, `Organization` hiện diện trong HTML SSR của đúng trang.
- GPTBot, ClaudeBot, PerplexityBot, Google-Extended, OAI-SearchBot và UA thường đều nhận HTTP 200 + nội dung SSR đầy đủ.
- FAQ section hiển thị thật trong SSR HTML (không ẩn).
- `hreflang` alternates present (Next app router render `hreflang`; Google xử lý case-insensitively).
- Sitemap: `lastmod` mới, `x-default` đúng.

## 3. Sửa lỗi UX con trỏ hover

Vấn đề người dùng báo cáo: rê chuột lên các nút CTA (Mở checklist bàn giao, JSON/PDF/In) con trỏ không đổi. Nguyên nhân: nút dùng `next/link` (anchor) và một số button không có lớp `cursor-pointer`, trong khi CSS gốc không khai báo hover cursor toàn cục.

Khắc phục ba lớp, từ tổng quát đến cụ thể: (1) quy tắc toàn cục trong `globals.css` — mọi `a:hover`/`button:hover` có `cursor: pointer`; (2) `Button` primitive trong `ui-primitives.tsx` thêm `cursor-pointer` vào base class; (3) `IntentPresetCards` CTA link thêm `cursor-pointer` tường minh. Kiểm chứng trực quan: hover trên mọi CTA giờ đổi con trỏ.

## 4. Cải tiến UX lần đầu tiếp cận (first-run)

Rà soát toàn bộ flow: các bài test chi tiết (display, keyboard, touchpad, camera, mic, speaker, battery, network) **đã có** màn hình intro đầy đủ (trạng thái "Sẵn sàng" → nút "Bắt đầu"). Điểm yếu duy nhất còn lại chính là **Quick Test** — trước đây người mới mở vào là bước 1 ngay lập tức, không biết bài này là gì, mất bao lâu, hay quyền camera/micro sẽ bị hỏi khi nào.

Đã thêm **màn hình chào mừng first-visit** cho Quick Test: giải thích 8 hạng mục trong 2–3 phút, cơ chế trả lời trung thực + quay lại được, mẹo chuẩn bị (độ sáng, tự động giảm sáng, cấp quyền khi cần), CTA "Bắt đầu sàng lọc" và liên kết sang bài chi tiết. Cơ chế thông minh:

- Hiển thị **1 lần mỗi phiên tab** (dùng `sessionStorage`) — không làm phiền người quay lại.
- Deep link `?welcome=0` bỏ qua màn chào mừng (dùng cho link bàn giao/bán máy dẫn thẳng vào flow).
- Khởi tạo trạng thái đồng bộ (lazy initializer của `useState`) — không setState trong effect, không gây lỗi hydration và qua lint rule.

## 5. Xác thực hồi quy

| Hạng mục | Kết quả |
|---|---|
| TypeScript (`tsc --noEmit`) | 0 lỗi |
| ESLint | 0 lỗi (8 warning tồn tại từ trước) |
| Production build (`--webpack`) | PASS |
| E2E Playwright | **26/26 PASS, 0 flaky** (2 lần chạy liên tiếp sau thay đổi; 8 test quick-test cập nhật dùng `?welcome=0`, 1 test giữ nguyên để xác thực chính màn chào mừng) |
| `npm run verify` (security, light-contrast, handover, tools-hub, static-pages, diagnostics) | Tất cả PASS |
| SEO/GEO verification script | 19/19 PASS |
| Kiểm chứng trực quan màn chào mừng (Playwright trên server production) | Welcome screen hiện, CTA hoạt động, vào đúng Bước 1/8 |

## 6. Khuyến nghị tiếp theo (ngoài phạm vi phiên này)

Thứ nhất, **khối "Cấu hình máy" có cấu trúc trên homepage** — một đoạn giới thiệu ngắn "kiểm tra được gì trên laptop cũ" với các heading `h2` chứa từ khóa tự nhiên (kiểm tra laptop cũ, test màn hình dead pixel, kiểm tra bàn phím...), giúp cạnh tranh từ khóa đuôi dài trong cả tìm kiếm truyền thống lẫn AI. Thứ hai, **đo hiệu quả sau khi index** — theo dõi GSC để xem trang nào được Google trích dẫn featured snippet và thử nghiệm bổ sung schema `SoftwareApplication` trên từng trang test khi dữ liệu đánh giá người dùng đủ dày. Thứ ba, **đảm bảo sitemap gửi lại** trong Google Search Console và Bing Webmaster Tools sau khi lastmod đổi. Thứ tư, các trang `/test/*` chi tiết có thể hưởng lợi thêm từ FAQ cụ thể từng hạng mục nếu muốn chiếm chỗ trong AI answers cho câu hỏi "làm sao kiểm tra pin laptop cũ".

## 7. Ghi chú triển khai

Thay đổi đã được commit (`fdbcc4b`), merge vào `main` (`2cedd98`) và push lên GitHub. Server production sandbox đang chạy bản build mới nhất. Khi deploy chính thức qua `npm run publish:inet`, toàn bộ schema JSON-LD, luật robots AI crawler và màn chào mừng sẽ lên laptopia.io.vn / app.laptoptester.io.vn. Lưu ý kiểm tra lại Search Console sau khi deploy để resubmit sitemap.
