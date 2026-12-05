namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Evaluates what can be established from locally reported panel metadata.
/// EDID is self-reported and may be overridden, so this evaluator never claims
/// that a panel is factory-original or OEM genuine without an external OEM record.
/// </summary>
public static class PanelProvenanceEvaluator
{
    public static PanelProvenanceResult Evaluate(
        DisplayInfo display,
        bool isVirtualMachine = false,
        bool isRemoteSession = false)
    {
        if (isVirtualMachine || isRemoteSession)
        {
            return new PanelProvenanceResult(
                PanelProvenanceStatus.UnverifiableEnvironment,
                DisplayQualityConfidence.Low,
                [isVirtualMachine ? "environment.virtual" : "environment.remote"]);
        }

        var panel = display.Panel;
        if (panel == null || !HasIdentity(panel))
        {
            return new PanelProvenanceResult(
                PanelProvenanceStatus.InsufficientData,
                DisplayQualityConfidence.Low,
                ["identity.missing", "authenticity.unverified"]);
        }

        if (panel.MetadataSource == PanelMetadataSource.EdidOverride)
        {
            return new PanelProvenanceResult(
                PanelProvenanceStatus.MetadataModified,
                DisplayQualityConfidence.Low,
                ["edid.override", "identity.detected", "authenticity.unverified"]);
        }

        var evidence = panel.MetadataSource == PanelMetadataSource.Edid
            ? new[] { "edid.valid", "identity.detected", "authenticity.unverified" }
            : new[] { "metadata.source.unknown", "identity.detected", "authenticity.unverified" };
        return new PanelProvenanceResult(
            PanelProvenanceStatus.IdentityDetected,
            DisplayQualityConfidence.Medium,
            evidence);
    }

    public static bool HasIdentity(PanelInfo? panel)
    {
        if (panel == null)
        {
            return false;
        }

        var manufacturerKnown = !string.IsNullOrWhiteSpace(panel.ManufacturerCode) &&
                                !panel.ManufacturerCode.Equals("Unknown", StringComparison.OrdinalIgnoreCase);
        var productKnown = !string.IsNullOrWhiteSpace(panel.ProductCode);
        var modelKnown = !string.IsNullOrWhiteSpace(panel.ModelName);
        return modelKnown || manufacturerKnown && productKnown;
    }
}
