# Research: Tăng cường độ chính xác khi test phần cứng

## Yêu cầu
- Portable (không cần cài đặt)
- Chạy self-contained trên Windows (USB portable)
- Hoạt động offline (không cần mạng)
- Free API/tools

---

## 1. PHƯƠNG PHÁP HIỆN TẠI (WMI)

### Ưu điểm
- Built-in Windows, không cần cài đặt
- Hoạt động offline 100%

### Hạn chế
- SMART data: Chỉ có `MSStorageDriver_FailurePredictStatus` (OK/Fail), không có chi tiết attributes
- Temperature: Không có sensor nhiệt độ CPU/GPU qua WMI chuẩn
- Battery: Có `BatteryFullChargedCapacity` và `DesignedCapacity` - đủ tính health %

### WMI Classes hữu ích
```
Win32_Processor          - CPU info
Win32_VideoController    - GPU info  
Win32_PhysicalMemory     - RAM info
Win32_DiskDrive          - Disk info
Win32_Battery            - Battery basic
BatteryFullChargedCapacity (root/wmi) - Battery health
MSStorageDriver_FailurePredictStatus (root/wmi) - SMART status
MSStorageDriver_FailurePredictData (root/wmi) - SMART raw data
```

---

## 2. GIẢI PHÁP TĂNG CƯỜNG ĐỘ CHÍNH XÁC

### A. LibreHardwareMonitor Library (KHUYẾN NGHỊ)

**Nguồn**: https://github.com/LibreHardwareMonitor/LibreHardwareMonitor

**Ưu điểm**:
- Open source (MPL 2.0)
- NuGet package: `LibreHardwareMonitorLib`
- Đọc được temperature sensors (CPU, GPU, SSD)
- Đọc được fan speeds, voltages
- Đọc được SMART data chi tiết
- Không cần cài đặt driver riêng
- Hoạt động offline

**Hạn chế**:
- Cần admin rights để đọc sensors
- Có thể không hoạt động trên một số môi trường Windows tối giản
- Tăng kích thước app (~2MB)

**Tích hợp**:
```xml
<PackageReference Include="LibreHardwareMonitorLib" Version="0.9.4" />
```

```csharp
using LibreHardwareMonitor.Hardware;

var computer = new Computer
{
    IsCpuEnabled = true,
    IsGpuEnabled = true,
    IsStorageEnabled = true,
    IsMotherboardEnabled = true
};
computer.Open();

foreach (var hardware in computer.Hardware)
{
    hardware.Update();
    foreach (var sensor in hardware.Sensors)
    {
        if (sensor.SensorType == SensorType.Temperature)
        {
            Console.WriteLine($"{sensor.Name}: {sensor.Value}°C");
        }
    }
}
```

---

### B. SMART Data Chi Tiết (WMI Enhanced)

**Cách đọc SMART attributes từ WMI**:

```csharp
// Đọc raw SMART data
var smartData = new ManagementObjectSearcher(
    "root\\WMI",
    "SELECT * FROM MSStorageDriver_FailurePredictData"
).Get();

foreach (ManagementObject obj in smartData)
{
    byte[] vendorSpecific = (byte[])obj["VendorSpecific"];
    // Parse SMART attributes từ vendorSpecific array
    // Mỗi attribute = 12 bytes
}
```

**SMART Attributes quan trọng**:
| ID | Tên | Ý nghĩa |
|----|-----|---------|
| 5 | Reallocated Sectors | Bad sectors đã được thay thế |
| 9 | Power-On Hours | Số giờ hoạt động |
| 12 | Power Cycle Count | Số lần bật/tắt |
| 187 | Reported Uncorrectable | Lỗi không sửa được |
| 188 | Command Timeout | Lệnh timeout |
| 197 | Current Pending Sector | Sectors chờ remap |
| 198 | Offline Uncorrectable | Lỗi offline |

**Cho SSD NVMe**:
| Attribute | Ý nghĩa |
|-----------|---------|
| Percentage Used | % tuổi thọ đã dùng |
| Available Spare | % spare blocks còn lại |
| Temperature | Nhiệt độ |
| Data Units Written | Tổng data đã ghi |

---

### C. Battery Health (Đã có - Cải thiện)

**Công thức tính Battery Health**:
```csharp
// Từ WMI root/wmi
var fullCharge = GetWmiValue("BatteryFullChargedCapacity", "FullChargedCapacity");
var designCapacity = GetWmiValue("BatteryStaticData", "DesignedCapacity");

double healthPercent = (fullCharge / designCapacity) * 100;

// Đánh giá
// > 80%: Tốt
// 60-80%: Trung bình
// 40-60%: Yếu
// < 40%: Cần thay
```

**Thông tin bổ sung từ WMI**:
- `Win32_Battery.EstimatedChargeRemaining` - % pin hiện tại
- `Win32_Battery.BatteryStatus` - Trạng thái (charging/discharging)
- `BatteryCycleCount` (root/wmi) - Số chu kỳ sạc (nếu có)

---

### D. CPU Stress Test (Offline)

