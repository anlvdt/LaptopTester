using LaptopTesterPro.Core.Services;
using FluentAssertions;

namespace LaptopTesterPro.Tests.Services;

public class EdidParserTests
{
    [Fact]
    public void TryParse_ReadsManufacturerModelTimingAndPhysicalSize()
    {
        var edid = CreateValidEdid();
        SetDetailedTiming(edid);
        SetTextDescriptor(edid, 90, 0xFC, "NT140FHM-N41");
        FinalizeChecksum(edid);

        var parsed = EdidParser.TryParse(edid, out var result);

        parsed.Should().BeTrue();
        result.ManufacturerCode.Should().Be("BOE");
        result.ProductCode.Should().Be("0876");
        result.ModelName.Should().Be("NT140FHM-N41");
        result.ManufactureYear.Should().Be(2022);
        result.ManufactureWeek.Should().Be(22);
        result.NativeWidth.Should().Be(1920);
        result.NativeHeight.Should().Be(1080);
        result.PhysicalWidthMm.Should().Be(309);
        result.PhysicalHeightMm.Should().Be(173);
        result.PreferredRefreshRateHz.Should().BeApproximately(60, 0.01);
        result.DiagonalInches.Should().BeApproximately(13.9, 0.05);
    }

    [Fact]
    public void TryParse_RejectsInvalidChecksum()
    {
        var edid = CreateValidEdid();
        edid[127] ^= 0xFF;

        EdidParser.TryParse(edid, out _).Should().BeFalse();
    }

    [Fact]
    public void DetectPanelType_OnlyAcceptsExplicitTechnologyNames()
    {
        EdidParser.DetectPanelType("BOE NV140FHM-N41").Should().Be("Unknown");
        EdidParser.DetectPanelType("SDC 4152 OLED").Should().Be("OLED");
    }

    [Fact]
    public void TryParse_UsesLowerNibbleOfByte14ForHeightMm_IgnoringByte15BorderNoise()
    {
        var edid = CreateValidEdid();
        const int offset = 54;
        // 148.5 MHz, 1920 x 1080
        edid[offset + 0] = 0x02;
        edid[offset + 1] = 0x3A;
        edid[offset + 2] = 0x80;
        edid[offset + 3] = 0x18;
        edid[offset + 4] = 0x71;
        edid[offset + 5] = 0x38;
        edid[offset + 6] = 0x2D;
        edid[offset + 7] = 0x40;
        // Width = 600mm (0x258 -> low=0x58, upper nibble=0x2), Height = 345mm (0x159 -> low=0x59, lower nibble=0x1)
        edid[offset + 12] = 0x58;
        edid[offset + 13] = 0x59;
        edid[offset + 14] = 0x21;
        edid[offset + 15] = 0xAA; // horizontal border noise — must NOT corrupt PhysicalHeightMm
        FinalizeChecksum(edid);

        EdidParser.TryParse(edid, out var result).Should().BeTrue();
        result.PhysicalWidthMm.Should().Be(600);
        result.PhysicalHeightMm.Should().Be(345);
    }

    [Fact]
    public void TryParse_SkipsZeroPixelClockDescriptorBlocks_AndReturnsZeroWhenAllAreZero()
    {
        var edid = CreateValidEdid();
        // Block 54 is a monitor name text descriptor (pixelClock == 0) with non-zero bytes at 12..14
        SetTextDescriptor(edid, 54, 0xFC, "DUMMY-NAME-123");
        // Block 72 has the actual DTD (1920x1080, 309x173mm)
        const int offset72 = 72;
        edid[offset72 + 0] = 0x02;
        edid[offset72 + 1] = 0x3A;
        edid[offset72 + 2] = 0x80;
        edid[offset72 + 3] = 0x18;
        edid[offset72 + 4] = 0x71;
        edid[offset72 + 5] = 0x38;
        edid[offset72 + 6] = 0x2D;
        edid[offset72 + 7] = 0x40;
        edid[offset72 + 12] = 0x35;
        edid[offset72 + 13] = 0xAD;
        edid[offset72 + 14] = 0x10;
        FinalizeChecksum(edid);

        EdidParser.TryParse(edid, out var withDtdAt72).Should().BeTrue();
        withDtdAt72.NativeWidth.Should().Be(1920);
        withDtdAt72.NativeHeight.Should().Be(1080);
        withDtdAt72.PhysicalWidthMm.Should().Be(309);
        withDtdAt72.PhysicalHeightMm.Should().Be(173);

        // Now zero out pixelClock across all DTDs — must yield 0 dimensions & 0 refresh
        var noDtd = CreateValidEdid();
        SetTextDescriptor(noDtd, 54, 0xFC, "NO-TIMING-123");
        noDtd[54 + 12] = 0xFF;
        noDtd[54 + 13] = 0xFF;
        noDtd[54 + 14] = 0xFF;
        FinalizeChecksum(noDtd);

        EdidParser.TryParse(noDtd, out var emptyTiming).Should().BeTrue();
        emptyTiming.NativeWidth.Should().Be(0);
        emptyTiming.PhysicalWidthMm.Should().Be(0);
        emptyTiming.PhysicalHeightMm.Should().Be(0);
        emptyTiming.PreferredRefreshRateHz.Should().Be(0);
    }

    private static byte[] CreateValidEdid()
    {
        var edid = new byte[128];
        edid[0] = 0x00;
        edid.AsSpan(1, 6).Fill(0xFF);
        // BOE: B = 2, O = 15, E = 5 encoded as five-bit fields.
        edid[8] = 0x09;
        edid[9] = 0xE5;
        edid[10] = 0x76;
        edid[11] = 0x08;
        edid[16] = 22;
        edid[17] = 32;
        return edid;
    }

    private static void SetDetailedTiming(byte[] edid)
    {
        const int offset = 54;
        // 148.5 MHz, 1920 x 1080, 309 mm x 173 mm.
        edid[offset + 0] = 0x02;
        edid[offset + 1] = 0x3A;
        edid[offset + 2] = 0x80;
        edid[offset + 3] = 0x18;
        edid[offset + 4] = 0x71;
        edid[offset + 5] = 0x38;
        edid[offset + 6] = 0x2D;
        edid[offset + 7] = 0x40;
        edid[offset + 12] = 0x35;
        edid[offset + 13] = 0xAD;
        edid[offset + 14] = 0x10;
    }

    private static void SetTextDescriptor(byte[] edid, int offset, byte tag, string value)
    {
        var bytes = System.Text.Encoding.ASCII.GetBytes(value);
        edid[offset] = 0;
        edid[offset + 1] = 0;
        edid[offset + 2] = 0;
        edid[offset + 3] = tag;
        edid[offset + 4] = 0;
        bytes.CopyTo(edid, offset + 5);
    }

    private static void FinalizeChecksum(byte[] edid)
    {
        edid[127] = (byte)((256 - edid.Take(127).Sum(value => value)) % 256);
    }
}
