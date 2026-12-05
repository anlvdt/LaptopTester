using FluentAssertions;
using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.Tests.Services;

public class DisplayQualityEvaluatorTests
{
    [Fact]
    public void Evaluate_ClassifiesHighEndEvidenceAsExcellent()
    {
        var display = CreateDisplay(
            width: 3840,
            height: 2160,
            refreshRate: 120,
            panelType: "OLED",
            modelName: "LQ156Z1JW01",
            diagonalInches: 15.6,
            capability: new DisplayCapability(
                BitsPerColor: 10,
                ColorSpace: "RGB_FULL_G2084_NONE_P2020",
                Hdr: true,
                RedPrimaryX: 0.680f,
                RedPrimaryY: 0.320f,
                GreenPrimaryX: 0.265f,
                GreenPrimaryY: 0.690f,
                BluePrimaryX: 0.150f,
                BluePrimaryY: 0.060f,
                WhitePointX: 0.3127f,
                WhitePointY: 0.3290f,
                MinLuminance: 0.005f,
                MaxLuminance: 800f,
                MaxFullFrameLuminance: 600f));

        var result = DisplayQualityEvaluator.Evaluate(display);

        result.Verdict.Should().Be(DisplayQualityVerdict.Excellent);
        result.Confidence.Should().Be(DisplayQualityConfidence.High);
        result.Score.Should().BeGreaterThanOrEqualTo(80);
        result.EvidenceCodes.Should().Contain("hdr.reported");
    }

    [Fact]
    public void Evaluate_ReturnsInsufficientDataWhenOnlyOsModeIsKnown()
    {
        var display = new DisplayInfo(
            "Primary display",
            1920,
            1080,
            60,
            32,
            true);

        var result = DisplayQualityEvaluator.Evaluate(display);

        result.Verdict.Should().Be(DisplayQualityVerdict.InsufficientData);
        result.Confidence.Should().Be(DisplayQualityConfidence.Low);
    }

    [Fact]
    public void Evaluate_DoesNotOverrateLowEndEvidenceWithoutCapability()
    {
        var display = CreateDisplay(
            width: 1366,
            height: 768,
            refreshRate: 60,
            panelType: "TN",
            modelName: "N136BGE-EA2",
            diagonalInches: 13.6);

        var result = DisplayQualityEvaluator.Evaluate(display);

        result.Verdict.Should().BeOneOf(DisplayQualityVerdict.Limited, DisplayQualityVerdict.Basic);
        result.Score.Should().BeLessThan(52);
    }

    private static DisplayInfo CreateDisplay(
        int width,
        int height,
        int refreshRate,
        string panelType = "Unknown",
        string modelName = "",
        double diagonalInches = 0,
        DisplayCapability? capability = null)
    {
        return new DisplayInfo(
            "Primary display",
            width,
            height,
            refreshRate,
            32,
            true,
            new PanelInfo(
                ManufacturerCode: "BOE",
                ManufacturerName: "BOE Technology",
                ProductCode: "0876",
                SerialNumber: "",
                ManufactureYear: 2022,
                ManufactureWeek: 22,
                PanelType: panelType,
                ModelName: modelName,
                DiagonalInches: diagonalInches,
                Capability: capability));
    }
}
