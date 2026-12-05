# Đóng góp cho LaptopTester / Contributing to LaptopTester

Cảm ơn bạn đã quan tâm và đóng góp cho **LaptopTester**! Dự án được mở nguồn cho cộng đồng theo giấy phép **GNU GPL v3.0**, giúp mọi người kiểm tra và đánh giá laptop minh bạch hơn.

Thank you for your interest in contributing to **LaptopTester**! This project is free and open-source software under **GNU GPL v3.0** to help people inspect and evaluate laptops transparently.

---

## Giấy phép đóng góp / Contribution Licensing

Tất cả các đóng góp (Pull Request, Issue, patch, tài liệu) gửi vào kho mã nguồn này đều được cấp phép theo **[GNU General Public License v3.0 (`GPL-3.0`)](LICENSE)**.

- **Được phép:** Sử dụng, học tập, nghiên cứu, sửa đổi, fork và phân phối lại hoàn toàn tự do theo điều khoản GPL-3.0.
- **Điều kiện Copyleft:** Mọi bản sửa đổi hoặc phân phối lại đều phải mở đầy đủ mã nguồn tương ứng theo đúng **GNU GPL v3.0** và giữ nguyên thông báo bản quyền gốc.

All contributions submitted to this repository are licensed under the **[GNU General Public License v3.0 (`GPL-3.0`)](LICENSE)**; any modified or redistributed derivative work must remain open-source under GPL-3.0.

---

## Môi trường phát triển & Build / Development Setup

### Yêu cầu / Prerequisites

- **.NET 8 SDK** (hoặc mới hơn với target `net8.0-windows`)
- **Windows 10/11** để chạy ứng dụng WPF đầy đủ và chạy bộ test UI/WMI
- **macOS / Linux** có thể build kiểm tra biên dịch với `-p:EnableWindowsTargeting=true`
- **Python 3.12+** (cho kiểm tra độ dài chuỗi localization)
- **Node.js 20+** (nếu chỉnh sửa Cloud Functions trong `firebase/functions/`)

### Build & Test (Windows)

```bash
dotnet restore src/LaptopTesterPro.sln
dotnet build src/LaptopTesterPro.sln -c Release --no-restore
dotnet test src/LaptopTesterPro.Tests/LaptopTesterPro.Tests.csproj -c Release --no-build
```

Chạy ứng dụng:

```bash
dotnet run --project src/LaptopTesterPro.UI
```

### Build trên macOS / Linux (Cross-platform compile check)

```bash
./scripts/dev-macos.sh
# hoặc:
dotnet build src/LaptopTesterPro.sln -c Release -p:EnableWindowsTargeting=true
```

### Kiểm tra Localization (VI/EN)

Khi thêm hoặc sửa khóa giao diện trong `src/LaptopTesterPro.UI/Resources/Strings.*.xaml` hoặc `src/LaptopTesterPro.Core/Services/LocalizationData.*.cs`, hãy luôn đảm bảo 100% đồng bộ giữa tiếng Việt và tiếng Anh:

```bash
python3 scripts/check-vi-length.py
pwsh ./scripts/validate-localization.ps1
```

### Chỉnh sửa Cloud Functions (`firebase/functions/`)

```bash
cd firebase/functions
npm install
npm test
```

---

## Quy trình gửi Pull Request / Pull Request Guidelines

1. **Fork** repository và tạo nhánh mới từ `main` (ví dụ: `feat/nvme-temp-check` hoặc `fix/keyboard-fn-key`).
2. **Không đưa vào dự án** bất kỳ mã quảng cáo, tracking thương mại, affiliate link, cơ chế khóa license, paywall, hoặc liên kết donate.
3. **Giữ song ngữ VI/EN** cho mọi text hiển thị trên UI.
4. **Kiểm tra trước khi gửi PR:**
   - Build thành công (`dotnet build src/LaptopTesterPro.sln -c Release -p:EnableWindowsTargeting=true`).
   - Chạy `python3 scripts/check-vi-length.py` và `validate-localization.ps1`.
   - Chạy unit tests liên quan (trên Windows chạy toàn bộ `LaptopTesterPro.Tests`).
5. Mô tả rõ vấn đề được giải quyết, cách tái hiện và bằng chứng kiểm thử trong phần mô tả PR.

---

## Báo lỗi / Reporting Issues

Khi mở Issue mới, vui lòng cung cấp:
- Phiên bản ứng dụng hoặc commit đang dùng
- Phiên bản Windows và kiến trúc (`x64` / `ARM64`)
- Các bước tái hiện lỗi và log trong thư mục `logs/` (lưu ý che thông tin cá nhân nếu có)
