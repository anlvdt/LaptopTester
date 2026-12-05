# 🚀 LaptopTester v3.0 - Release Notes

**Ngày phát hành:** 02/02/2026  
**Phiên bản:** 3.0.0  
**Build:** win-x64 Self-contained

---

## ✨ Tính năng mới

### 🔔 Hệ thống Cảnh báo Thông minh
- **Giám sát nhiệt độ CPU/GPU** với ngưỡng cảnh báo tùy chỉnh
- **Thông báo pin thấp** (Warning: 20%, Critical: 10%)
- **Cảnh báo dung lượng ổ cứng** khi gần đầy
- Banner cảnh báo thời gian thực trên giao diện

### ⌨️ Global Hotkeys
| Phím tắt | Chức năng |
|----------|-----------|
| `Ctrl+Shift+T` | Nhiệt độ |
| `Ctrl+Shift+Q` | Quick Test |
| `Ctrl+Shift+B` | Benchmark |
| `Ctrl+Shift+R` | Báo cáo |
| `Ctrl+Shift+H` | Hardware Hub |
| `Ctrl+Shift+D` | Dashboard |
| `Escape` | Trang chủ |

### 🔢 Mã lỗi HP-style
- Tạo mã lỗi 24 ký tự như HP PC Hardware Diagnostics
- Format: `LTP1-CPU0-TEMP-HIGH-2602-0202`
- Hỗ trợ tiếng Việt cho mô tả lỗi

### 🧠 Phân tích Bottleneck AI
- Phát hiện nghẽn CPU/GPU/RAM
- Đánh giá mức độ nghiêm trọng
- Đề xuất nâng cấp phù hợp

---

## 🐛 Sửa lỗi
- ✅ Microphone waveform không hiển thị khi ghi âm
- ✅ Event subscription conflict với QuickTestWizard

---

## 📋 Yêu cầu hệ thống
- **OS:** Windows 10/11 (64-bit)
- **RAM:** 4GB trở lên
- **Disk:** 500MB dung lượng trống
- **Runtime:** Đã tích hợp sẵn (.NET 8.0)

---

## 📦 Files

| File | Size | Mô tả |
|------|------|-------|
| `LaptopTesterPro.exe` | ~276MB | Ứng dụng chính (self-contained) |
| `Assets/` | - | Icons và resources |
| `LatoFont/` | - | Font chữ |

---

## 🔐 Checksum
```
SHA256: [Tính sau khi finalize]
```

---

## 📧 Hỗ trợ
- Email: support@laptoptesterpro.com
- Website: https://laptoptesterpro.com
