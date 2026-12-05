using FluentAssertions;
using LaptopTesterPro.Core.Services;
using System.Globalization;
using System.Reflection;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class StorageTestServiceTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new StorageTestService();
        sut.Should().NotBeNull();
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("vi-VN")]
    [InlineData("de-DE")]
    public void ParseDiskSpdXml_IsInvariantAcrossLocales(string cultureName)
    {
        const string xml = """
            <Results><TimeSpan><TestTimeSeconds>8.50</TestTimeSeconds><Thread><Target>
            <ReadBytes>8912896</ReadBytes><WriteBytes>4456448</WriteBytes>
            <ReadCount>850</ReadCount><WriteCount>425</WriteCount>
            </Target></Thread></TimeSpan></Results>
            """;
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            var method = typeof(DiskSpdHelper).GetMethod(
                "ParseDiskSpdXml", BindingFlags.Static | BindingFlags.NonPublic)!;
            var result = method.Invoke(null, new object[] { xml })!;
            var read = (double)result.GetType().GetProperty("ReadMBps")!.GetValue(result)!;

            read.Should().BeApproximately(1, 0.000001);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }
}
