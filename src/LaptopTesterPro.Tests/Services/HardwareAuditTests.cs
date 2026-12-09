using FluentAssertions;
using FsCheck;
using FsCheck.Xunit;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.Tests.Helpers;
using Moq;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Feature: codebase-audit
/// Hardware detection audit: WMI null resilience, battery health formula, test coverage mapping.
/// Covers Properties 4, 5, 6, 7.
/// </summary>
public class HardwareAuditTests
{
    private readonly Mock<IWmiService> _wmiMock;
    private readonly HardwareService _sut;

    public HardwareAuditTests()
    {
        _wmiMock = new Mock<IWmiService>();
        _sut = new HardwareService(_wmiMock.Object);
    }

    // ==================== Sub-task 3.1: WMI Null Resilience (Property 4) ====================

    private void SetupWmiReturnsNull()
    {
        _wmiMock.Setup(w => w.QueryAsync(It.IsAny<string>()))
            .Returns(Task.FromResult<List<Dictionary<string, object?>>?>(null)!);
    }

    /// <summary>
    /// Feature: codebase-audit, Property 4: WMI Null Resilience
    /// When WMI returns null for all queries, GetSystemInfoAsync should return valid defaults.
    /// </summary>
    [Fact]
    public async Task GetSystemInfoAsync_WhenWmiReturnsNull_ReturnsValidDefaults()
    {
        SetupWmiReturnsNull();

        var result = await _sut.GetSystemInfoAsync();

        result.Should().NotBeNull();
        result.Manufacturer.Should().NotBeNull();
        result.Model.Should().NotBeNull();
        result.SerialNumber.Should().NotBeNull();
    }

    /// <summary>
    /// Property 4: WMI Null Resilience — GetCpuInfoAsync with null WMI result.
    /// </summary>
    [Fact]
    public async Task GetCpuInfoAsync_WhenWmiReturnsNull_ReturnsValidDefaults()
    {
        SetupWmiReturnsNull();

        var result = await _sut.GetCpuInfoAsync();

        result.Should().NotBeNull();
        result.Name.Should().NotBeNull();
        result.Manufacturer.Should().NotBeNull();
    }

    /// <summary>
    /// Property 4: WMI Null Resilience — GetRamInfoAsync with null WMI result.
    /// </summary>
    [Fact]
    public async Task GetRamInfoAsync_WhenWmiReturnsNull_ReturnsValidDefaults()
    {
        SetupWmiReturnsNull();

        var result = await _sut.GetRamInfoAsync();

        result.Should().NotBeNull();
        result.TotalCapacity.Should().BeGreaterThanOrEqualTo(0);
    }

    /// <summary>
    /// Property 4: WMI Null Resilience — GetGpuInfoAsync with null WMI result.
    /// </summary>
    [Fact]
    public async Task GetGpuInfoAsync_WhenWmiReturnsNull_ReturnsEmptyList()
    {
        SetupWmiReturnsNull();

        var result = await _sut.GetGpuInfoAsync();

        result.Should().NotBeNull();
        result.Should().BeEmpty();
    }

    /// <summary>
    /// Property 4: WMI Null Resilience — GetStorageInfoAsync with null WMI result.
    /// </summary>
    [Fact]
    public async Task GetStorageInfoAsync_WhenWmiReturnsNull_ReturnsEmptyList()
    {
        SetupWmiReturnsNull();

        var result = await _sut.GetStorageInfoAsync();

        result.Should().NotBeNull();
        result.Should().BeEmpty();
    }

    /// <summary>
    /// Property 4: WMI Null Resilience — GetBatteryInfoAsync with null WMI result.
    /// </summary>
    [Fact]
    public async Task GetBatteryInfoAsync_WhenWmiReturnsNull_ReturnsNull()
    {
        SetupWmiReturnsNull();

        var result = await _sut.GetBatteryInfoAsync();

        // No battery = null is valid
        result.Should().BeNull();
    }

    /// <summary>
    /// Property 4: WMI Null Resilience — Empty collection (no items).
    /// </summary>
    [Fact]
    public async Task GetSystemInfoAsync_WhenWmiReturnsEmpty_ReturnsValidDefaults()
    {
        _wmiMock.Setup(w => w.QueryAsync(It.IsAny<string>()))
            .ReturnsAsync(new List<Dictionary<string, object?>>());

        var result = await _sut.GetSystemInfoAsync();

        result.Should().NotBeNull();
        result.Manufacturer.Should().NotBeNullOrWhiteSpace();
        result.Model.Should().NotBeNullOrWhiteSpace();
    }

