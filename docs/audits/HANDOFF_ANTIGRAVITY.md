# Bàn giao: test toàn bộ thay đổi audit 1d9b05f và release

**Từ:** Claude Code (phiên `laptoptester-auditor`) · **Cho:** Antigravity (Gemini) · **Ngày:** 2026-12-10
**Yêu cầu của Lê Ẩn:** "bàn giao toàn bộ lại cho Antigravity gemini neon test tất cả thay đổi và release".

## 1. Trạng thái hiện tại

Báo cáo audit: `docs/audits/AUDIT_1d9b05f.md`. Mọi bản sửa nằm trong 3 PR xếp chồng trên repo `anlvdt/LaptopTester`:

| PR | Nhánh | Base | Nội dung |
|---|---|---|---|
| https://github.com/anlvdt/LaptopTester/pull/3 | `claude/laptoptester-audit-1d9b05f-cec04f` | `main` | P1-01, P1-02 (pin), file audit, sửa test Quick HTML |
| https://github.com/anlvdt/LaptopTester/pull/4 | `claude/laptoptester-p2-fixes` | nhánh của #3 | 9 lỗi P2 (chấm điểm, driver, sạc, ổ cứng, i18n, vòng đời, Auto-Fit) |
| https://github.com/anlvdt/LaptopTester/pull/5 | `claude/laptoptester-p3-fixes` | nhánh của #4 | 10 lỗi P3 (P3-12 → P3-21) |

Nhánh `claude/laptoptester-p3-fixes` (commit `eef88b4`) chứa **toàn bộ** thay đổi. Mỗi PR có mô tả chi tiết, gồm phần "Reviewer notes" và "Test plan" chưa tick.

Đã kiểm tra trên macOS: build toàn solution 0 lỗi/0 cảnh báo (trên nhánh P3), 68 check logic Core qua harness tạm, đồng bộ khóa EN/VI (3205), không có thay đổi chỉ do xuống dòng.
**Chưa chạy được** (cần Windows): `dotnet test`, `--winpe-selftest`, kiểm tra UI thủ công.

## 2. Việc cần làm trên Windows

Chạy trên nhánh `claude/laptoptester-p3-fixes`:

1. `dotnet build src/LaptopTesterPro.sln -c Release`
2. `dotnet test src/LaptopTesterPro.Tests -c Release` — toàn bộ phải xanh. Test mới/đổi kỳ vọng có chủ đích:
   - `P3AuditFixTests` (mới), `SettingsServiceDpapiTests.TryUnprotectToken_*`, `GitHubStarServiceTests.ResolveOnPath_*`
   - `GitHubStarServiceTests` fallback trình duyệt nay kỳ vọng `HasStarredRepo == false`
   - `V61UxPolishTests` kỳ vọng "Panel (BOE)" / "Tấm nền (BOE)"
   - `ScoringReportsUpdaterAuditFixTests` Quick HTML dùng Storage hỏng và màu `VerdictBands.ReportColorBad`
   - `EvaluationServiceTests` gọi thẳng `VerdictBands.ApplyCriticalFloorCap`
3. `--winpe-selftest`
4. Kiểm tra thủ công:
   - Kéo cửa sổ nhỏ hơn 640×360 ở scale 100% và 150% → phải bị chặn (P3-21)
   - Bắt đầu quét AntiFake / License, chuyển trang, quay lại → không treo, không ghi đè kết quả cũ (P3-13)
   - Mở trang Connectivity nhiều lần trên máy không có radio → chỉ quét một lần (P3-13)
   - Pin hỏng nhưng các phần khác tốt → Shop Checkout ra "Fair", không "Do Not Buy" (P1-01)
   - Xuất báo cáo PDF/HTML → màu chữ verdict đậm hơn bản cũ, dễ đọc trên nền trắng (P3-20)
   - Đổi ngôn ngữ EN↔VI sau khi đã chạy test → văn bản kết quả đổi theo (P2)

Nếu test nào đỏ: ghi lại tên test + output, sửa trên đúng nhánh của PR chứa thay đổi đó, rồi merge lên các nhánh phía trên (#3 → #4 → #5). Giữ kiểu xuống dòng CRLF hiện có.

## 3. Merge và release

CI (`build-wpf.yml`) chỉ chạy với PR vào `main`, nên #4 và #5 chưa có check.

1. Chờ CI #3 xanh → merge #3.
2. Đổi base #4 sang `main`, chờ CI xanh → merge. Lặp lại với #5.
3. Release qua workflow thủ công `.github/workflows/release.yml` (`workflow_dispatch`, input `version` và `changelog`). Phiên bản hiện tại là `5.0.0` (release mới nhất `v5.0.0`, 2026-12-09). Đề xuất `5.0.1` (chỉ sửa lỗi), cần cập nhật số phiên bản ở:
   - `src/LaptopTesterPro.UI/Services/UpdateService.cs` (`CurrentVersion`)
   - `src/LaptopTesterPro.Core/LaptopTesterPro.Core.csproj` và `src/LaptopTesterPro.UI/LaptopTesterPro.UI.csproj` (`<Version>`)
   Kiểm tra trong `release.yml` xem workflow có tự cập nhật số phiên bản không trước khi sửa tay. Đọc `docs/RELEASE_SECURITY_POLICY.md` trước khi release.

**Hãy hỏi Lê Ẩn xác nhận trước khi merge PR và trước khi chạy release** (số phiên bản, changelog). Đây là thao tác công khai, khó hoàn tác.

## 4. Changelog gợi ý

```
Pin hỏng nay được xem là linh kiện thay được (Fair), không còn "Không nên mua"
Phát hiện đúng trạng thái 0% khi đang cắm sạc
Sửa chấm điểm, nhận diện driver, kiểm tra sạc và ổ cứng
Kết quả test đổi theo ngôn ngữ khi chuyển EN/VI
Ổ SATA không còn bị nhận nhầm là NVMe
Máy ảo được báo là "không hợp lệ để đánh giá máy thật", không còn bị coi là giả mạo
Màu báo cáo PDF/HTML đạt chuẩn tương phản WCAG AA
Tìm gh an toàn hơn; chỉ đánh dấu đã star khi star thật sự thành công
Chặn kéo cửa sổ nhỏ hơn kích thước tối thiểu
Hủy quét AntiFake/License khi rời trang
```

## 5. Hạn chế đã biết (không cần sửa trong lần release này)

- P3-13: dịch vụ AntiFake/License không nhận token hủy, việc quét vẫn chạy ngầm đến hết, chỉ bỏ kết quả.
- P3-21: lần mở đầu tiên vẫn canh giữa màn hình chính.
- P3-14: dòng cảnh báo máy ảo trong Shop Checkout chỉ có tiếng Anh, giống các dòng rủi ro khác.
- GitNexus `detect_changes` đánh giá rủi ro "critical" (index cũ, tham khảo).
