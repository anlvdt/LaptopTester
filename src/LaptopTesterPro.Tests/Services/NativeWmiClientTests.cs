using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class NativeWmiClientTests
{
    [Fact]
    public void NormalizeScope_StripsLocalMachinePrefixAndDefaults()
    {
        Assert.Equal(@"root\CIMV2", NativeWmiClient.NormalizeScope(null));
        Assert.Equal(@"root\CIMV2", NativeWmiClient.NormalizeScope("   "));
        Assert.Equal(@"root\cimv2", NativeWmiClient.NormalizeScope(@"\\.\root\cimv2"));
        Assert.Equal(@"root\WMI", NativeWmiClient.NormalizeScope(@"root\WMI"));
    }

    [Fact]
    public void NormalizeCimValue_HandlesUnsignedAndArrayCimTypes()
    {
        Assert.Null(NativeWmiClient.NormalizeCimValue(null, 8));
        Assert.Null(NativeWmiClient.NormalizeCimValue(DBNull.Value, 8));

        // CIM_UINT64 (21) and CIM_SINT64 (20) come back from COM WMI as decimal strings
        Assert.Equal(256_000_000_000UL, NativeWmiClient.NormalizeCimValue("256000000000", 21));
        Assert.Equal(-42L, NativeWmiClient.NormalizeCimValue("-42", 20));

        // CIM_UINT32 (19) when high bit is set arrives from VARIANT VT_I4 as negative int
        Assert.Equal(0x80000001u, NativeWmiClient.NormalizeCimValue(unchecked((int)0x80000001), 19));

        // CIM_UINT16 (18)
        Assert.Equal((ushort)65000, NativeWmiClient.NormalizeCimValue(65000, 18));

        // CIM_UINT16 array (0x2000 | 18) such as WmiMonitorID strings
        var convertedUshorts = NativeWmiClient.NormalizeCimValue(new int[] { 65, 66, 0 }, 0x2000 | 18);
        Assert.Equal(new ushort[] { 65, 66, 0 }, Assert.IsType<ushort[]>(convertedUshorts));

        // CIM_UINT8 array (0x2000 | 17)
        var convertedBytes = NativeWmiClient.NormalizeCimValue(new object[] { (byte)1, (byte)2 }, 0x2000 | 17);
        Assert.Equal(new byte[] { 1, 2 }, Assert.IsType<byte[]>(convertedBytes));

        // CIM_STRING array (0x2000 | 8)
        var convertedStrings = NativeWmiClient.NormalizeCimValue(new object[] { "a", "b" }, 0x2000 | 8);
        Assert.Equal(new[] { "a", "b" }, Assert.IsType<string[]>(convertedStrings));

        // CIM_CHAR16 (103): MSFT_Partition.DriveLetter comes back from WMI COM as VT_I2 (short 67 for 'C')
        Assert.Equal('C', NativeWmiClient.NormalizeCimValue((short)67, 103));
        Assert.Equal('D', NativeWmiClient.NormalizeCimValue((ushort)68, 103));
        Assert.Equal('E', NativeWmiClient.NormalizeCimValue("E", 103));

        var convertedChars = NativeWmiClient.NormalizeCimValue(new short[] { 67, 68 }, 0x2000 | 103);
        Assert.Equal(new[] { 'C', 'D' }, Assert.IsType<char[]>(convertedChars));
    }

    [Fact]
    public void CanConnect_AndLiveQueries_WorkWithoutSystemManagement()
    {
        if (!OperatingSystem.IsWindows())
            return;

        Assert.True(NativeWmiClient.CanConnect(@"root\CIMV2"));

        var sysRows = NativeWmiClient.Query("SELECT Manufacturer, Model FROM Win32_ComputerSystem");
        Assert.NotEmpty(sysRows);
        Assert.False(string.IsNullOrWhiteSpace(sysRows[0]["Manufacturer"]?.ToString()));

        var cpuRows = NativeWmiClient.Query("SELECT Name, NumberOfCores FROM Win32_Processor");
        Assert.NotEmpty(cpuRows);
        Assert.False(string.IsNullOrWhiteSpace(cpuRows[0]["Name"]?.ToString()));

        var diskRows = NativeWmiClient.Query("SELECT Index, Model, Size FROM Win32_DiskDrive");
        Assert.NotEmpty(diskRows);
        Assert.Contains(diskRows, r => r.GetValueOrDefault("Size") is ulong size && size > 0);

        var monitorRows = NativeWmiClient.Query("SELECT ManufacturerName FROM WmiMonitorID", @"root\WMI");
        Assert.NotEmpty(monitorRows);
        Assert.Contains(monitorRows, r => r.GetValueOrDefault("ManufacturerName") is ushort[]);

        var physRows = NativeWmiClient.Query("SELECT DeviceId, FriendlyName FROM MSFT_PhysicalDisk", @"root\Microsoft\Windows\Storage");
        Assert.NotEmpty(physRows);
    }

    [Fact]
    public async Task WindowsWmiService_UsesNativeWmiClient_EndToEnd()
    {
        if (!OperatingSystem.IsWindows())
            return;

        WindowsWmiService.InvalidateCache();
        var svc = new WindowsWmiService();
        var osRows = await svc.QueryAsync("SELECT Caption, Version FROM Win32_OperatingSystem");

        Assert.NotEmpty(osRows);
        Assert.False(string.IsNullOrWhiteSpace(osRows[0].GetValueOrDefault("Caption")?.ToString()));
    }

    private sealed class EmptyStubWmiService : IWmiService
    {
        public Task<List<Dictionary<string, object?>>> QueryAsync(string query)
            => Task.FromResult(new List<Dictionary<string, object?>>());

        public Task<List<Dictionary<string, object?>>> QueryAsync(string query, string scope)
            => Task.FromResult(new List<Dictionary<string, object?>>());
    }

    [Fact]
    public async Task HardwareService_FallsBackToRegistry_WhenWmiReturnsEmpty()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var bios = HardwareService.ReadBiosRegistryFallback();
        Assert.True(
            !string.IsNullOrWhiteSpace(bios.Manufacturer) || !string.IsNullOrWhiteSpace(bios.Model),
            "Expected HKLM\\HARDWARE\\DESCRIPTION\\System\\BIOS to expose manufacturer or model on Windows.");

        var cpuReg = HardwareService.ReadCpuRegistryFallback();
        Assert.False(string.IsNullOrWhiteSpace(cpuReg.Name));
        Assert.True(cpuReg.MaxClockMHz > 0);

        var hw = new HardwareService(new EmptyStubWmiService());
        var sysInfo = await hw.GetSystemInfoAsync();
        var cpuInfo = await hw.GetCpuInfoAsync();

        Assert.NotEqual("Unknown", sysInfo.Manufacturer);
        Assert.NotEqual("Unknown", sysInfo.Model);
        Assert.NotEqual("Unknown", cpuInfo.Name);
        Assert.True(cpuInfo.Threads > 0);
        Assert.True(cpuInfo.MaxClockSpeed > 0);
    }

    [Fact]
    public void DashboardViewModel_TryGetDisplayResolutionWin32_DoesNotThrowAndFormatsWidthXHeight()
    {
        var res = DashboardViewModel.TryGetDisplayResolutionWin32();
        Assert.NotNull(res);
        if (!string.IsNullOrEmpty(res))
        {
            Assert.Contains(" x ", res);
        }
    }
}
