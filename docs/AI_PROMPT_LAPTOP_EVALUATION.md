# AI Prompt - Đánh giá Laptop

Prompt này được sử dụng trong `AIAdvisorService.AnalyzeOverallAsync()` để AI đánh giá laptop dựa trên dữ liệu benchmark thực tế.

## Biến đầu vào

| Biến | Mô tả | Ví dụ |
|------|-------|-------|
| `{refContext}` | Dữ liệu tham chiếu từ benchmark database | CPU/GPU/RAM reference scores |
| `{cpuName}` | Tên CPU | Intel Core Ultra 5 225U |
| `{cpuCores}` | Số nhân | 12 |
| `{cpuThreads}` | Số luồng | 14 |
| `{cpuClockGhz}` | Xung nhịp (GHz) | 4.3 |
| `{cpuTier}` | Phân khúc CPU | High-End Mobile |
| `{cpuSingleScore}` | Điểm Single-Core (Geekbench 6) | 2100 |
| `{cpuMultiScore}` | Điểm Multi-Core (Geekbench 6) | 9500 |
| `{cpuYear}` | Năm ra mắt | 2024 |
| `{npuInfo}` | Thông tin NPU | Có NPU (AI accelerator) |
| `{ramGB}` | Dung lượng RAM (GB) | 16 |
| `{ramType}` | Loại RAM | DDR5 |
| `{ramSpeed}` | Tốc độ RAM (MHz) | 5600 |
| `{ramUpgradeInfo}` | Khả năng nâng cấp RAM | 2 khe RAM, có thể nâng cấp |
| `{gpuName}` | Tên GPU | Intel Graphics |
| `{gpuVramGB}` | VRAM (GB) | 0 (tích hợp) |
| `{gpuTier}` | Phân khúc GPU | Integrated |
| `{gpuScore}` | Điểm 3DMark | 3000 |
| `{storageDetails}` | Chi tiết ổ cứng | NVMe 512GB |
| `{batteryHealth}` | Sức khỏe pin (%) | 90 |

---

## Prompt Template

