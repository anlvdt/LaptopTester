using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests;

public class HardwareDetectionTests
{
    private readonly HardwareReferenceDatabase _refDb = new(new LocalizationService());

    [Theory]
    [InlineData("Intel Core Ultra 5 225U", "Intel Core Ultra 5 225U", "Mobile Ultrabook")]
    [InlineData("Intel(R) Core(TM) Ultra 5 225U", "Intel Core Ultra 5 225U", "Mobile Ultrabook")]
    [InlineData("Intel Core i5-1340P", "Intel Core i5-1340P", "Mobile Ultrabook")] // Now in DB
    [InlineData("Some Unknown CPU XYZ", null, null)] // Actually not in DB
    [InlineData("Intel Core i7-13700H", "Intel Core i7-13700H", "Mobile High-End")]
    public void GetCpuReference_ShouldFindCorrectCpu(string input, string? expectedName, string? expectedTier)
    {
        var result = _refDb.GetCpuReference(input);
        
        if (expectedName == null)
        {
            Assert.Null(result);
        }
        else
        {
            Assert.NotNull(result);
            Assert.Equal(expectedName, result.Name);
            Assert.Equal(expectedTier, result.Tier);
        }
    }

    [Theory]
    [InlineData("Intel Graphics", "Intel Graphics (Core Ultra)", "Integrated Mid")]
    [InlineData("Intel(R) Graphics", "Intel Graphics (Core Ultra)", "Integrated Mid")]
    [InlineData("Intel Arc Graphics", "Intel Arc Graphics (Meteor Lake)", "Integrated Mid")]
    [InlineData("NVIDIA GeForce RTX 4060", "NVIDIA GeForce RTX 4060", "Desktop Entry")]
    public void GetGpuReference_ShouldFindCorrectGpu(string input, string expectedName, string expectedTier)
    {
        var result = _refDb.GetGpuReference(input);
        
        Assert.NotNull(result);
        Assert.Equal(expectedName, result.Name);
        Assert.Equal(expectedTier, result.Tier);
    }
}
