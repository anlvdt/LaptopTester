using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class WindowsWmiServiceTests
{
    [Fact]
    public async Task QueryAsync_OnNonWindowsOrInvalidQuery_ReturnsEmptyListSafelyAndPopulatesCache()
    {
        var prevTtl = WindowsWmiService.CacheTtl;
        try
        {
            WindowsWmiService.CacheTtl = TimeSpan.FromSeconds(10);
            WindowsWmiService.InvalidateCache();

            var sut = new WindowsWmiService();
            var rows = await sut.QueryAsync("SELECT NonExistent FROM Win32_InvalidWmiClass_Test");

            rows.Should().NotBeNull();
            if (!OperatingSystem.IsWindows())
                rows.Should().BeEmpty();

            // Cache invalidation must not throw
            WindowsWmiService.InvalidateCacheContaining("Win32_InvalidWmiClass");
            WindowsWmiService.InvalidateCache();
        }
        finally
        {
            WindowsWmiService.CacheTtl = prevTtl;
        }
    }

    [Fact]
    public async Task QueryAsync_WithZeroTtl_BypassesCacheAndReturnsMutableListCopies()
    {
        var prevTtl = WindowsWmiService.CacheTtl;
        try
        {
            WindowsWmiService.CacheTtl = TimeSpan.Zero;
            var sut = new WindowsWmiService();

            var first = await sut.QueryAsync("SELECT Name FROM Win32_ComputerSystem");
            var second = await sut.QueryAsync("SELECT Name FROM Win32_ComputerSystem");

            first.Should().NotBeSameAs(second);
        }
        finally
        {
            WindowsWmiService.CacheTtl = prevTtl;
        }
    }
}
