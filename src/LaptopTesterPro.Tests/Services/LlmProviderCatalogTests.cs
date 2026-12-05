using FluentAssertions;
using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.Tests.Services;

public class LlmProviderCatalogTests
{
    [Theory]
    [InlineData(LlmProviderCatalog.Cloudflare)]
    [InlineData(LlmProviderCatalog.Groq)]
    [InlineData(LlmProviderCatalog.OpenRouter)]
    [InlineData(LlmProviderCatalog.Gemini)]
    [InlineData(LlmProviderCatalog.OpenAI)]
    [InlineData(LlmProviderCatalog.Grok)]
    [InlineData(LlmProviderCatalog.NvidiaNim)]
    [InlineData(LlmProviderCatalog.Custom)]
    public void Get_returns_known_provider(string id)
    {
        var def = LlmProviderCatalog.Get(id);
        def.Id.Should().Be(id);
        def.DisplayName.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void FreeTierSuggestions_includes_groq_cloudflare_openrouter_gemini()
    {
        var free = LlmProviderCatalog.FreeTierSuggestions;
        free.Should().NotBeEmpty();
        free.Select(p => p.Id).Should().Contain(new[]
        {
            LlmProviderCatalog.Groq,
            LlmProviderCatalog.Cloudflare,
            LlmProviderCatalog.OpenRouter,
            LlmProviderCatalog.Gemini
        });
        free.Should().OnlyContain(p => p.IsFreeTier);
    }

    [Fact]
    public void BuildEndpoint_groq_and_openrouter()
    {
        LlmProviderCatalog.BuildEndpoint(
                LlmProviderCatalog.Get(LlmProviderCatalog.Groq), null, null, "llama-3.3-70b-versatile")
            .Should().Be("https://api.groq.com/openai/v1/chat/completions");
        LlmProviderCatalog.BuildEndpoint(
                LlmProviderCatalog.Get(LlmProviderCatalog.OpenRouter), null, null, "openrouter/free")
            .Should().Be("https://openrouter.ai/api/v1/chat/completions");
    }

    [Fact]
    public void BuildEndpoint_cloudflare_includes_account_and_model()
    {
        var def = LlmProviderCatalog.Get(LlmProviderCatalog.Cloudflare);
        var url = LlmProviderCatalog.BuildEndpoint(def, "acc123", null, "@cf/meta/llama-3.1-8b-instruct");
        url.Should().Contain("acc123");
        url.Should().Contain("/ai/run/");
        url.Should().Contain("llama-3.1-8b-instruct");
    }

    [Fact]
    public void BuildEndpoint_openai_appends_chat_completions()
    {
        var def = LlmProviderCatalog.Get(LlmProviderCatalog.OpenAI);
        var url = LlmProviderCatalog.BuildEndpoint(def, null, null, "gpt-4o-mini");
        url.Should().Be("https://api.openai.com/v1/chat/completions");
    }

    [Fact]
    public void BuildEndpoint_grok_uses_xai_host()
    {
        var def = LlmProviderCatalog.Get(LlmProviderCatalog.Grok);
        var url = LlmProviderCatalog.BuildEndpoint(def, null, null, "grok-3-mini");
        url.Should().StartWith("https://api.x.ai/v1");
        url.Should().EndWith("/chat/completions");
    }

    [Fact]
    public void BuildEndpoint_nim_uses_nvidia_host()
    {
        var def = LlmProviderCatalog.Get(LlmProviderCatalog.NvidiaNim);
        var url = LlmProviderCatalog.BuildEndpoint(def, null, null, "meta/llama-3.1-8b-instruct");
        url.Should().Contain("integrate.api.nvidia.com");
    }

    [Fact]
    public void BuildEndpoint_custom_requires_base_url()
    {
        var def = LlmProviderCatalog.Get(LlmProviderCatalog.Custom);
        LlmProviderCatalog.BuildEndpoint(def, null, "", "model").Should().BeEmpty();
        LlmProviderCatalog.BuildEndpoint(def, null, "http://localhost:11434/v1", "llama3")
            .Should().Be("http://localhost:11434/v1/chat/completions");
        // Already full path
        LlmProviderCatalog.BuildEndpoint(def, null, "https://openrouter.ai/api/v1/chat/completions", "x")
            .Should().Be("https://openrouter.ai/api/v1/chat/completions");
    }

    [Fact]
    public void IsConfigured_cloudflare_needs_account_and_key()
    {
        var def = LlmProviderCatalog.Get(LlmProviderCatalog.Cloudflare);
        LlmProviderCatalog.IsConfigured(def, true, "tok", "acc", null, null).Should().BeTrue();
        LlmProviderCatalog.IsConfigured(def, true, "tok", "", null, null).Should().BeFalse();
        LlmProviderCatalog.IsConfigured(def, false, "tok", "acc", null, null).Should().BeFalse();
    }

    [Fact]
    public void IsConfigured_openai_needs_key_only()
    {
        var def = LlmProviderCatalog.Get(LlmProviderCatalog.OpenAI);
        LlmProviderCatalog.IsConfigured(def, true, "sk-test", null, null, null).Should().BeTrue();
        LlmProviderCatalog.IsConfigured(def, true, "", null, null, null).Should().BeFalse();
    }

    [Fact]
    public void BuildRequestJson_openai_includes_model()
    {
        var def = LlmProviderCatalog.Get(LlmProviderCatalog.Grok);
        var json = LlmProviderCatalog.BuildRequestJson(def, "grok-3-mini", "sys", "user");
        json.Should().Contain("\"model\"");
        json.Should().Contain("grok-3-mini");
        json.Should().Contain("messages");
    }

    [Fact]
    public void ExtractAssistantText_cloudflare_shape()
    {
        var json = """{"success":true,"result":{"response":"Xin chào"}}""";
        LlmProviderCatalog.ExtractAssistantText(json).Should().Be("Xin chào");
    }

    [Fact]
    public void ExtractAssistantText_openai_shape()
    {
        var json = """{"choices":[{"message":{"role":"assistant","content":"Hello from GPT"}}]}""";
        LlmProviderCatalog.ExtractAssistantText(json).Should().Be("Hello from GPT");
    }

    [Fact]
    public void ExtractAssistantText_invalid_returns_null()
    {
        LlmProviderCatalog.ExtractAssistantText("not-json").Should().BeNull();
        LlmProviderCatalog.ExtractAssistantText("{}").Should().BeNull();
    }
}
