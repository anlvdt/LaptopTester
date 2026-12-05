# LaptopTester

Phần mềm kiểm tra và chẩn đoán phần cứng laptop trên Windows — **mã nguồn mở cho cộng đồng, hoàn toàn miễn phí cho nhu cầu cá nhân, phi thương mại**.

> Required Notice: Copyright 2025-2026 Le Van An and LaptopTester Contributors (https://github.com/anlvdt/LaptopTester)

---

## Giấy phép & Quyền sử dụng / License & Terms

Dự án được phát hành theo **[PolyForm Noncommercial License 1.0.0](LICENSE)**:

- **Được phép (Miễn phí):**
  - Bất kỳ ai đều có thể tải về, sử dụng cho nhu cầu **cá nhân**, **học tập**, **nghiên cứu** hoặc trong các tổ chức phi lợi nhuận/giáo dục.
  - Xem mã nguồn, fork, chỉnh sửa và đóng góp cải tiến cho cộng đồng thông qua Pull Request & Issue.
  - Toàn bộ tính năng trong ứng dụng đều được **mở khóa 100%** — **không key bản quyền, không dùng thử, không quảng cáo, không affiliate, không donate, không watermark**.
- **Không được phép (Nghiêm cấm):**
  - Sử dụng cho mục đích **thương mại**, cửa hàng mua bán/sửa chữa laptop, công ty, doanh nghiệp, tập đoàn hoặc dịch vụ thu phí nếu chưa có giấy phép thương mại bằng văn bản từ tác giả.

> **English:** LaptopTester is source-available for **non-commercial and personal use only** under the [PolyForm Noncommercial License 1.0.0](LICENSE). Anyone is welcome to use it for personal needs, inspect the code, fork, and contribute. Commercial use, including use by shops, companies, corporations, or paid services, is strictly prohibited without separate written permission.

---

## Cấu Trúc Monorepo / Repository Structure

- `src/` — **LaptopTester Desktop** (Windows WPF, .NET 8: chẩn đoán phần cứng sâu WMI/SMBIOS/SMART, pin xả video, Anti-Fake, Benchmark, BYOK AI Advisor).
- `web/` — **LaptopTester Web** ([app.laptoptester.io.vn](https://app.laptoptester.io.vn), Next.js 16 / React 19: sàng lọc nhanh 8 hạng mục trên trình duyệt, không quảng cáo).
- `firebase/` — **Landing Page & Cloud Functions** ([laptoptester.io.vn](https://www.laptoptester.io.vn)).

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

## Build & Test — LaptopTester Web (`web/`)

```bash
cd web
npm ci
npm run verify      # lint + production build + diagnostics/security regressions
npm run dev         # local dev server (http://localhost:3000)
```

## Đóng góp / Contributing

Rất hoan nghênh mọi đóng góp từ cộng đồng! Vui lòng xem:
- [Hướng dẫn đóng góp (`CONTRIBUTING.md`)](CONTRIBUTING.md)
- [Quy tắc ứng xử (`CODE_OF_CONDUCT.md`)](CODE_OF_CONDUCT.md)
- [Giấy phép (`LICENSE`)](LICENSE)
- Landing Page: [www.laptoptester.io.vn](https://www.laptoptester.io.vn) · Web App: [app.laptoptester.io.vn](https://app.laptoptester.io.vn)
