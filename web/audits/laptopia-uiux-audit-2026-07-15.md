# Laptopia — UI/UX Deep Audit + Fix Pass

**Date:** 2026-07-15  
**Scope:** Home, intent hub, Quick Test, detailed tests, report, handover, nav/footer, branding, locale routing.  
**Baseline:** Design audit 2026-06-03 (Quick Test crash already fixed).

---

## 1. Executive summary

UI tổng thể **gọn, clinical, VI-first**, phù hợp tool vận hành hơn landing marketing. Sau fix pass 2026-06-03, P0 crash Quick Test không còn là blocker chính.

Audit này tập trung:

1. **Locale routing bugs** — `useRouter` từ `next/navigation` + `localePrefix: "always"` → path thiếu `/vi|/en` hoặc lệch locale.
2. **Handover Link double-locale** khi chuyển sang `next-intl` Link.
3. **Định vị mua/bán VN** trên hero/intent còn mờ (giống “utility test” thuần).
4. **Brand mark** cũ (laptop + chữ D) không khớp Laptopia / brand emerald.
5. **Report → handover** thiếu nhánh seller.
6. **Quick Test chrome** — Navbar ẩn, top bar chưa sticky + thiếu brand.

---

## 2. Findings (severity)

### P0 — Locale-unsafe client navigation

**Where:** `report/page.tsx`, `*TestClient.tsx` (display → network chain).  
**Issue:** `import { useRouter } from "next/navigation"` + `router.push("/test/keyboard")` không qua next-intl. Với `localePrefix: "always"` và `localeDetection: false`, middleware có thể ép về default `vi`, **làm rơi locale `en`** giữa các bước test.  
**Fix (2026-07-15):** Chuyển sang `useRouter` từ `@/i18n/navigation`.

### P0 — Handover `Link` + `localizedHref` double prefix

**Where:** `HandoverClient.tsx`  
**Issue:** `localizedHref` gắn `/${locale}/...` trong khi dùng (sau fix) `Link` từ next-intl → `/vi/vi/...`. `flowHubBackHref` cũng trả path có locale.  
**Fix:** Path locale-free cho i18n Link; cập nhật `flowHubBackHref`.

### P1 — Brand identity yếu / sai chữ

**Issue:** Logo cũ = laptop outline + badge “D”, không đọc được “Laptopia”, khó nhận diện 32px.  
**Fix:** Logo mới monogram L-shell + panel diagnostic + check emerald; SVG mark + PNG 64/192/240/512; BrandMark default SVG; manifest/icons cập nhật.

### P1 — Market intent dưới đường gấp khúc

**Issue:** Hero nhấn “kiểm tra laptop”; IntentHub kicker “CÔNG CỤ TRA CỨU” — buyer/seller VN không thấy mình là ICP ngay.  
**Fix:** Subtitle mua/bán VN; CTA seller; primary CTA `flow=buy-used`; IntentHub kicker “MUA BÁN MÁY CŨ · VIỆT NAM”.

### P1 — Report thiếu nhánh bán

**Issue:** Primary chỉ “handover buyer”. Người bán cần disclose từ cùng report.  
**Fix:** Thêm secondary “Checklist bán máy” với `role=seller&flow=sell-laptop`.

### P2 — Price comps trống

**Issue:** Ba dòng comps rỗng → user không biết nên điền nguồn nào (Chợ Tốt/FB/VOZ).  
**Fix:** Prefill source + note theo kênh VN.

### P2 — Quick Test top bar

**Issue:** Navbar ẩn; bar không sticky; thiếu brand khi scroll.  
**Fix:** Sticky + backdrop blur + mark SVG cạnh Exit.

### P2 — HomeBreadcrumb / Setup / Alternatives vẫn dùng `next/link` + locale prefix

**Status:** **OK** với plain `next/link` (prefix thủ công). Không đổi để tránh double-fix khi mixed. Theo dõi nếu migrate sang i18n Link.

### P3 — Theme toggle `setTimeout(0)`

**Issue:** Anti-hydration pattern hơi lạ; theme init script ở root đã xử lý FOUC.  
**Status:** Không chạm — low risk.

### P3 — Ad unit giữa home

**Issue:** AdSense block sau IntentHub có thể chen journey mua/bán.  
**Status:** Giữ (monetization); theo dõi CLS.

---

## 3. Accessibility notes

| Area | Note | Action |
| --- | --- | --- |
| Tap targets | Nav ≥ 44px nhìn chung OK | Maintain |
| Status color | Green = pass; blue active (sau 06-03) | OK |
| Permission modals | Lighter overlay (06-03) | OK |
| Quick Test skip/pass | `aria-disabled` on pass when blocked | OK |
| Brand img | Decorative mark in quick bar uses `alt=""` | OK |
| Focus rings | brand-500 rings present | OK |
| Screen reader full pass | Not run this session | Follow-up |

---

## 4. Fix pass implemented (2026-07-15)

| Area | Change |
| --- | --- |
| Brand | New logo assets + `laptopia-mark.svg`, BrandMark SVG default |
| Icons | `layout.tsx` + `manifest.ts` |
| Routing | Report + 8 detailed test clients → i18n router |
| Handover | i18n Link, locale-free hrefs, VN price comp prefills |
| intentFlows | `flowHubBackHref` locale-free |
| Hero | Seller CTA, buy-used flow query, market subtitle (VI/EN) |
| IntentHub | Market kicker + copy |
| Navbar | CTA `?flow=buy-used` |
| Report | Seller handover button |
| Quick Test | Sticky bar + brand mark |

---

## 5. Recommended follow-ups (not in this pass)

1. Mobile-detect banner: “Mở trang này trên laptop đang bán”.
2. OS evidence wizard UI (batteryreport / CrystalDisk) trong handover step 3.
3. Migrate HomeBreadcrumb to i18n Link for consistency.
4. Keyboard-only + axe a11y pass trên `/vi/test/quick` và `/vi/tools/handover`.
5. Visual regression screenshots refresh (folder `audits/…` 06-03 already stale for logo/hero).
6. Favicon.ico regenerate from new mark (optional binary replace).

---

## 6. Verification checklist

- [ ] `npm run lint` clean on touched files  
- [ ] `npm run build` succeeds  
- [ ] `/vi` shows new logo + seller CTA  
- [ ] `/en/test/display` → continue stays on `/en/...`  
- [ ] Report → buyer/seller handover keeps locale  
- [ ] Handover “Quick Test” link = `/vi/test/quick?flow=…` (single locale)  
- [ ] Handover price comps show Chợ Tốt / FB / Nhật Tảo labels  
- [ ] Quick Test sticky header shows mark  

---

## 7. UX principles to keep

1. **Operational over atmospheric** — first viewport = jobs (test / buy / sell).  
2. **Evidence labels beat color alone.**  
3. **One primary progress system per flow.**  
4. **Zalo-copy is a first-class output**, not an afterthought.  
5. **Never over-claim** browser metrics as lab results.
