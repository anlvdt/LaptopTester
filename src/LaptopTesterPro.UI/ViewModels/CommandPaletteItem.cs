namespace LaptopTesterPro.UI.ViewModels;

/// <summary>Navigable destination shown in the Ctrl+K command palette.</summary>
public sealed class CommandPaletteItem
{
    public required string Page { get; init; }
    public required string Title { get; init; }
    public required string Category { get; init; }
    public required string Keywords { get; init; }
    public string IconGlyph { get; init; } = "\uE8A5";
    public string? Subtitle { get; init; }

    public string SearchBlob => $"{Title} {Category} {Keywords} {Page} {Subtitle}".ToLowerInvariant();

    public override string ToString() =>
        string.IsNullOrWhiteSpace(Subtitle)
            ? $"{Title} ({Category})"
            : $"{Title} — {Subtitle} ({Category})";
}