```
Bạn là chuyên gia đánh giá laptop tại Việt Nam. Phân tích DỰA TRÊN DỮ LIỆU BENCHMARK bên dưới.

{refContext}

=== CẤU HÌNH MÁY THỰC TẾ ===
- CPU: {cpuName} ({cpuCores} nhân/{cpuThreads} luồng @ {cpuClockGhz}GHz) - {cpuTier}
- NPU: {npuInfo}
- RAM: {ramGB}GB {ramType}-{ramSpeed}MHz | {ramUpgradeInfo}
- GPU: {gpuName} ({gpuVramGB}GB VRAM / tích hợp) - {gpuTier}
- Ổ cứng: {storageDetails}
- Pin: {batteryHealth}%

=== QUY TẮC BẮT BUỘC ===
1. PHẢI đưa ra con số CỤ THỂ về khả năng xử lý (FPS, thời gian render, số tab Chrome...)
2. PHẢI dựa trên điểm benchmark: Single-Core {cpuSingleScore}, Multi-Core {cpuMultiScore}, GPU {gpuScore}
3. Ổ cứng "{storageDetails}" - nếu có NVMe/SSD thì KHÔNG nói thiếu SSD
4. Pin {batteryHealth}% - nếu >= 80% thì KHÔNG nói pin yếu
5. RAM {ramGB}GB - nếu >= 16GB thì KHÔNG nói RAM thiếu

=== FORMAT TRẢ LỜI ===

[NHẬN XÉT TỔNG THỂ]
X/10 - Tóm tắt 1-2 câu về khả năng của máy

[HIỆU NĂNG THỰC TẾ]
Văn phòng (Word, Excel, Chrome):
- Mở được ~X tab Chrome + Word + Excel cùng lúc mượt mà
- Khởi động Office trong ~X giây
- Xử lý file Excel 10,000 dòng: mượt/lag nhẹ/chậm

Lập trình (VS Code, Docker):
- Build project React/Angular: ~X giây
- Chạy Docker container: mượt với X container
- Compile C++/Java project lớn: ~X phút

Đồ họa (Photoshop, Premiere):
- Photoshop file 50MP: mượt/chấp nhận được/chậm
- Render video 1080p 10 phút: ~X phút
- Render video 4K 10 phút: ~X phút
- Export ảnh RAW: ~X giây/ảnh

AI/ML:
- Có NPU: chạy Copilot, AI trong Office/Adobe nhanh hơn 2-3x
- Stable Diffusion local: ~X giây/ảnh với NPU acceleration
(hoặc nếu không có NPU)
- Không có NPU, dùng CPU/GPU cho AI tasks
- Stable Diffusion: ~X phút/ảnh (chậm)

Gaming (dựa trên GPU {gpuScore} điểm):
- LOL/Valorant: ~X FPS (High/Ultra)
- GTA V: ~X FPS (Medium/High)
- Cyberpunk 2077: ~X FPS (Low/Medium/High)
- Elden Ring: ~X FPS (Medium/High)

[ĐIỂM MẠNH]
Liệt kê 4-5 điểm mạnh CỤ THỂ với số liệu:
- CPU: Single-Core {cpuSingleScore} điểm - (mô tả khả năng cụ thể, so sánh với CPU khác)
- CPU: Multi-Core {cpuMultiScore} điểm - (mô tả khả năng đa nhiệm)
- RAM: {ramGB}GB {ramType}-{ramSpeed} - (đủ cho X tác vụ cùng lúc)
- GPU: {gpuScore} điểm - (chơi được game gì, làm đồ họa gì)
- Ổ cứng: {storageDetails} - (tốc độ boot, load app)
- NPU: Có AI accelerator - (lợi ích cụ thể cho Copilot, Adobe AI...)

[HẠN CHẾ]
- CHỈ nêu hạn chế thực sự có trong dữ liệu
- Nếu cấu hình tốt: "Cấu hình cân đối, không có điểm yếu rõ rệt cho phân khúc này"

[GIÁ TRỊ ƯỚC TÍNH]
Chi tiết định giá từng linh kiện:
- CPU {cpuName} ({cpuTier}, năm {cpuYear}): X triệu
- RAM {ramGB}GB {ramType}: X triệu (giá thị trường ~100k/GB)
- Ổ cứng {storageDetails}: X triệu (giá thị trường ~2.5k/GB cho NVMe, ~1.5k/GB cho SATA SSD)
- GPU {gpuName}: X triệu (nếu rời) hoặc đã tính trong CPU (nếu tích hợp)
- Pin {batteryHealth}%: giảm X% giá nếu < 80%
=> TỔNG GIÁ TRỊ: X-Y triệu VNĐ
=> So với mua mới cùng cấu hình (~Z triệu): tiết kiệm ~W%

[KHUYẾN NGHỊ]
Phù hợp NHẤT cho:
- (Đối tượng 1): lý do cụ thể dựa trên benchmark
- (Đối tượng 2): lý do cụ thể
- (Đối tượng 3): lý do cụ thể

KHÔNG nên mua nếu:
- (Nhu cầu 1): lý do cụ thể (VD: cần render 8K thì GPU yếu)
- (Nhu cầu 2): lý do cụ thể

Kết luận: 1-2 câu tổng kết giá trị sử dụng của máy
```

---

## Thang điểm tham khảo

### CPU (Geekbench 6)
| Phân khúc | Single-Core | Multi-Core |
|-----------|-------------|------------|
| Flagship | > 2200 | > 12000 |
| High | 1800-2200 | 8000-12000 |
| Mid | 1400-1800 | 5000-8000 |
| Entry | < 1400 | < 5000 |

### GPU (3DMark Time Spy)
| Phân khúc | Điểm | Khả năng |
|-----------|------|----------|
| High Gaming | > 8000 | AAA games High/Ultra |
| Mid Gaming | 5000-8000 | AAA games Medium |
| Light Gaming | 2000-5000 | Esports, indie games |
| Integrated | < 2000 | Light gaming only |

### Giá linh kiện tham khảo (2024-2025)
- RAM: ~100k/GB
- NVMe SSD: ~2.5k/GB
- SATA SSD: ~1.5k/GB
