namespace LaptopTesterPro.UI.ViewModels;

/// <summary>
/// Shared model for displaying AI-generated advice in structured sections.
/// Used across multiple ViewModels (Battery, Hardware, Benchmark, Storage, etc.).
/// </summary>
public class AiAdviceSection
{
    public string Icon { get; set; } = "";
    public string Title { get; set; } = "";
    public string Content { get; set; } = "";
    /// <summary>
    /// Color key for the section icon/accent. Values: "Info", "Success", "Warning", "Error".
    /// </summary>
    public string IconColor { get; set; } = "Info";

    public override string ToString() =>
        string.IsNullOrWhiteSpace(Content) ? Title : $"{Title}: {Content}";
}
