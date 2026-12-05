using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class WindowsWmiCacheTests
{
    [Fact]
    public void InvalidateCache_DoesNotThrow()
    {
        var act = () => WindowsWmiService.InvalidateCache();
        act.Should().NotThrow();
    }

    [Fact]
    public void InvalidateCacheContaining_DoesNotThrow()
    {
        var act = () => WindowsWmiService.InvalidateCacheContaining("Win32_Processor");
        act.Should().NotThrow();
    }

    [Fact]
    public void CacheTtl_DefaultIsPositive()
    {
        WindowsWmiService.CacheTtl.Should().BePositive();
        WindowsWmiService.QueryTimeout.Should().BePositive();
    }

    [Fact]
    public async Task QueryAsync_EmptyOnNonMatchingClass_ReturnsEmptyList()
    {
        // Unknown class should fail-soft to empty, not throw
        var sut = new WindowsWmiService();
        var result = await sut.QueryAsync("SELECT * FROM NonExistent_Class_XYZ_12345");
        result.Should().NotBeNull();
        result.Should().BeEmpty();
    }
}
