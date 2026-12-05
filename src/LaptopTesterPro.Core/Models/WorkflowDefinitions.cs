namespace LaptopTesterPro.Core.Models;

/// <summary>
/// Định nghĩa các workflow có sẵn trong ứng dụng
/// </summary>
public static class WorkflowDefinitions
{
    // Localization function - set by UI layer
    private static Func<string, string>? _localize;
    
    public static void SetLocalizer(Func<string, string> localizer)
    {
        _localize = localizer;
    }
    
    private static string L(string key) => _localize?.Invoke(key) ?? key;

    /// <summary>
    /// Workflow kiểm tra khi mua laptop cũ - 6 bài test quan trọng nhất
    /// </summary>
    public static WorkflowDefinition UsedLaptopBuying => new(
        WorkflowType.UsedLaptopBuying,
        L("WF.BuyUsed.Name"),
        L("WF.BuyUsed.Desc"),
        "\uE7BF", // Shopping cart icon
        new List<WorkflowStep>
        {
            new(1, "antifake", L("WF.Step.AntiFake"), L("WF.Step.AntiFake.Desc"), true, "AntiFake"),
            new(2, "physical", L("WF.Step.Physical"), L("WF.Step.Physical.Desc"), true, "Physical"),
            new(3, "display", L("WF.Step.Display"), L("WF.Step.Display.Desc"), true, "Display"),
            new(4, "keyboard", L("WF.Step.Keyboard"), L("WF.Step.Keyboard.Desc"), true, "Keyboard"),
            new(5, "battery", L("WF.Step.Battery"), L("WF.Step.Battery.Desc"), true, "Battery"),
            new(6, "storage", L("WF.Step.Storage"), L("WF.Step.Storage.Desc"), true, "Storage")
        },
        TimeSpan.FromMinutes(15)
    );

    /// <summary>
    /// Workflow kiểm tra định kỳ/bảo trì - 4 bài test cơ bản
    /// </summary>
    public static WorkflowDefinition PeriodicMaintenance => new(
        WorkflowType.PeriodicMaintenance,
        L("WF.Periodic.Name"),
        L("WF.Periodic.Desc"),
        "\uE90F", // Wrench icon
        new List<WorkflowStep>
        {
            new(1, "battery", L("WF.Step.Battery"), L("WF.Step.Battery.DescShort"), true, "Battery"),
            new(2, "storage", L("WF.Step.Storage"), L("WF.Step.Storage.DescShort"), true, "Storage"),
            new(3, "temperature", L("WF.Step.Temperature"), L("WF.Step.Temperature.Desc"), true, "Temperature"),
            new(4, "benchmark", L("WF.Step.Benchmark"), L("WF.Step.Benchmark.Desc"), false, "Benchmark")
        },
        TimeSpan.FromMinutes(10)
    );

    /// <summary>
    /// Workflow kiểm tra đầy đủ - Tất cả các bài test
    /// </summary>
    public static WorkflowDefinition FullTest => new(
        WorkflowType.FullTest,
        L("WF.Full.Name"),
        L("WF.Full.Desc"),
        "\uE73E", // Checkmark icon
        new List<WorkflowStep>
        {
            // Xác thực & Thông tin
            new(1, "antifake", L("WF.Step.AntiFake"), L("WF.Step.AntiFake.DescShort"), true, "AntiFake"),
            new(2, "hardware", L("WF.Step.Hardware"), L("WF.Step.Hardware.Desc"), true, "Hardware"),
            new(3, "bios", L("WF.Step.BIOS"), L("WF.Step.BIOS.Desc"), false, "BIOS"),
            new(4, "physical", L("WF.Step.Physical"), L("WF.Step.Physical.DescShort"), true, "Physical"),
            
            // Hiển thị & Âm thanh
            new(5, "display", L("WF.Step.Display"), L("WF.Step.Display.DescShort"), true, "Display"),
            new(6, "speaker", L("WF.Step.Speaker"), L("WF.Step.Speaker.Desc"), true, "Speaker"),
            
            // Nhập liệu
            new(7, "keyboard", L("WF.Step.Keyboard"), L("WF.Step.Keyboard.DescShort"), true, "Keyboard"),
            new(8, "touchpad", L("WF.Step.Touchpad"), L("WF.Step.Touchpad.Desc"), true, "Touchpad"),
            new(9, "camera", L("WF.Step.Camera"), L("WF.Step.Camera.Desc"), false, "Camera"),
            new(10, "microphone", L("WF.Step.Microphone"), L("WF.Step.Microphone.Desc"), false, "Microphone"),
            
            // Kết nối
            new(11, "wifi", L("WF.Step.WiFi"), L("WF.Step.WiFi.Desc"), true, "WiFi"),
            new(12, "bluetooth", L("WF.Step.Bluetooth"), L("WF.Step.Bluetooth.Desc"), false, "Bluetooth"),
            new(13, "usb", L("WF.Step.USB"), L("WF.Step.USB.Desc"), true, "USB"),
            
            // Nguồn & Lưu trữ
            new(14, "battery", L("WF.Step.Battery"), L("WF.Step.Battery.DescShort"), true, "Battery"),
            new(15, "charger", L("WF.Step.Charger"), L("WF.Step.Charger.Desc"), false, "ChargerTest"),
            new(16, "storage", L("WF.Step.Storage"), L("WF.Step.Storage.DescShort"), true, "Storage"),
            
            // Hiệu năng
            new(17, "temperature", L("WF.Step.Temperature"), L("WF.Step.Temperature.DescShort"), false, "Temperature"),
            new(18, "benchmark", L("WF.Step.Benchmark"), L("WF.Step.Benchmark.DescShort"), false, "Benchmark")
        },
        TimeSpan.FromMinutes(30)
    );

    /// <summary>
    /// Lấy workflow definition theo type
    /// </summary>
    public static WorkflowDefinition GetByType(WorkflowType type) => type switch
    {
        WorkflowType.UsedLaptopBuying => UsedLaptopBuying,
        WorkflowType.PeriodicMaintenance => PeriodicMaintenance,
        WorkflowType.FullTest => FullTest,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    /// <summary>
    /// Lấy tất cả workflows
    /// </summary>
    public static IEnumerable<WorkflowDefinition> GetAll()
    {
        yield return UsedLaptopBuying;
        yield return PeriodicMaintenance;
        yield return FullTest;
    }
}
