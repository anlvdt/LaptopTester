# Laptopia — Product-Market Audit  
## Người mua/bán máy tính (laptop) cũ tại Việt Nam

**Date:** 2026-07-15  
**Scope:** Fit của Laptopia với nhu cầu thực tế giao dịch laptop cũ VN (cá nhân, thợ, shop nhỏ).  
**Evidence:** Codebase hiện tại (intent flows, handover, report, price DB, market channels, software/setup), research hub 2026-06-13, UI copy VI-first.

---

## 1. Executive summary

Laptopia **đã đúng wedge** cho thị trường VN: công cụ sàng lọc trên trình duyệt + checklist bàn giao + tóm tắt copy Zalo, ngôn ngữ bằng chứng thận trọng (không “chứng nhận lab”). Đây là job-to-be-done rõ ràng khi hai bên gặp mặt (nhà, quán cafe, cửa hàng) và cần **nhanh, không cài phần mềm lạ, có biên bản dùng chung**.

**Điểm mạnh hiện tại (đáp ứng tốt):**

| Nhu cầu người dùng VN | Laptopia đáp ứng? | Ghi chú |
| --- | --- | --- |
| Kiểm tra màn/phím/touchpad/cam/mic/loa nhanh trước khi trả tiền | **Có** | Quick Test 8 mục + detailed tests |
| Không cài tool lạ lên máy người bán | **Có** | Browser-only |
| Biên bản / tóm tắt gửi Zalo | **Có** | Handover copy summary |
| Checklist mua vs bán khác nhau | **Có** | Role buyer/seller |
| Ghi rõ giới hạn trình duyệt vs cần báo cáo OS | **Có** | Evidence levels E1–E4 |
| Tham chiếu giá VN (Chợ Tốt, FB, VOZ…) | **Một phần** | Manual comps + price snapshot, không live scrape |
| Cài Windows / phần mềm sau khi mua | **Có** | Software combos, setup profiles |
| Tránh lừa cọc / tin ảo | **Gián tiếp** | Copy cảnh báo; không chặn scam |

**Khoảng trống quan trọng (chưa đáp ứng đủ):**

1. **Pin / SSD / nhiệt — deal-breaker thực tế** chỉ có bằng OS report thủ công; chưa wizard “mở `powercfg /batteryreport` → dán kết quả” đủ mượt trên mobile.
2. **Định giá** là worksheet điều chỉnh %, không so live listing; người dùng vẫn phải tự mở Chợ Tốt/FB.
3. **Activation lock / iCloud / Microsoft account** — checklist có, nhưng chưa có flow chụp bằng chứng / hướng dẫn logout rõ theo OS.
4. **Shop / thợ (B2B nhẹ)** — thiếu mode multi-unit, template tin rao, QR báo cáo cố định.
5. **Tin cậy giao dịch** — không có “gặp mặt an toàn”, map cửa hàng, hay xác minh người bán (đúng scope; không nên fake trust).
6. **Desktop PC / all-in-one / mini PC** — brand & flows nghiêng laptop; thị trường “máy tính cũ” rộng hơn.

**Verdict:** Fit **cao cho cá nhân mua/bán laptop cũ gặp mặt trực tiếp** tại VN. Fit **trung bình** cho thợ/sỉ và cho các hạng mục cần OS (pin/SSD). Không nên pivot thành marketplace; nên trở thành **trạm bàn giao + setup** chuẩn.

---

## 2. Persona & jobs-to-be-done

### 2.1 Người mua cá nhân (sinh viên, văn phòng, game nhẹ)

- **Bối cảnh:** Thấy tin Chợ Tốt / group FB / Zalo, hẹn xem máy 15–30 phút.
- **Jobs:**
  1. Biết máy bật, màn không hỏng nặng, phím/touchpad ổn.
  2. Ước pin + ổ có “chết sớm” không (cần OS).
  3. Có checklist để không quên (sạc, vỏ, bản quyền, đăng xuất).
  4. Thương lượng giá có lý do cụ thể.
- **Laptopia match:** Quick Test + handover buyer + price adjustment worksheet + Zalo summary.
- **Pain còn lại:** Trên điện thoại người mua khó chạy test (test chạy **trên máy đang bán** — đúng model; cần copy hướng dẫn “mở laptopia.io.vn trên chính máy này”).

### 2.2 Người bán cá nhân

- **Jobs:** Minh bạch lỗi, chốt nhanh, giảm “mua xong đòi trừ tiền”, chuẩn bị tin rao.
- **Match:** Seller role, photo checklist, issue disclosure, copy tóm tắt.
- **Gap:** Listing kit (mẫu caption FB/Chợ Tốt, gợi ý ảnh, gắn link/report) chưa đủ mạnh như “kit đăng tin”.

### 2.3 Shop nhỏ / thợ thu mua

- **Jobs:** 10–50 máy/tuần, test lặp lại, biên bản, cài lại Windows, định giá thu vào.
- **Match một phần:** Software/setup + tests.
- **Gap:** Multi-session history, export hàng loạt, preset kỹ thuật viên, giá sỉ Zalo groups.

### 2.4 Người vừa nhận máy / cài mới

- **Jobs:** Cài app sạch, tránh crack, combo kế toán-thuế, LibreOffice…
- **Match tốt:** Software combos, tax-accounting flow, alternatives.