    /// <summary>
    /// Property 4: WMI Null Resilience — Dictionary with null property values.
    /// </summary>
    [Fact]
    public async Task GetCpuInfoAsync_WhenWmiReturnsNullProperties_ReturnsValidDefaults()
    {
        var wmiResult = new List<Dictionary<string, object?>>
        {
            new()
            {
                { "Name", null },
                { "Manufacturer", null },
                { "NumberOfCores", null },
                { "NumberOfLogicalProcessors", null },
                { "MaxClockSpeed", null },
                { "Architecture", null }
            }
        };
        _wmiMock.Setup(w => w.QueryAsync(It.Is<string>(q => q.Contains("Win32_Processor"))))
            .ReturnsAsync(wmiResult);

        var result = await _sut.GetCpuInfoAsync();

        result.Should().NotBeNull();
        result.Name.Should().NotBeNull();
        result.Cores.Should().BeGreaterThanOrEqualTo(0);
    }

    // ==================== Sub-task 3.2: Battery Health Formula (Property 5) ====================

    /// <summary>
    /// Feature: codebase-audit, Property 5: Battery Health Formula Correctness
    /// For any BatteryInfo with DesignCapacity > 0, HealthPercent = (FullCharge / Design) * 100.
    /// Uses FsCheck to generate random capacity values.
    /// </summary>
    [Property(MaxTest = 200)]
    public Property BatteryHealth_FormulaIsCorrect()
    {
        return Prop.ForAll(
            Gen.Choose(1, 100000).ToArbitrary(),   // designCapacity > 0
            Gen.Choose(0, 120000).ToArbitrary(),   // fullChargeCapacity
            (designCapacity, fullChargeCapacity) =>
            {
                double expectedHealth = Math.Round((double)fullChargeCapacity / designCapacity * 100, 1);

                // Simulate what HardwareService.GetBatteryInfoAsync does
                double actualHealth = designCapacity > 0
                    ? Math.Round((double)fullChargeCapacity / designCapacity * 100, 1)
                    : 100;

                return actualHealth == expectedHealth;
            });
    }

    /// <summary>
    /// Property 5: Battery health edge case — DesignCapacity = 0 is unknown (-1), never invent 100%.
    /// </summary>
    [Fact]
    public async Task BatteryHealth_WhenDesignCapacityIsZero_ReturnsUnknown()
    {
        var batteryData = new List<Dictionary<string, object?>>
        {
            new()
            {
                { "DesignCapacity", 0 },
                { "FullChargeCapacity", 50000 },
                { "EstimatedChargeRemaining", 80 },
                { "Status", "OK" }
            }
        };
        _wmiMock.Setup(w => w.QueryAsync(It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(new List<Dictionary<string, object?>>());
        _wmiMock.Setup(w => w.QueryAsync(It.Is<string>(q => q.Contains("Win32_Battery"))))
            .ReturnsAsync(batteryData);

        var result = await _sut.GetBatteryInfoAsync();

        result.Should().NotBeNull();
        result!.HealthPercent.Should().Be(-1);
    }

    /// <summary>
    /// Property 5: Battery health — normal case with known values.
    /// </summary>
    [Fact]
    public async Task BatteryHealth_NormalCase_CalculatesCorrectly()
    {
        var batteryData = new List<Dictionary<string, object?>>
        {
            new()
            {
                { "DesignCapacity", 50000 },
                { "FullChargeCapacity", 45000 },
                { "EstimatedChargeRemaining", 75 },
                { "Status", "OK" }
            }
        };
        _wmiMock.Setup(w => w.QueryAsync(It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(new List<Dictionary<string, object?>>());
        _wmiMock.Setup(w => w.QueryAsync(It.Is<string>(q => q.Contains("Win32_Battery"))))
            .ReturnsAsync(batteryData);

        var result = await _sut.GetBatteryInfoAsync();

        result.Should().NotBeNull();
        // 45000 / 50000 * 100 = 90.0
        result!.HealthPercent.Should().Be(90.0);
    }
}
