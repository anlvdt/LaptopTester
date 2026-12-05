# LaptopTester v3.0 - Source Code

## Cấu Trúc Dự Án

```
src/
├── LaptopTesterPro.sln              # Solution file
├── LaptopTesterPro.Core/            # Business logic & services
│   ├── Models/                      # Data models
│   │   ├── HardwareInfo.cs          # Hardware data models
│   │   ├── KeyboardTestResult.cs    # Keyboard test models
│   │   ├── AntiFakeResult.cs        # Anti-spoofing models
│   │   └── CameraTestResult.cs      # Camera test models
│   └── Services/                    # Core services
│       ├── IHardwareService.cs      # Service interfaces
│       ├── HardwareService.cs       # Hardware detection
│       ├── AntiFakeService.cs       # Spoofing detection
│       ├── KeyboardTestService.cs   # Keyboard testing
│       └── TemperatureService.cs    # Temperature monitoring
│
└── LaptopTesterPro.UI/              # WPF Application
    ├── Views/                       # XAML Views
    ├── ViewModels/                  # MVVM ViewModels
    ├── Converters/                  # Value converters
    └── Styles/                      # UI Styles
```

## Yêu Cầu

- .NET 8.0 SDK
- Windows 10/11
- Visual Studio 2022 hoặc VS Code

## Build & Run

```bash
cd src
dotnet restore
dotnet build
dotnet run --project LaptopTesterPro.UI
```

## Publish Portable

```bash
dotnet publish LaptopTesterPro.UI -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## Tính Năng

- 💻 Quét thông tin phần cứng chi tiết
- 🔍 Phát hiện giả mạo cấu hình
- ⌨️ Test bàn phím không cần Fn
- 🌡️ Theo dõi nhiệt độ real-time
- 🔋 Kiểm tra sức khỏe pin

## Tech Stack

- .NET 8.0
- WPF + ModernWpf UI
- CommunityToolkit.Mvvm
- LibreHardwareMonitor
