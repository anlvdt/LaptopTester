namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Generates sample documents (RTF, CSV, plain text) for battery stress test workloads.
/// Extracted from BatteryTestService to improve separation of concerns.
/// </summary>
public static class BatteryDocumentGenerator
{
    /// <summary>
    /// Generate sample text for CPU-simulated office work.
    /// </summary>
    public static string GenerateSampleText()
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < 100; i++)
        {
            sb.AppendLine("LaptopTester Battery Test Data - Simulating User Workload...");
            sb.AppendLine("The quick brown fox jumps over the lazy dog. 1234567890");
            sb.AppendLine("Lorem ipsum dolor sit amet, consectetur adipiscing elit.");
        }
        return sb.ToString();
    }

    /// <summary>
    /// Generate a valid RTF document that Word can open natively.
    /// </summary>
    public static string GenerateRtfContent()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(@"{\rtf1\ansi\deff0");
        sb.AppendLine(@"{\fonttbl{\f0 Calibri;}}");
        sb.AppendLine(@"\f0\fs24");
        sb.AppendLine(@"\b LaptopTester - Battery Stress Test Document\b0\par");
        sb.AppendLine(@"\par");
        for (int i = 0; i < 50; i++)
        {
            sb.AppendLine($@"Paragraph {i + 1}: The quick brown fox jumps over the lazy dog. Lorem ipsum dolor sit amet, consectetur adipiscing elit. Sed do eiusmod tempor incididunt ut labore et dolore magna aliqua.\par");
        }
        sb.AppendLine("}");
        return sb.ToString();
    }

    /// <summary>
    /// Generate a valid CSV document that Excel can open natively.
    /// </summary>
    public static string GenerateCsvContent()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("ID,Timestamp,CPU Load,Memory Used,Battery %,Wattage,Temperature");
        var rng = new Random();
        for (int i = 0; i < 200; i++)
        {
            var ts = DateTime.Now.AddSeconds(-i * 5).ToString("yyyy-MM-dd HH:mm:ss");
            sb.AppendLine($"{i + 1},{ts},{rng.Next(20, 100)},{rng.Next(30, 90)},{rng.Next(20, 100)},{rng.NextDouble() * 30 + 5:F1},{rng.Next(40, 85)}");
        }
        return sb.ToString();
    }
}
