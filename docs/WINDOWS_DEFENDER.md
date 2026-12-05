# Windows Defender & LaptopTesterPro

## Đây không phải virus

Microsoft Defender báo:

| Trường | Giá trị |
|--------|---------|
| **Threat** | `VulnerableDriver:WinNT/Winring0` |
| **File** | `LaptopTesterPro.sys` (cạnh exe) |
| **Process** | `LaptopTesterPro.exe` |

Nguyên nhân: app dùng **LibreHardwareMonitor** để đọc nhiệt độ/sensor chi tiết. Thư viện này tạm ghi driver **WinRing0** (đổi tên theo process = `LaptopTesterPro.sys`). Microsoft xếp WinRing0 vào **danh sách driver dễ bị khai thác** (vulnerable driver blocklist) — không phải chữ ký ransomware/trojan.

App vẫn là công cụ kiểm tra laptop (WMI, pin, đĩa, v.v.). Phần sensor nâng cao mới chạm WinRing0.

## Cách chạy trên máy shop / dev (ngay)

### 1. Khôi phục nếu bị quarantine
**Windows Security → Virus & threat protection → Protection history →** chọn mục liên quan → **Allow on this device** / **Restore**.

### 2. Thêm exclusion (khuyến nghị máy dev/shop của bạn)
PowerShell **Run as Administrator**:

```powershell
cd C:\Users\ANLVDT\LaptopTesterPro
.\scripts\Add-DefenderExclusion.ps1
```

Hoặc thủ công:

1. Windows Security → Virus & threat protection → Manage settings  
2. **Exclusions → Add**  
3. Thêm folder: `...\LaptopTesterPro\publish` (và thư mục repo nếu build local)

### 3. Memory Integrity (Core Isolation)
Nếu bật **Memory integrity**, Windows có thể **chặn hẳn** WinRing0 dù đã exclusion. Khi đó:

- App vẫn chạy
- Nhiệt độ/sensor cơ bản qua **WMI** vẫn dùng được
- Sensor LHM (WinRing0) có thể không có

Không khuyến nghị tắt Memory Integrity trên máy khách.

## Phân phối cho người dùng cuối

| Biện pháp | Tác dụng |
|-----------|----------|
| **Ký số Authenticode** (cert EV/OV) | Giảm SmartScreen “Unknown publisher”; uy tín exe |
| **Exclusion / Allow** trên máy shop | Cho phép tool nội bộ |
| **Gửi sample malware false positive** | Ít hiệu quả với `VulnerableDriver` — Microsoft **cố ý** block WinRing0 |
| Single-file unsigned | Dễ bị heuristic + kèm WinRing0 → cảnh báo dày hơn |

Submit “không phải malware” (nếu cần) tại:  
https://www.microsoft.com/wdsi/filesubmission  
Loại: *Software developer* — giải thích portable diagnostics + LibreHardwareMonitor.

## Ghi chú kỹ thuật

- `LibreHardwareMonitorLib` gọi `Computer.Open()` → `Ring0.Open()` → extract `*.sys`.
- File thường nằm cạnh exe portable hoặc trong `%TEMP%\.net\...`.
- Build metadata (Product/Company) giúp nhận diện app; **không** thay thế code signing hay xử lý WinRing0.
