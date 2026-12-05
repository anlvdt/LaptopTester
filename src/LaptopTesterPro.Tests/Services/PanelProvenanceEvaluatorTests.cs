using FluentAssertions;
using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.Tests.Services;

public class PanelProvenanceEvaluatorTests
{
    [Fact]
    public void Evaluate_RejectsVirtualDisplayAsPhysicalPanelEvidence()
    {
        var result = PanelProvenanceEvaluator.Evaluate(CreateDisplay(), isVirtualMachine: true);

        result.Status.Should().Be(PanelProvenanceStatus.UnverifiableEnvironment);
        result.Confidence.Should().Be(DisplayQualityConfidence.Low);
        result.EvidenceCodes.Should().Contain("environment.virtual");
    }

    [Fact]
    public void Evaluate_DoesNotTreatCapabilityOnlyFallbackAsPanelIdentity()
    {
        var display = new DisplayInfo(
            "Unknown",
            3306,
            2092,
            60,
            32,
            true,
            new PanelInfo(
                "Unknown",
                "Unknown",
                "",
                "",
                0,
                0,
                Capability: CreateCapability()));

        var result = PanelProvenanceEvaluator.Evaluate(display);

        result.Status.Should().Be(PanelProvenanceStatus.InsufficientData);
        result.Confidence.Should().Be(DisplayQualityConfidence.Low);
        result.EvidenceCodes.Should().Contain("identity.missing");
    }

    [Fact]
    public void Evaluate_ReportsIdentityWithoutClaimingOemAuthenticity()
    {
        var result = PanelProvenanceEvaluator.Evaluate(CreateDisplay());

        result.Status.Should().Be(PanelProvenanceStatus.IdentityDetected);
        result.Confidence.Should().Be(DisplayQualityConfidence.Medium);
        result.EvidenceCodes.Should().Contain("authenticity.unverified");
    }

    [Fact]
    public void Evaluate_DowngradesOverriddenEdidMetadata()
    {
        var display = CreateDisplay(PanelMetadataSource.EdidOverride);

        var result = PanelProvenanceEvaluator.Evaluate(display);

        result.Status.Should().Be(PanelProvenanceStatus.MetadataModified);
        result.Confidence.Should().Be(DisplayQualityConfidence.Low);
        result.EvidenceCodes.Should().Contain("edid.override");
    }

    private static DisplayInfo CreateDisplay(PanelMetadataSource source = PanelMetadataSource.Edid)
    {
        return new DisplayInfo(
            "NT140FHM-N41",
            1920,
            1080,
            60,
            32,
            true,
            new PanelInfo(
                "BOE",
                "BOE Technology",
                "0876",
                "123456",
                2022,
                22,
                ModelName: "NT140FHM-N41",
                NativeWidth: 1920,
                NativeHeight: 1080,
                Capability: CreateCapability(),
                MetadataSource: source));
    }

    private static DisplayCapability CreateCapability()
    {
        return new DisplayCapability(
            8,
            "RgbFullG22NoneP709",
            false,
            0.640f,
            0.330f,
            0.300f,
            0.600f,
            0.150f,
            0.060f,
            0.3127f,
            0.3290f,
            0f,
            270f,
            270f);
    }
}
