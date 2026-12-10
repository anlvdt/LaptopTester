namespace LaptopTesterPro.Core.Models;

/// <summary>
/// Joins manufacturer and model for display without repeating the vendor
/// (e.g. "HP" + "HP EliteBook 820 G3" → "HP EliteBook 820 G3", not "HP HP EliteBook 820 G3").
/// </summary>
public static class DeviceName
{
    // WMI vendor strings whose product names use a shorter brand prefix.
    private static readonly Dictionary<string, string> BrandAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Hewlett-Packard"] = "HP",
        ["ASUSTeK COMPUTER INC."] = "ASUS",
        ["Micro-Star International Co., Ltd."] = "MSI",
        ["Dell Inc."] = "Dell",
    };

    public static string Combine(string? manufacturer, string? model)
    {
        var maker = (manufacturer ?? "").Trim();
        var product = (model ?? "").Trim();
        if (maker.Length == 0) return product;
        if (product.Length == 0) return maker;
        if (StartsWithBrand(product, maker)) return product;
        if (BrandAliases.TryGetValue(maker, out var alias) && StartsWithBrand(product, alias)) return product;
        var firstWord = maker.Split(' ', ',')[0];
        if (firstWord.Length >= 2 && StartsWithBrand(product, firstWord)) return product;
        return $"{maker} {product}";
    }

    private static bool StartsWithBrand(string product, string brand) =>
        product.StartsWith(brand, StringComparison.OrdinalIgnoreCase) &&
        (product.Length == brand.Length || !char.IsLetterOrDigit(product[brand.Length]));
}
