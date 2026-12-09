using System.Buffers.Binary;
using System.Text;

namespace LaptopTesterPro.Core.Services;

internal sealed record ParsedEdid(
    string ManufacturerCode,
    string ProductCode,
    string SerialNumber,
    int ManufactureYear,
    int ManufactureWeek,
    string PanelType,
    string ModelName,
    ushort NativeWidth,
    ushort NativeHeight,
    double DiagonalInches,
    int PhysicalWidthMm,
    int PhysicalHeightMm,
    double PreferredRefreshRateHz);

internal static class EdidParser
{
    private static readonly Dictionary<string, string> ManufacturerNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AUO"] = "AU Optronics",
        ["BNQ"] = "BenQ",
        ["BOE"] = "BOE Technology",
        ["CMN"] = "Chi Mei Innolux",
        ["CSO"] = "CSOT",
        ["HKC"] = "HKC Display",
        ["IVO"] = "InfoVision Optoelectronics",
        ["JDI"] = "Japan Display",
        ["LGD"] = "LG Display",
        ["LPL"] = "LG Philips LCD",
        ["SHP"] = "Sharp",
        ["SDC"] = "Samsung Display",
        ["TMX"] = "Tianma Microelectronics",
    };

    public static bool TryParse(byte[]? edid, out ParsedEdid result)
    {
        result = new ParsedEdid("Unknown", "", "", 0, 0, "Unknown", "", 0, 0, 0, 0, 0, 0);
        if (edid is null || edid.Length < 128 || edid.AsSpan(0, 8).SequenceEqual(new byte[] { 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x00 }) == false)
        {
            return false;
        }

        if (edid.Take(128).Sum(b => b) % 256 != 0)
        {
            return false;
        }

        var manufacturerCode = DecodeManufacturerCode(BinaryPrimitives.ReadUInt16BigEndian(edid.AsSpan(8)));
        var productCode = BinaryPrimitives.ReadUInt16LittleEndian(edid.AsSpan(10)).ToString("X4", System.Globalization.CultureInfo.InvariantCulture);
        var numericSerial = BinaryPrimitives.ReadUInt32LittleEndian(edid.AsSpan(12));
        var manufactureYear = 1990 + edid[17];
        var descriptors = ReadDescriptors(edid);

        var preferred = FindPreferredDetailedTiming(edid);
        var physicalWidthMm = Math.Max(preferred.WidthMm, 0);
        var physicalHeightMm = Math.Max(preferred.HeightMm, 0);
        var diagonal = Math.Sqrt((double)physicalWidthMm * physicalWidthMm + (double)physicalHeightMm * physicalHeightMm) / 25.4;
        var serialText = descriptors.FirstOrDefault(x => x.Tag == 0xFF).Text;
        var modelName = descriptors.FirstOrDefault(x => x.Tag == 0xFC).Text;
        var descriptiveText = string.Join(' ', descriptors.Where(x => x.Tag == 0xFE).Select(x => x.Text));

        result = new ParsedEdid(
            manufacturerCode,
            productCode,
            string.IsNullOrWhiteSpace(serialText) ? numericSerial.ToString(System.Globalization.CultureInfo.InvariantCulture) : serialText,
            manufactureYear,
            edid[16],
            DetectPanelType($"{modelName} {descriptiveText}"),
            modelName,
            preferred.HorizontalActivePixels,
            preferred.VerticalActivePixels,
            diagonal,
            physicalWidthMm,
            physicalHeightMm,
            preferred.RefreshRateHz);
        return true;
    }

    public static string DetectPanelType(string text)
    {
        if (System.Text.RegularExpressions.Regex.IsMatch(text, @"\b(?:AMOLED|OLED)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        {
            return "OLED";
        }

        foreach (var panelType in (string[])["IPS", "TN", "VA"])
        {
            if (System.Text.RegularExpressions.Regex.IsMatch(text, $@"\b{panelType}\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            {
                return panelType;
            }
        }

        return "Unknown";
    }

    public static string GetManufacturerName(string code)
    {
        return ManufacturerNames.TryGetValue(code, out var name) ? name : code;
    }

    private static string DecodeManufacturerCode(ushort value)
    {
        Span<char> letters = stackalloc char[3];
        for (var index = 0; index < letters.Length; index++)
        {
            var shift = 10 - (index * 5);
            letters[index] = (char)('A' + (((value >> shift) & 0x1F) - 1));
        }

        return new string(letters);
    }

    private static List<(byte Tag, string Text)> ReadDescriptors(byte[] edid)
    {
        var results = new List<(byte Tag, string Text)>();
        for (var offset = 54; offset <= 108; offset += 18)
        {
            if (edid[offset] != 0 || edid[offset + 1] != 0 || edid[offset + 2] != 0)
            {
                continue;
            }

            var tag = edid[offset + 3];
            if (tag is not (0xFC or 0xFE or 0xFF))
            {
                continue;
            }

            var bytes = edid.Skip(offset + 5).Take(13).TakeWhile(b => b is not 0x00 and not 0x0A).ToArray();
            var text = Encoding.ASCII.GetString(bytes).Trim();
            if (!string.IsNullOrWhiteSpace(text))
            {
                results.Add((tag, text));
            }
        }

        return results;
    }

    private static DetailedTiming FindPreferredDetailedTiming(byte[] edid)
    {
        for (var offset = 54; offset <= 108; offset += 18)
        {
            var block = edid.AsSpan(offset, 18);
            if (BinaryPrimitives.ReadUInt16LittleEndian(block) == 0)
                continue;

            var timing = ParseDetailedTiming(block);
            if (timing.HorizontalActivePixels > 0 && timing.VerticalActivePixels > 0)
                return timing;
        }

        return default;
    }

    private static DetailedTiming ParseDetailedTiming(ReadOnlySpan<byte> block)
    {
        var rawPixelClock = BinaryPrimitives.ReadUInt16LittleEndian(block);
        if (rawPixelClock == 0)
        {
            return default;
        }

        var pixelClockHz = rawPixelClock * 10_000d;
        var horizontalBlanking = ((block[4] & 0x0F) << 8) | block[3];
        var verticalBlanking = ((block[7] & 0x0F) << 8) | block[6];
        var widthMm = ((block[14] & 0xF0) << 4) | block[12];
        var heightMm = ((block[14] & 0x0F) << 8) | block[13];
        ushort horizontalActive = (ushort)(((block[4] & 0xF0) << 4) | block[2]);
        ushort verticalActive = (ushort)(((block[7] & 0xF0) << 4) | block[5]);
        double refresh = 0;
        if (horizontalActive > 0 && verticalActive > 0)
        {
            refresh = pixelClockHz / ((horizontalActive + horizontalBlanking) * (verticalActive + verticalBlanking));
        }

        return new DetailedTiming(horizontalActive, verticalActive, widthMm, heightMm, Math.Round(refresh, 3));
    }

    private readonly record struct DetailedTiming(
        ushort HorizontalActivePixels,
        ushort VerticalActivePixels,
        int WidthMm,
        int HeightMm,
        double RefreshRateHz);
}
