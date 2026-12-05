using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class HardwareTruthSourceTests
{
    [Fact]
    public void ParseSmbios_Type0And1_ExtractsIdentity()
    {
        // Minimal synthetic RSMB buffer: header + Type0 + Type1 + End
        // Header: 4 bytes meta + uint32 length
        var table = BuildMinimalSmbiosTable();
        var id = HardwareTruthSource.ParseSmbios(table);

        id.BiosVersion.Should().Be("1.2.3");
        id.BiosVendor.Should().Be("ACME BIOS");
        id.SystemProductName.Should().Be("ProBook Test");
        id.SystemSerialNumber.Should().Be("SN12345");
        id.SystemManufacturer.Should().Be("ACME");
        id.ProcessorVersion.Should().Be("Snapdragon X Elite");
        id.ProcessorManufacturer.Should().Be("Qualcomm");
    }

    [Fact]
    public void ParseSmbios_EmptyBuffer_ReturnsEmptyIdentity()
    {
        var id = HardwareTruthSource.ParseSmbios(Array.Empty<byte>());
        id.BiosVersion.Should().BeNull();
        id.SystemSerialNumber.Should().BeNull();
    }

    [Fact]
    public void GetCpuBrandFromCpuid_DoesNotThrow()
    {
        // May be null on ARM64 CI agents — must never throw
        var act = () => HardwareTruthSource.GetCpuBrandFromCpuid();
        act.Should().NotThrow();
    }

    [Fact]
    public void GetInstalledMemoryDisplay_DoesNotThrow()
    {
        var act = () => HardwareTruthSource.GetInstalledMemoryDisplay();
        act.Should().NotThrow();
    }

    /// <summary>
    /// Build RSMB-style buffer with Type 0 (BIOS) and Type 1 (System).
    /// </summary>
    private static byte[] BuildMinimalSmbiosTable()
    {
        // Type 0 formatted area (0x12 bytes): type, length, handle(2), vendor idx, version idx, start seg(2), date idx, ...
        // Strings: "ACME BIOS\0" "1.2.3\0" "01/01/2024\0" \0
        var type0 = new List<byte>
        {
            0,    // type
            0x12, // length
            0, 0, // handle
            1,    // vendor string index
            2,    // version string index
            0, 0, // starting segment
            3,    // release date index
            0, 0, 0, 0, 0, 0, 0 // pad to 0x12
        };
        // pad length
        while (type0.Count < 0x12) type0.Add(0);
        type0[1] = (byte)type0.Count;

        // Avoid C# octal escapes like \001 — build string table with explicit null bytes
        var type0Strings = ConcatAscii("ACME BIOS", "1.2.3", "01/01/2024");

        // Type 1: type, length >= 0x19, mfg, product, version, serial, uuid(16)...
        var type1 = new List<byte>
        {
            1,    // type
            0x1B, // length
            1, 0, // handle
            1,    // manufacturer
            2,    // product
            3,    // version
            4,    // serial
        };
        // UUID 16 bytes non-zero
        type1.AddRange(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 });
        while (type1.Count < 0x1B) type1.Add(0);
        type1[1] = (byte)type1.Count;

        var type1Strings = ConcatAscii("ACME", "ProBook Test", "Version", "SN12345");

        // Type 4 Processor — length >= 0x21, manufacturer @0x07, version @0x10
        var type4 = new byte[0x21];
        type4[0] = 4;       // type
        type4[1] = 0x21;    // length
        type4[2] = 2; type4[3] = 0; // handle
        type4[0x04] = 1;    // socket string (unused in assert)
        type4[0x07] = 2;    // manufacturer string index
        type4[0x10] = 3;    // processor version string index
        var type4Strings = ConcatAscii("Socket 0", "Qualcomm", "Snapdragon X Elite");

        // End of table Type 127
        var end = new byte[] { 127, 4, 0, 0, 0, 0 }; // type, length, handle, double null strings

        var tableBody = new List<byte>();
        tableBody.AddRange(type0);
        tableBody.AddRange(type0Strings);
        tableBody.AddRange(type1);
        tableBody.AddRange(type1Strings);
        tableBody.AddRange(type4);
        tableBody.AddRange(type4Strings);
        tableBody.AddRange(end);

        var raw = new byte[8 + tableBody.Count];
        raw[0] = 0; // Used20CallingMethod
        raw[1] = 3; // major
        raw[2] = 2; // minor
        raw[3] = 0;
        BitConverter.GetBytes(tableBody.Count).CopyTo(raw, 4);
        tableBody.CopyTo(raw, 8);
        return raw;
    }

    private static byte[] ConcatAscii(params string[] parts)
    {
        var list = new List<byte>();
        foreach (var p in parts)
        {
            list.AddRange(System.Text.Encoding.ASCII.GetBytes(p));
            list.Add(0);
        }
        list.Add(0); // double-null terminator for string set
        return list.ToArray();
    }
}
