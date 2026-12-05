namespace LaptopTesterPro.Core.Services;

public static class DisplayQualityEvaluator
{
    private static readonly (float X, float Y)[] SrgbPrimaries =
    [
        (0.640f, 0.330f),
        (0.300f, 0.600f),
        (0.150f, 0.060f),
    ];

    public static DisplayQualityResult Evaluate(DisplayInfo display)
    {
        var panel = display.Panel ?? new PanelInfo("Unknown", "Unknown", "", "", 0, 0);
        var codes = new List<string>();
        var score = 0;

        var nativeWidth = panel.NativeWidth > 0 ? panel.NativeWidth : display.Width;
        var nativeHeight = panel.NativeHeight > 0 ? panel.NativeHeight : display.Height;

        score += AddResolutionEvidence(nativeWidth, nativeHeight, codes);
        score += AddPixelDensityEvidence(panel, nativeWidth, nativeHeight, codes);
        score += AddRefreshEvidence(display.RefreshRate, panel.PreferredRefreshRateHz, codes);
        score += AddPanelTechnologyEvidence(panel.PanelType, codes);
        score += AddColorDepthAndHdrEvidence(panel.Capability, codes);
        score += AddGamutEvidence(panel.Capability, codes);

        var hasIdentity = !string.IsNullOrWhiteSpace(panel.ModelName) ||
                          (!string.IsNullOrWhiteSpace(panel.ManufacturerCode) && panel.ManufacturerCode != "Unknown");
        var hasCapability = panel.Capability != null;
        var hasPanelType = panel.PanelType != "Unknown";
        var confidence = hasIdentity && hasCapability && hasPanelType
            ? DisplayQualityConfidence.High
            : hasIdentity || hasCapability || hasPanelType
                ? DisplayQualityConfidence.Medium
                : DisplayQualityConfidence.Low;

        if (!hasIdentity && !hasCapability && !hasPanelType)
        {
            return new DisplayQualityResult(
                Math.Min(score, 100),
                DisplayQualityConfidence.Low,
                DisplayQualityVerdict.InsufficientData,
                ["evidence.insufficient"]);
        }

        if (confidence == DisplayQualityConfidence.Low && score < 50)
        {
            return new DisplayQualityResult(
                Math.Min(score, 100),
                confidence,
                DisplayQualityVerdict.InsufficientData,
                codes.Append("evidence.low").ToArray());
        }

        score = Math.Clamp(score, 0, 100);
        var verdict = score switch
        {
            >= 80 => DisplayQualityVerdict.Excellent,
            >= 66 => DisplayQualityVerdict.Good,
            >= 52 => DisplayQualityVerdict.Average,
            >= 38 => DisplayQualityVerdict.Basic,
            _ => DisplayQualityVerdict.Limited,
        };

        return new DisplayQualityResult(score, confidence, verdict, codes);
    }

    private static int AddResolutionEvidence(int width, int height, List<string> codes)
    {
        if (width <= 0 || height <= 0)
        {
            codes.Add("resolution.unknown");
            return 0;
        }

        if (width >= 3840)
        {
            codes.Add("resolution.4k");
            return 25;
        }

        if (width >= 2560)
        {
            codes.Add("resolution.qhd");
            return 21;
        }

        if (width >= 1920)
        {
            codes.Add("resolution.fhd");
            return 16;
        }

        codes.Add("resolution.subhd");
        return 5;
    }

    private static int AddPixelDensityEvidence(PanelInfo panel, int width, int height, List<string> codes)
    {
        if (panel.DiagonalInches <= 0 || width <= 0 || height <= 0)
        {
            codes.Add("density.unknown");
            return 3;
        }

        var pixelsPerInch = Math.Sqrt((double)width * width + (double)height * height) / panel.DiagonalInches;
        if (pixelsPerInch >= 220)
        {
            codes.Add("density.high");
            return 15;
        }

        if (pixelsPerInch >= 160)
        {
            codes.Add("density.good");
            return 12;
        }

        if (pixelsPerInch >= 130)
        {
            codes.Add("density.standard");
            return 9;
        }

        codes.Add("density.low");
        return 3;
    }

