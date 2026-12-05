# LaptopTester

Phần mềm kiểm tra và chẩn đoán phần cứng laptop trên Windows — **phần mềm mã nguồn mở (GNU GPL v3.0) miễn phí cho cộng đồng**.

> Required Notice: Copyright 2025-2026 Le Van An and LaptopTester Contributors (https://github.com/anlvdt/LaptopTester)

---

## Giấy phép & Quyền sử dụng / License & Terms

Dự án được phát hành theo **[GNU General Public License v3.0 (GPL-3.0)](LICENSE)** (giấy phép mã nguồn mở đạt chuẩn OSI):

- **Được phép (Miễn phí & Tự do):**
  - Bất kỳ ai đều có thể tải về, sử dụng, nghiên cứu mã nguồn, chỉnh sửa, fork và chia sẻ/phân phối lại.
  - Toàn bộ tính năng trong ứng dụng đều được **mở khóa 100%** — **không key bản quyền, không dùng thử, không quảng cáo, không affiliate, không donate, không watermark**.
- **Điều kiện Copyleft bắt buộc (GPL-3.0):**
  - Mọi phiên bản chỉnh sửa hoặc phân phối lại (bao gồm bản dựng biên dịch/đóng gói lại) **bắt buộc phải công khai đầy đủ mã nguồn tương ứng theo đúng giấy phép GNU GPL v3.0** và giữ nguyên thông báo bản quyền/giấy phép gốc.

> **English:** LaptopTester is free and open-source software licensed under the **[GNU General Public License v3.0 (GPL-3.0)](LICENSE)**. Anyone is free to use, study, modify, and redistribute it. Under GPL-3.0 copyleft terms, any modified or redistributed derivative work **must** disclose its complete corresponding source code under GNU GPL v3.0 and preserve copyright and license notices. All features are 100% unlocked with zero ads, affiliate links, paywalls, or watermarks.

---

## Cấu Trúc Dự Án / Repository Structure

- `src/` — **LaptopTester Desktop** (Windows WPF, .NET 8: chẩn đoán phần cứng sâu WMI/SMBIOS/SMART, pin xả video, Anti-Fake, Benchmark, BYOK AI Advisor, kiểm tra cập nhật trực tiếp qua GitHub Releases).
- `firebase/functions/` — **Backend tùy chọn** (Firebase Cloud Functions cho thống kê sử dụng ẩn danh `recordUsage` và gửi góp ý `submitFeedback`).

---

## Tính Năng Nổi Bật / Key Features

- **Chống Giả Mạo Cấu Hình (Anti-Fake):** Đối chiếu đa nguồn độc lập (WMI, Registry, SMBIOS, EDID) để phát hiện thông số CPU, RAM, GPU, ổ cứng và màn hình bị chỉnh sửa.
- **Kiểm Tra Pin Thực Tế & Stress Test:** Đo dung lượng thực, độ chai pin, công suất xả và mô phỏng tải liên tục.
- **Kiểm Tra Nhanh (Quick Test) & Kiểm Tra Tổng Hợp:** Quy trình kiểm tra tuần tự hoặc tự động toàn bộ phần cứng với điểm số và cảnh báo rủi ro rõ ràng.
- **Kiểm Tra Thiết Bị Ngoại Vi:** Màn hình (điểm chết, hở sáng, màu sắc), bàn phím (từng phím, không cần Fn), touchpad, loa, micro, camera, USB, Wi-Fi, Bluetooth.
- **Ổ Cứng, Nhiệt Độ & Benchmark:** Đọc S.M.A.R.T., đo tốc độ đọc/ghi, theo dõi nhiệt độ CPU/GPU real-time, đánh giá driver và ứng dụng khởi động.
- **Kiểm Tra Bản Quyền Windows:** Kiểm tra trạng thái kích hoạt Windows (OEM / Retail / KMS) trên máy đang test.
- **AI Advisor (Tùy chọn — BYOK):** Hỗ trợ dùng API key miễn phí/cá nhân của chính bạn (Groq, Cloudflare Workers AI, OpenRouter, Google Gemini, OpenAI, Ollama local...) để phân tích kết quả.
- **Xuất Báo Cáo Sạch (PDF & HTML):** Không watermark, có tùy chọn che thông tin nhạy cảm (serial/MAC).

---

## Build & Run

### Windows (Full WPF Build & Tests)

```bash
cd src
dotnet restore
dotnet build LaptopTesterPro.sln -c Release
dotnet run --project LaptopTesterPro.UI
```

Publish bản portable single-file:

```bash
dotnet publish src/LaptopTesterPro.UI/LaptopTesterPro.UI.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

### macOS / Linux (Cross-platform compile check)

```bash
./scripts/dev-macos.sh
# hoặc:
dotnet build src/LaptopTesterPro.sln -c Release -p:EnableWindowsTargeting=true
```

### Yêu Cầu Hệ Thống

- Windows 10 / 11 (x64 hoặc ARM64)
- .NET 8.0 Runtime (hoặc bản self-contained portable)
- Quyền Administrator (để đọc đầy đủ cảm biến và thông số phần cứng qua WMI/SMBIOS)

---

## Chính Sách Ký Số / Code Signing Policy

- Xem chi tiết tại [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md) (đã chuẩn bị theo tiêu chuẩn SignPath Foundation cho dự án GNU GPL v3.0; mọi bản phát hành đều đi kèm `SHA256SUMS.txt` và `MALWARE_SCAN_REPORT.txt`).

---

## Đóng góp / Contributing

Rất hoan nghênh mọi đóng góp từ cộng đồng! Vui lòng xem:
- [Hướng dẫn đóng góp (`CONTRIBUTING.md`)](CONTRIBUTING.md)
- [Quy tắc ứng xử (`CODE_OF_CONDUCT.md`)](CODE_OF_CONDUCT.md)
- [Chính sách ký số (`CODE_SIGNING_POLICY.md`)](CODE_SIGNING_POLICY.md)
- [Giấy phép (`LICENSE`)](LICENSE)
- [GitHub Releases](https://github.com/anlvdt/LaptopTester/releases)
