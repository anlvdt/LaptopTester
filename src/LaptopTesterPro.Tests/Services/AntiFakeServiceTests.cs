using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.Core.Models;
using System.Reflection;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Integration tests for AntiFakeService
/// These are integration tests as they interact with real system resources
/// </summary>
public class AntiFakeServiceTests
{
    private readonly AntiFakeService _service;
    private readonly HardwareService _hardwareService;

    public AntiFakeServiceTests()
    {
        _service = new AntiFakeService();
        _hardwareService = new HardwareService();
    }

    [Fact]
    public async Task ScanForSpoofingAsync_ShouldReturnReport()
    {
        // Arrange
        var hardwareReport = await _hardwareService.GetFullReportAsync();

        // Act
        var result = await _service.ScanForSpoofingAsync(hardwareReport);

        // Assert
        result.Should().NotBeNull();
        result.Indicators.Should().NotBeNull();
        result.DetectedSpoofingSoftware.Should().NotBeNull();
    }

    [Fact]
    public async Task ScanForSpoofingAsync_ShouldHaveScanTime()
    {
        // Arrange
        var hardwareReport = await _hardwareService.GetFullReportAsync();

        // Act
        var result = await _service.ScanForSpoofingAsync(hardwareReport);

        // Assert
        result.ScanTime.Should().BeCloseTo(DateTime.Now, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task DetectSpoofingSoftwareAsync_ShouldReturnList()
    {
        // Act
        var result = await _service.DetectSpoofingSoftwareAsync();

        // Assert
        result.Should().NotBeNull();
    }

    [Theory]
    [InlineData(1985, 2026, false)]
    [InlineData(1990, 2026, true)]
    [InlineData(2015, 2026, true)]
    [InlineData(2027, 2026, true)]
    [InlineData(2028, 2026, false)]
    public void IsPlausiblePanelManufactureYear_ValidatesMetadataInsteadOfPanelAge(
        int panelYear,
        int currentYear,
        bool expected)
    {
        AntiFakeService.IsPlausiblePanelManufactureYear(panelYear, currentYear).Should().Be(expected);
    }

    [Theory]
    [InlineData("Intel(R) Core(TM) i9-8950HK CPU @ 2.90GHz", 6, 12)]
    [InlineData("Intel(R) Core(TM) i9-8950HK CPU @ 2.90GHz", 2, 4)]
    public void CrossValidateCpuSpecs_DoesNotInferCoreCountFromI9Tier(
        string name, int cores, int threads)
    {
        var cpu = new CpuInfo(name, "GenuineIntel", cores, threads, 4800, "x64");
        var method = typeof(AntiFakeService).GetMethod(
            "CrossValidateCpuSpecs", BindingFlags.Instance | BindingFlags.NonPublic)!;

        var result = method.Invoke(_service, new object[] { cpu });

        result.Should().BeNull("tier labels do not establish an exact SKU topology");
    }

    [Theory]
    [InlineData("Intel Core i5", "12th Gen Intel(R) Core(TM) i5-1235U", true)]
    [InlineData("Intel Core i5 (Detection may be limited by Windows)", "12th Gen Intel(R) Core(TM) i5-1235U", true)]
    [InlineData("AMD Ryzen 7 5800H", "12th Gen Intel(R) Core(TM) i5-1235U", false)]
    [InlineData("13th Gen Intel Core i7-13700H", "Intel Core i7-6500U", false)]
    [InlineData("AMD Ryzen 5 5600", "AMD Ryzen 5 5600H", false)]
    [InlineData("AMD Ryzen 7 5800X3D", "AMD Ryzen 7 5800X", false)]
    [InlineData("Intel(R) Core(TM) Ultra 7 Processor 155H", "Intel(R) Core(TM) Ultra 7 155H", true)]
    public void CompareCpuNames_HandlesShortAndDiagnosticSuffixedNames(
        string wmiName, string truthName, bool expectedMatch)
    {
        var method = typeof(AntiFakeService).GetMethod(
            "CompareCpuNames", BindingFlags.Instance | BindingFlags.NonPublic)!;

        ((bool)method.Invoke(_service, new object[] { wmiName, truthName })!).Should().Be(expectedMatch);
    }

    [Fact]
    public async Task CheckDisplayPanelAsync_WithNullBiosDate_StillCompletesAndChecksPlausibility()
    {
        var checkMethod = typeof(AntiFakeService).GetMethod(
            "CheckDisplayPanelAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var antiFakeWithDisplay = new AntiFakeService(new Moq.Mock<IWmiService>().Object, new DisplayTestService());

        var task = (Task)checkMethod.Invoke(antiFakeWithDisplay, new object?[] { null })!;
        await task;
        var resultObj = task.GetType().GetProperty("Result")!.GetValue(task);
        resultObj.Should().NotBeNull();
        AntiFakeService.IsPlausiblePanelManufactureYear(1989, 2026).Should().BeFalse();
        AntiFakeService.IsPlausiblePanelManufactureYear(2028, 2026).Should().BeFalse();
        AntiFakeService.IsPlausiblePanelManufactureYear(2024, 2026).Should().BeTrue();
    }

    [Fact]
    public void HardwareTruthSource_ParseSmbios_SupportsType4Length0x1A()
    {
        // SMBIOS header (8 bytes) + Type 4 structure (length 0x1A) + 2 strings + end terminator
        var s1 = System.Text.Encoding.ASCII.GetBytes("GenuineIntel\0");
        var s2 = System.Text.Encoding.ASCII.GetBytes("Intel(R) Core(TM) i5-8250U\0");
        var raw = new List<byte>
        {
            0, 2, 3, 0, // header metadata
            0, 0, 0, 0  // table length placeholder
        };

        var type4 = new byte[0x1A];
        type4[0] = 4;    // Type 4: Processor Information
        type4[1] = 0x1A; // SMBIOS 2.1-2.3 formatted length
        type4[0x07] = 1; // Manufacturer string index
        type4[0x10] = 2; // Processor Version string index
        raw.AddRange(type4);
        raw.AddRange(s1);
        raw.AddRange(s2);
        raw.Add(0); // end of string-set

        // End of table (Type 127)
        raw.AddRange(new byte[] { 127, 4, 0, 0, 0, 0 });

        var tableLen = BitConverter.GetBytes((uint)(raw.Count - 8));
        var bytes = raw.ToArray();
        Array.Copy(tableLen, 0, bytes, 4, 4);

        var parsed = HardwareTruthSource.ParseSmbios(bytes);
        parsed.ProcessorManufacturer.Should().Be("GenuineIntel");
        parsed.ProcessorVersion.Should().Be("Intel(R) Core(TM) i5-8250U");
    }
}
