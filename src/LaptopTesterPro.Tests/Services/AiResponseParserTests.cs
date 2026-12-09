using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class AiResponseParserTests
{
    [Fact]
    public void Parse_WithVietnameseHeaders_ReturnsSections()
    {
        // Content must not contain any substring from SectionPatterns (e.g. CPU, GPU, RAM,
        // GAMING, CÔNG VIỆC, etc.) — parser uses Contains() on ALL lines.
        var input =
            "[ĐÁNH GIÁ TỔNG QUAN]\n" +
            "Thiết bị hoạt động ổn định.\n" +
            "\n" +
            "[KHUYẾN NGHỊ]\n" +
            "Nên thay pin mới.\n";

        var result = AiResponseParser.Parse(input);

        result.Should().HaveCount(2);
        result[0].Title.Should().Be("OVERALL ASSESSMENT");
        result[1].Title.Should().Be("RECOMMENDATION");
    }

    [Fact]
    public void Parse_WithVietnameseNoDiacritics_ReturnsSections()
    {
        var input =
            "[DANH GIA TONG QUAN]\n" +
            "Everything looks fine.\n" +
            "\n" +
            "[KHUYEN NGHI]\n" +
            "Consider replacing the battery.\n";

        var result = AiResponseParser.Parse(input);

        result.Should().HaveCount(2);
        result[0].Title.Should().Be("OVERALL ASSESSMENT");
        result[1].Title.Should().Be("RECOMMENDATION");
    }

    [Fact]
    public void Parse_WithEnglishHeaders_ReturnsSections()
    {
        var input =
            "[OVERALL ASSESSMENT]\n" +
            "The device looks good.\n" +
            "\n" +
            "[RECOMMENDATION]\n" +
            "Consider a new battery.\n" +
            "\n" +
            "[LIMITATIONS]\n" +
            "No major issues found.\n";

        var result = AiResponseParser.Parse(input);

        result.Should().HaveCount(3);
        result[0].Title.Should().Be("OVERALL ASSESSMENT");
        result[1].Title.Should().Be("RECOMMENDATION");
        result[2].Title.Should().Be("LIMITATIONS");
    }

    [Fact]
    public void Parse_WithMarkdownBoldHeaders_ReturnsSections()
    {
        var input =
            "**ĐÁNH GIÁ TỔNG QUAN**\n" +
            "The device is in great condition.\n" +
            "\n" +
            "**KHUYẾN NGHỊ**\n" +
            "Replace the old battery.\n";

        var result = AiResponseParser.Parse(input);

        result.Should().HaveCount(2);
        result[0].Title.Should().Be("OVERALL ASSESSMENT");
        result[1].Title.Should().Be("RECOMMENDATION");
    }

    [Fact]
    public void Parse_EmptyInput_ReturnsEmptyList()
    {
        var result = AiResponseParser.Parse("");
        result.Should().BeEmpty();
    }

    [Fact]
    public void Parse_NullInput_ReturnsEmptyList()
    {
        var result = AiResponseParser.Parse(null!);
        result.Should().BeEmpty();
    }

    [Fact]
    public void Parse_NoRecognizedHeaders_ReturnsEmptyList()
    {
        var input = "Just some plain text without any recognizable section headers at all.";

        var result = AiResponseParser.Parse(input);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Parse_SectionsHaveIconAndColor()
    {
        var input =
            "[ĐIỂM MẠNH]\n" +
            "Thiết bị xử lý nhanh.\n";

        var result = AiResponseParser.Parse(input);

        result.Should().HaveCount(1);
        var section = result[0];
        section.Icon.Should().NotBeNullOrEmpty();
        section.IconColor.Should().Be("Success");
        result[0].Title.Should().Be("STRENGTHS");
        result[0].Content.Should().Contain("xử lý");
    }

    [Fact]
    public void Parse_HardwareComponentHeaders_Work()
    {
        // Use single-word content that doesn't accidentally match other patterns
        var input =
            "[CPU]\n" +
            "The processor runs at high speeds.\n" +
            "\n" +
            "[SSD]\n" +
            "Drive reads at 7000 MB/s.\n";

        var result = AiResponseParser.Parse(input);

        result.Should().HaveCount(2);
        result[0].Title.Should().Be("CPU");
        result[1].Title.Should().Be("SSD");
    }

    [Fact]
    public void Parse_EmitsUniversalUnicodeIcons_WithoutPrivateUseAreaGlyphs()
    {
        var input =
            "[OVERALL ASSESSMENT]\n" +
            "Balanced machine.\n" +
            "[LIMITATIONS & NOTES]\n" +
            "None\n" +
            "[RECOMMENDATION]\n" +
            "Worth buying.\n";

        var result = AiResponseParser.Parse(input);

        result.Should().HaveCount(3);
        foreach (var section in result)
        {
            section.Icon.Should().NotBeNullOrEmpty();
            section.Icon.Any(ch => ch >= '\uE000' && ch <= '\uF8FF')
                .Should().BeFalse("WinPE lacks Segoe MDL2 Assets PUA glyphs");
        }
    }

    [Fact]
    public void AIAdvisorService_EnglishAntiHallucinationRules_ContainNoVietnameseLeaks()
    {
        var loc = new LocalizationService();
        loc.SetLanguage("en");
        var settingsMock = new Moq.Mock<ISettingsService>();
        settingsMock.SetupGet(s => s.Settings).Returns(new AppSettings());

        using var advisor = new AIAdvisorService(settingsMock.Object, loc);
        var method = typeof(AIAdvisorService).GetMethod(
            "GetAntiHallucinationRules",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var rules = (string)method.Invoke(advisor, null)!;

        rules.Should().NotContain("[HẠN CHẾ]");
        rules.Should().NotContain("[LỜI KHUYÊN]");
        rules.Should().NotContain("[ĐIỂM MẠNH]");
        rules.Should().NotContain("Dư dả");
        rules.Should().Contain("[RECOMMENDATION]");
    }

    [Fact]
    public void Parse_EnglishAnalysisPromptPluralAndAliasHeaders_AllParseAsDistinctSections()
    {
        var input =
            "[RECOMMENDATIONS]\n" +
            "Keep drivers updated.\n" +
            "[USAGE RECOMMENDATIONS]\n" +
            "Great for office work.\n" +
            "[SUITABLE WORKLOADS]\n" +
            "Coding and editing.\n" +
            "[SUITABLE GAMES]\n" +
            "Valorant.\n" +
            "[UNSUITABLE GAMES]\n" +
            "Cyberpunk 2077.\n" +
            "[UPGRADE SUGGESTIONS]\n" +
            "Add 16GB module.\n" +
            "[GAMING TIPS]\n" +
            "Plug in AC adapter.\n";

        var result = AiResponseParser.Parse(input);

        result.Select(s => s.Title).Should().Equal(
            "RECOMMENDATIONS",
            "USAGE RECOMMENDATIONS",
            "SUITABLE WORKLOADS",
            "SUITABLE GAMES",
            "UNSUITABLE GAMES",
            "UPGRADE SUGGESTIONS",
            "GAMING TIPS");
    }
}
