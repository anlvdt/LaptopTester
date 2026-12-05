namespace LaptopTesterPro.UI.ViewModels;

/// <summary>
/// Represents a single point in the battery drain history chart.
/// </summary>
public record BatteryDrainPoint(DateTime Time, int ChargePercent, double Wattage);