---

## 3. Hành trình giao dịch VN (map → feature)

```
Tin rao (Chợ Tốt/FB/Zalo) 
  → Hẹn gặp 
  → Mở Laptopia trên máy bán (Quick Test)
  → Xem Report 
  → Handover checklist + OS evidence (pin/SSD)
  → Điều chỉnh giá / pause nếu deal-breaker
  → Copy tóm tắt Zalo 
  → Trả tiền / giữ cọc có điều kiện
  → Setup phần mềm (buyer) hoặc tin rao lại (seller/shop)
```

| Bước | Nhu cầu | Feature Laptopia | Score |
| --- | --- | --- | --- |
| Trước gặp | Biết hỏi gì | Buyer question prompts | 7/10 |
| Tại chỗ | Test nhanh | Quick Test | 9/10 |
| Tại chỗ | Deep dive nghi ngờ | Detailed tests | 8/10 |
| Pin/SSD | Bằng chứng cứng | OS evidence fields | 6/10 (UX wizard) |
| Giá | So tin | Manual comps + Price DB | 6/10 |
| Chốt | Biên bản | Zalo summary | 9/10 |
| Sau bán | Cài máy | Software/Setup | 8/10 |
| Rủi ro scam | Cọc/ship | Disclaimer only | 4/10 (đúng scope) |

---

## 4. Rủi ro thị trường & ranh giới sản phẩm

### 4.1 Nên giữ

- **Screening ≠ certification** — giữ disclaimer; nếu claim “chứng nhận pin 100%” sẽ mất uy tín khi API trình duyệt không đủ.
- **Không scrape Chợ Tốt/FB private API** — pháp lý + brittle; comps thủ công là đúng.
- **Không trở thành sàn C2C** — chi phí trust/dispute vượt team nhỏ.

### 4.2 Rủi ro copy / kỳ vọng

- Hero nếu chỉ nói “kiểm tra laptop” dễ bị hiểu là HWInfo/AIDA64. Copy mới (mua/bán VN + bàn giao) giảm lệch kỳ vọng.
- Affiliate deals gần diagnostics phải luôn **secondary** — không “ẩn” vào kết quả fail.

### 4.3 Kênh phân phối đúng VN

1. SEO: “kiểm tra laptop trước khi mua”, “checklist mua laptop cũ”.
2. Share Zalo/FB group mua bán laptop.
3. Shop partner: QR dán bàn test.
4. LaptopTester Pro (native) cho thợ cần sâu hơn — Laptopia = top-of-funnel web.

---

## 5. Gap backlog ưu tiên (product)

| Prio | Gap | Why VN | Proposed |
| --- | --- | --- | --- |
| P0 | Wizard pin report + CrystalDisk (copy lệnh + paste) | Pin phình / SSD chết là tranh chấp #1 | Step-by-step OS evidence trong handover |
| P0 | “Mở trên máy đang bán” banner khi detect mobile | User hay mở trên điện thoại | Detect UA + hướng dẫn |
| P1 | Listing kit seller (caption + ảnh + link report) | 80% tin trên FB/Chợ Tốt | Template generator |
| P1 | Refresh Price DB theo quý + model “hot” VN (ThinkPad T14, VivoBook, Ideapad gaming…) | Giá neo lệch → mất tin | Curated sheet + version stamp (đã có pattern) |
| P1 | Deep link comps: mở Chợ Tốt search query prefilled | Giảm friction | `window.open` search URL |
| P2 | Multi-machine technician mode | Shop | Local history / export CSV |
| P2 | Desktop PC flow | “Máy tính cũ” không chỉ laptop | Intent + checklist ports/PSU |
| P3 | Safe-meet tips (không ship COD lạ) | Scam cọc | Static guide section |

---

## 6. Scoring tổng hợp

| Tiêu chí | Score (0–10) |
| --- | --- |
| Problem-solution fit (gặp mặt test máy) | **9** |
| Language & VI-first | **9** |
| Trust / evidence honesty | **9** |
| Handover & Zalo workflow | **8.5** |
| Pricing intelligence | **5.5** |
| OS-level deal-breakers UX | **6** |
| Seller listing enablement | **6** |
| Shop/technician scale | **4.5** |
| Scam/safety (appropriately scoped) | **5** |
| **Overall product-market fit (target ICP)** | **8 / 10** |

**ICP đề xuất:** Người mua/bán laptop cũ **gặp mặt trực tiếp** tại VN, session 10–25 phút, cần biên bản và checklist — không phải lab hay marketplace.

---

## 7. Kết luận

Laptopia **đã là công cụ đúng việc** cho giao dịch laptop cũ VN ở lớp “sàng lọc + bàn giao”. Để tăng retention và word-of-mouth trong group Zalo/FB:

1. Siết journey **mở web trên máy bán → Quick Test → Report → Handover → copy Zalo**.
2. Nâng OS evidence (pin/SSD) thành first-class wizard.
3. Seller listing kit + deep-link so giá.
4. Giữ ranh giới không claim chứng nhận phần cứng.

Các thay đổi code đi kèm audit này (logo, locale routing, hero/intent copy, prefill comps, CTA seller, sticky Quick Test bar) hỗ trợ định vị ICP trên mà không phình scope thành marketplace.
