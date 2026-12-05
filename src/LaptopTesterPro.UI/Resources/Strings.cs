namespace LaptopTesterPro.UI.Resources;

/// <summary>
/// Centralized string resources for UI - English default
/// </summary>
public static class Strings
{
    // Navigation
    public const string NavHardware = "Hardware";
    public const string NavAntiFake = "Anti-Fake";
    public const string NavKeyboard = "Keyboard Test";
    public const string NavTemperature = "Temperature";

    // Hardware View
    public const string HardwareTitle = "Hardware Information";
    public const string HardwareSubtitle = "Scan and display detailed computer hardware information";
    public const string ScanHardware = "Scan Hardware";
    public const string SystemInfo = "System";
    public const string Manufacturer = "Manufacturer:";
    public const string BatteryHealth = "Health:";

    // Anti-Fake View
    public const string AntiFakeTitle = "Anti-Fake Detection";
    public const string AntiFakeSubtitle = "Detect software and signs of hardware specification spoofing";
    public const string ScanForSpoofing = "Scan for Spoofing";
    public const string RiskLevel = "Risk Level";
    public const string SuspiciousSoftware = "Suspicious Software Detected";
    public const string DetectionDetails = "Detection Details";
    public const string NoSpoofingDetected = "No spoofing signs detected";
    public const string Component = "Component:";
    public const string Issue = "Issue:";
    public const string Level = "Level:";

    // Keyboard Test View
    public const string KeyboardTitle = "Keyboard Test";
    public const string KeyboardSubtitle = "Test each key on the keyboard - no need to press Fn for function keys";
    public const string StartTest = "Start Test";
    public const string StopTest = "Stop Test";
    public const string TestedCount = "Tested:";
    public const string KeysUnit = "keys";
    public const string KeyboardHint = "Press each key to test. Pressed keys will turn green.";

    // Temperature View
    public const string TemperatureTitle = "Temperature Monitor";
    public const string TemperatureSubtitle = "Monitor CPU, GPU and other component temperatures in real-time";
    public const string ReadOnce = "Read Once";
    public const string StartMonitoring = "Start Monitoring";
    public const string StopMonitoring = "Stop Monitoring";

    // Status Messages
    public const string Scanning = "Scanning...";
    public const string ScanningHardware = "Scanning hardware...";
    public const string AnalyzingSpoofing = "Analyzing and detecting spoofing...";
    public const string SuspiciousDetected = "Suspicious signs detected!";
    public const string NoSpoofing = "No spoofing detected";
    public const string Error = "Error:";
}
