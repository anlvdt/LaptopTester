namespace LaptopTesterPro.UI.ViewModels;

/// <summary>
/// Represents a single point in the battery drain history chart.
/// </summary>
public record BatteryDrainPoint(DateTime Time, int ChargePercent, double Wattage)
{
    public override string ToString() => $"{Time:HH:mm:ss} — {ChargePercent}% ({Wattage:F1} W)";
}
