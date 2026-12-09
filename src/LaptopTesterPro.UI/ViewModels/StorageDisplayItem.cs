namespace LaptopTesterPro.UI.ViewModels;

/// <summary>
/// Item hiển thị ổ cứng với thông tin đã format
/// </summary>
public class StorageDisplayItem
{
    public string Model { get; set; } = "";
    public string Type { get; set; } = "";  // NVMe, SATA SSD, HDD, USB...
    public string SizeText { get; set; } = "";  // "512 GB"
    public string Details { get; set; } = "";  // "NVMe • Fixed hard disk media"
    public long CapacityBytes { get; set; }
    public bool IsInternal { get; set; }

    public override string ToString() =>
        string.IsNullOrWhiteSpace(Details)
            ? $"{Model} ({SizeText})"
            : $"{Model} ({SizeText}) — {Details}";
}