    private static int AddRefreshEvidence(double currentHz, double preferredHz, List<string> codes)
    {
        var hz = Math.Max(currentHz, preferredHz);
        if (hz >= 120)
        {
            codes.Add("refresh.high");
            return 15;
        }

        if (hz >= 90)
        {
            codes.Add("refresh.good");
            return 11;
        }

        if (hz >= 60)
        {
            codes.Add("refresh.standard");
            return 7;
        }

        codes.Add("refresh.low");
        return 2;
    }

    private static int AddPanelTechnologyEvidence(string panelType, List<string> codes)
    {
        var normalized = panelType.ToUpperInvariant();
        if (normalized.Contains("OLED"))
        {
            codes.Add("panel.oled");
            return 14;
        }

        if (normalized.Contains("IPS"))
        {
            codes.Add("panel.ips");
            return 14;
        }

        if (normalized.Contains("VA"))
        {
            codes.Add("panel.va");
            return 10;
        }

        if (normalized.Contains("TN"))
        {
            codes.Add("panel.tn");
            return 4;
        }

        codes.Add("panel.unknown");
        return 4;
    }

    private static int AddColorDepthAndHdrEvidence(DisplayCapability? capability, List<string> codes)
    {
        if (capability == null)
        {
            codes.Add("capability.missing");
            return 9;
        }

        var score = capability.BitsPerColor switch
        {
            >= 10 => 15,
            >= 8 => 8,
            > 0 => 3,
            _ => 5,
        };
        codes.Add(capability.BitsPerColor switch
        {
            >= 10 => "color.deep",
            >= 8 => "color.standard",
            > 0 => "color.limited",
            _ => "color.unknown",
        });

        var fullFrameLuminance = capability.MaxFullFrameLuminance;
        if (capability.Hdr || fullFrameLuminance >= 600f)
        {
            codes.Add("hdr.reported");
            score += 0;
        }
        else if (fullFrameLuminance >= 350f)
        {
            codes.Add("luminance.bright");
            score += 0;
        }

        return score;
    }

    private static int AddGamutEvidence(DisplayCapability? capability, List<string> codes)
    {
        if (capability == null ||
            capability.RedPrimaryX <= 0 || capability.RedPrimaryY <= 0 ||
            capability.GreenPrimaryX <= 0 || capability.GreenPrimaryY <= 0 ||
            capability.BluePrimaryX <= 0 || capability.BluePrimaryY <= 0)
        {
            codes.Add("gamut.unknown");
            return 3;
        }

        var panelArea = TriangleArea(
            (capability.RedPrimaryX, capability.RedPrimaryY),
            (capability.GreenPrimaryX, capability.GreenPrimaryY),
            (capability.BluePrimaryX, capability.BluePrimaryY));
        var srgbArea = TriangleArea(SrgbPrimaries[0], SrgbPrimaries[1], SrgbPrimaries[2]);
        var ratio = srgbArea == 0 ? 0 : panelArea / srgbArea;
        if (ratio >= 1.20f)
        {
            codes.Add("gamut.wide");
            return 10;
        }

        if (ratio >= 1.02f)
        {
            codes.Add("gamut.extended");
            return 8;
        }

        if (ratio >= 0.92f)
        {
            codes.Add("gamut.srgb");
            return 6;
        }

        codes.Add("gamut.narrow");
        return 2;
    }

    private static float TriangleArea((float X, float Y) a, (float X, float Y) b, (float X, float Y) c)
    {
        return MathF.Abs(
            (a.X * (b.Y - c.Y)) +
            (b.X * (c.Y - a.Y)) +
            (c.X * (a.Y - b.Y))) / 2f;
    }
}
