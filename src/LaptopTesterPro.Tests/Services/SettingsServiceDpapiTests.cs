using FluentAssertions;
using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// DPAPI helpers are Windows-only. On non-Windows hosts Protect falls back to plaintext;
/// tests assert round-trip semantics without requiring a real DPAPI store.
/// </summary>
public class SettingsServiceDpapiTests
{
    [Fact]
    public void ProtectToken_Empty_ReturnsEmpty()
    {
        SettingsService.ProtectToken("").Should().BeEmpty();
        SettingsService.UnprotectToken("").Should().BeEmpty();
    }

    [Fact]
    public void UnprotectToken_LegacyPlaintext_PassesThrough()
    {
        const string plain = "cf-token-legacy-plaintext";
        SettingsService.UnprotectToken(plain).Should().Be(plain);
    }

    [Fact]
    public void ProtectThenUnprotect_RoundTrips()
    {
        const string plain = "cf-secret-token-roundtrip-42";

        var stored = SettingsService.ProtectToken(plain);
        var restored = SettingsService.UnprotectToken(stored);

        restored.Should().Be(plain);

        // On Windows the on-disk form is prefixed; on other hosts Protect may fall back to plaintext.
        if (OperatingSystem.IsWindows())
            stored.Should().StartWith(SettingsService.DpapiPrefix);
    }

    [Fact]
    public void ProtectToken_IdempotentOnAlreadyProtectedValue()
    {
        const string plain = "once-only";
        var once = SettingsService.ProtectToken(plain);
        var twice = SettingsService.ProtectToken(once);

        twice.Should().Be(once);
    }

    [Fact]
    public void TryUnprotectToken_ForeignDpapiBlob_ReturnsEmptyNotCiphertext()
    {
        const string foreign = "dpapi:AQAAANCMnd8BFdERjHoAwE/Cl+sBAAAA";
        SettingsService.TryUnprotectToken(foreign, out var plain).Should().BeFalse();
        plain.Should().BeEmpty();
        SettingsService.TryUnprotectToken("legacy-plain", out var legacy).Should().BeTrue();
        legacy.Should().Be("legacy-plain");
    }
}
