using FluentAssertions;

namespace LaptopTesterPro.Tests.Services;

public class OpenSourcePolicyTests
{
    private static readonly string RepoRoot = FindRepoRoot();

    [Fact]
    public void LicenseFile_ShouldUseGnuGplV3()
    {
        var licensePath = Path.Combine(RepoRoot, "LICENSE");
        File.Exists(licensePath).Should().BeTrue("root LICENSE file must exist for open-source release");

        var content = File.ReadAllText(licensePath);
        content.Should().Contain("GNU GENERAL PUBLIC LICENSE");
        content.Should().Contain("Version 3, 29 June 2007");
    }

    [Fact]
    public void DesktopSource_ShouldNotContainAffiliatePaymentAdsOrLicenseGates()
    {
        var forbiddenTokens = new[]
        {
            string.Concat("s.", "sho", "pee.vn"),
            string.Concat("coll", "shp.com"),
            string.Concat("09768", "96621"),
            string.Concat("036012", "6996868"),
            string.Concat("Sponsored", "Banner"),
            string.Concat("Upgrade", "Dialog"),
        };

        var sourceRoots = new[]
        {
            Path.Combine(RepoRoot, "src", "LaptopTesterPro.Core"),
            Path.Combine(RepoRoot, "src", "LaptopTesterPro.UI"),
        };

        var violations = new List<string>();
        foreach (var root in sourceRoots)
        {
            foreach (var file in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories))
            {
                var ext = Path.GetExtension(file);
                if (ext is not ".cs" and not ".xaml")
                    continue;
                if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) ||
                    file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
                    continue;

                var content = File.ReadAllText(file);
                foreach (var token in forbiddenTokens)
                {
                    if (content.Contains(token, StringComparison.OrdinalIgnoreCase))
                    {
                        violations.Add($"{Path.GetRelativePath(RepoRoot, file)}: {token}");
                    }
                }
            }
        }

        violations.Should().BeEmpty("open-source GPL-3.0 release must not ship ads, affiliate links, or license gates");
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "src", "LaptopTesterPro.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate repository root containing src/LaptopTesterPro.sln.");
    }
}