**Phương pháp tự implement**:
```csharp
// Prime95-style stress test
public async Task<CpuStressResult> RunCpuStressAsync(int durationSeconds)
{
    var startTemp = GetCpuTemperature();
    var errors = 0;
    var iterations = 0;
    
    var cts = new CancellationTokenSource(TimeSpan.FromSeconds(durationSeconds));
    
    // Chạy trên tất cả cores
    var tasks = Enumerable.Range(0, Environment.ProcessorCount)
        .Select(_ => Task.Run(() => 
        {
            while (!cts.Token.IsCancellationRequested)
            {
                // Lucas-Lehmer test hoặc FFT
                if (!RunMathTest())
                    Interlocked.Increment(ref errors);
                Interlocked.Increment(ref iterations);
            }
        }));
    
    await Task.WhenAll(tasks);
    
    return new CpuStressResult
    {
        StartTemp = startTemp,
        EndTemp = GetCpuTemperature(),
        Errors = errors,
        Iterations = iterations,
        Stable = errors == 0
    };
}
```

---

### E. RAM Test (Offline)

**Phương pháp đơn giản**:
```csharp
public async Task<RamTestResult> RunRamTestAsync(int sizeMB = 256)
{
    var errors = 0;
    var testSize = sizeMB * 1024 * 1024;
    
    // Allocate memory
    var buffer = new byte[testSize];
    var random = new Random();
    
    // Pattern tests
    var patterns = new byte[] { 0x00, 0xFF, 0xAA, 0x55 };
    
    foreach (var pattern in patterns)
    {
        // Write pattern
        Array.Fill(buffer, pattern);
        
        // Verify
        for (int i = 0; i < buffer.Length; i++)
        {
            if (buffer[i] != pattern)
                errors++;
        }
    }
    
    // Random test
    random.NextBytes(buffer);
    var copy = buffer.ToArray();
    
    for (int i = 0; i < buffer.Length; i++)
    {
        if (buffer[i] != copy[i])
            errors++;
    }
    
    return new RamTestResult
    {
        TestedMB = sizeMB,
        Errors = errors,
        Passed = errors == 0
    };
}
```

---

### F. Disk Speed Test (Offline)

**Sequential Read/Write Test**:
```csharp
public async Task<DiskSpeedResult> RunDiskSpeedTestAsync(string path, int sizeMB = 100)
{
    var testFile = Path.Combine(path, "speedtest.tmp");
    var buffer = new byte[1024 * 1024]; // 1MB buffer
    new Random().NextBytes(buffer);
    
    // Write test
    var sw = Stopwatch.StartNew();
    using (var fs = new FileStream(testFile, FileMode.Create, FileAccess.Write, 
        FileShare.None, buffer.Length, FileOptions.WriteThrough))
    {
        for (int i = 0; i < sizeMB; i++)
            await fs.WriteAsync(buffer);
    }
    var writeSpeed = sizeMB / (sw.Elapsed.TotalSeconds);
    
    // Read test
    sw.Restart();
    using (var fs = new FileStream(testFile, FileMode.Open, FileAccess.Read,
        FileShare.None, buffer.Length, FileOptions.SequentialScan))
    {
        while (await fs.ReadAsync(buffer) > 0) { }
    }
    var readSpeed = sizeMB / (sw.Elapsed.TotalSeconds);
    
    File.Delete(testFile);
    
    return new DiskSpeedResult
    {
        ReadSpeedMBps = readSpeed,
        WriteSpeedMBps = writeSpeed
    };
}
```

---

## 3. TOOLS PORTABLE THAM KHẢO

| Tool | Chức năng | Portable | Offline | License |
|------|-----------|----------|---------|---------|
| HWiNFO | System info, sensors | Yes | Yes | Free (personal) |
| CPU-Z | CPU/RAM info | Yes | Yes | Free |
| GPU-Z | GPU info | Yes | Yes | Free |
| CrystalDiskInfo | SMART monitoring | Yes | Yes | Free |
| Prime95 | CPU stress test | Yes | Yes | Free |
| FurMark | GPU stress test | Yes | Yes | Free |
| MemTest86 | RAM test (bootable) | USB | Yes | Free |

---

## 4. KHUYẾN NGHỊ TÍCH HỢP

### Ưu tiên cao (Dễ tích hợp, portable)
1. **LibreHardwareMonitorLib** - Temperature sensors, SMART chi tiết
2. **WMI Enhanced** - Battery health, SMART status
3. **Built-in stress tests** - CPU, RAM, Disk speed

### Ưu tiên trung bình (Cần thêm code)
4. **SMART parsing** - Đọc chi tiết từ WMI raw data
5. **Benchmark scoring** - So sánh với database offline

### Không khuyến nghị
- Smartmontools (cần cài đặt)
- External APIs (cần mạng)
- Heavy tools (AIDA64 - paid)

---

## 5. KẾ HOẠCH TRIỂN KHAI

### Phase 1: Cải thiện WMI (Không cần thêm dependencies)
- [ ] Parse SMART raw data chi tiết
- [ ] Cải thiện battery health calculation
- [ ] Thêm disk speed test

### Phase 2: Tích hợp LibreHardwareMonitor (Optional)
- [ ] Thêm NuGet package
- [ ] Đọc temperature sensors
- [ ] Fallback về WMI nếu không hoạt động

### Phase 3: Stress Tests
- [ ] CPU stress test (5-30 phút)
- [ ] RAM pattern test
- [ ] Disk sequential/random test

---

## 6. THAM KHẢO

- [LibreHardwareMonitor GitHub](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor)
- [WMI SMART Classes](https://learn.microsoft.com/en-us/windows/win32/wmisdk/wmi-tasks--disks-and-file-systems)
- [Battery WMI](https://learn.microsoft.com/en-us/windows/win32/cimwin32prov/win32-battery)
- [SMART Attributes](https://en.wikipedia.org/wiki/S.M.A.R.T.)
