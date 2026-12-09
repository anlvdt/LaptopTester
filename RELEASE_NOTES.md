# 🚀 LaptopTester v4.0.0 — Gói Toàn diện (Release Notes)

**Ngày phát hành:** 09/12/2026  
**Phiên bản:** 4.0.0  
**Tác giả:** Lê Ẩn (`anlvdt`)  
**Giấy phép:** GNU GPL v3.0 (Mã nguồn mở 100%)

---

## ✨ Điểm mới nổi bật trong v4.0.0

### 🏷️ Nhận diện tác giả & Kênh chính thức (Lê Ẩn)
- Đồng bộ thông tin tác giả **Lê Ẩn (`anlvdt`)** và liên kết chính thức (**GitHub**, **Facebook**, **GitHub Releases**) xuyên suốt ứng dụng: Status Bar, Dashboard, Onboarding, Settings, hộp thoại What's New / Update, và metadata + liên kết nhấp được trên báo cáo PDF/HTML/JSON.

### 🔧 Sửa lỗi thuật toán chẩn đoán & UI/UX (P0/P1)
- **Độ chính xác phần cứng**: Sửa giải mã chiều cao EDID & bỏ qua descriptor rỗng; chuẩn hóa NVMe wear & IOCTL buffer (`>= 560` bytes), ATA 187/188 AFR & SATA SSD wear; đo tốc độ đọc ổ cứng không qua RAM cache (`FILE_FLAG_NO_BUFFERING`); sửa vật lý hồi phục CPU Throttle Phase 3; hỗ trợ pin 2-cell 7.4V & chống tràn `0xFFFFFFFF`; kiểm tra bản quyền Windows theo ranh giới từ + đọc khóa OEM ACPI `MSDM`; chọn GPU rời chính xác trên laptop Optimus/hybrid; bổ sung SMART ổ cứng & trần điểm nghiêm trọng vào Shop Checkout.
- **Báo cáo chuyên nghiệp**: Chế độ in **Đen Trắng (B&W)** chuẩn sắc độ xám cho cả PDF & HTML + CSS `@media print`; đăng ký sẵn font **Lato** cho môi trường WinPE; Việt/Anh hóa 100% báo cáo Stress Test Pin; liên kết footer nhấp được và metadata `generator` trong JSON.
- **Giao diện & trải nghiệm**: Việt/Anh hóa trạng thái `CompareView`, sửa cuộn chữ `WorkflowSelectionView`, giữ trạng thái active trên thanh điều hướng cho các trang con & Settings, căn lề chuẩn và bố cục responsive cho `QuickTestWizardView` & `ShopCheckoutView` (cố định footer, nút xuất `WrapPanel`).

### 🧰 Hỗ trợ WinPE chuyên sâu & Tối ưu hiệu năng/dung lượng
- **WinPE First-Class Support**: Tự nhận diện môi trường WinPE (`MiniNT` / `X:\Windows`), tự chuyển `SoftwareOnly` rendering, lưu dữ liệu portable vào `Data/` & `Reports/` hoặc fallback an toàn trên media chỉ đọc, loại trừ RAM disk `X:\`, tra cứu GPU từ `pci.ids`, cân trọng số lại Shop Checkout trong WinPE, và fallback icon khi thiếu `Segoe MDL2 Assets`.
- **Tối ưu hiệu năng & dung lượng**: Thay `OpenCvSharp4` bằng **Windows Media Foundation** thuần (nhỏ hơn ~40–50%, chạy được cả ARM64), gỡ `ModernWpfUI` / `Hardware.Info` / `UseWindowsForms`, cắt tỉa font/asset thừa, giải phóng triệt để handle WMI/COM/MMDevice và loại bỏ tác vụ nặng khỏi UI thread.

---

## 🔗 Kênh chính thức
- **GitHub:** https://github.com/anlvdt/LaptopTester
- **Releases:** https://github.com/anlvdt/LaptopTester/releases
- **Facebook:** https://fb.com/anlvdt
