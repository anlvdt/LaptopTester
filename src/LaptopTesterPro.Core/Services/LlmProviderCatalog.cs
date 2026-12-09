using System.Text.Json;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Built-in LLM provider presets. Most hosts speak OpenAI Chat Completions.
/// Cloudflare Workers AI keeps its own account-scoped run endpoint.
/// Free-tier notes are guidance only — limits change; users should check the provider site.
/// </summary>
public static class LlmProviderCatalog
{
    public const string Cloudflare = "Cloudflare";
    public const string Groq = "Groq";
    public const string OpenRouter = "OpenRouter";
    public const string Gemini = "Gemini";
    public const string OpenAI = "OpenAI";
    public const string Grok = "Grok";
    public const string NvidiaNim = "NvidiaNim";
    public const string Custom = "Custom";

    public enum ApiStyle
    {
        CloudflareWorkersAi,
        OpenAiChatCompletions
    }

    public sealed record ProviderDef(
        string Id,
        string DisplayName,
        ApiStyle Style,
        bool NeedsAccountId,
        bool NeedsBaseUrl,
        string DefaultBaseUrl,
        string DefaultModel,
        string DocsUrl,
        string Description,
        bool IsFreeTier = false,
        string FreeTierNote = ""
    )
    {
        public override string ToString() => DisplayName;
    }

    public static readonly IReadOnlyList<ProviderDef> All = new[]
    {
        // ── Free-friendly presets (recommended first for shops) ────────────
        new ProviderDef(
            Id: Groq,
            DisplayName: "Groq (free, fast)",
            Style: ApiStyle.OpenAiChatCompletions,
            NeedsAccountId: false,
            NeedsBaseUrl: false,
            DefaultBaseUrl: "https://api.groq.com/openai/v1",
            DefaultModel: "llama-3.3-70b-versatile",
            DocsUrl: "https://console.groq.com/keys",
            Description: "OpenAI-compatible. Very fast LPU inference. Free developer tier (rate limits apply).",
            IsFreeTier: true,
            FreeTierNote: "Free API key · ~30 RPM · Llama 3.3 / Mixtral — ideal for AI Advisor"),

        new ProviderDef(
            Id: Cloudflare,
            DisplayName: "Cloudflare Workers AI (free)",
            Style: ApiStyle.CloudflareWorkersAi,
            NeedsAccountId: true,
            NeedsBaseUrl: false,
            DefaultBaseUrl: "https://api.cloudflare.com/client/v4",
            DefaultModel: "@cf/meta/llama-3.1-8b-instruct",
            DocsUrl: "https://dash.cloudflare.com/?to=/:account/ai/workers-ai",
            Description: "Free tier needs Account ID + API token. Workers AI run endpoint.",
            IsFreeTier: true,
            FreeTierNote: "Free · ~10k neurons/day · needs Account ID"),

        new ProviderDef(
            Id: OpenRouter,
            DisplayName: "OpenRouter (free models)",
            Style: ApiStyle.OpenAiChatCompletions,
            NeedsAccountId: false,
            NeedsBaseUrl: false,
            DefaultBaseUrl: "https://openrouter.ai/api/v1",
            DefaultModel: "openrouter/free",
            DocsUrl: "https://openrouter.ai/keys",
            Description: "One key → many free models (router). OpenAI-compatible. Daily free quota.",
            IsFreeTier: true,
            FreeTierNote: "Free model routes · ~50 req/day (higher after small top-up)"),

        new ProviderDef(
            Id: Gemini,
            DisplayName: "Google Gemini (free tier)",
            Style: ApiStyle.OpenAiChatCompletions,
            NeedsAccountId: false,
            NeedsBaseUrl: false,
            DefaultBaseUrl: "https://generativelanguage.googleapis.com/v1beta/openai",
            DefaultModel: "gemini-2.0-flash",
            DocsUrl: "https://aistudio.google.com/apikey",
            Description: "Gemini via OpenAI-compatible endpoint. Free AI Studio key (quota applies).",
            IsFreeTier: true,
            FreeTierNote: "Free AI Studio key · generous daily quota · multimodal-capable"),

        // ── Paid / commercial ───────────────────────────────────────────────
        new ProviderDef(
            Id: OpenAI,
            DisplayName: "OpenAI",
            Style: ApiStyle.OpenAiChatCompletions,
            NeedsAccountId: false,
            NeedsBaseUrl: false,
            DefaultBaseUrl: "https://api.openai.com/v1",
            DefaultModel: "gpt-4o-mini",
            DocsUrl: "https://platform.openai.com/api-keys",
            Description: "Official OpenAI Chat Completions API (paid after free trial if any).",
            IsFreeTier: false),

        new ProviderDef(
            Id: Grok,
            DisplayName: "Grok (xAI)",
            Style: ApiStyle.OpenAiChatCompletions,
            NeedsAccountId: false,
            NeedsBaseUrl: false,
            DefaultBaseUrl: "https://api.x.ai/v1",
            DefaultModel: "grok-3-mini",
            DocsUrl: "https://console.x.ai/",
            Description: "xAI Grok — OpenAI-compatible API.",
            IsFreeTier: false),

        new ProviderDef(
            Id: NvidiaNim,
            DisplayName: "NVIDIA NIM",
            Style: ApiStyle.OpenAiChatCompletions,
            NeedsAccountId: false,
            NeedsBaseUrl: false,
            DefaultBaseUrl: "https://integrate.api.nvidia.com/v1",
            DefaultModel: "meta/llama-3.1-8b-instruct",
            DocsUrl: "https://build.nvidia.com/",
            Description: "NVIDIA NIM / NGC integrate API (OpenAI-compatible). Free credits may apply on signup.",
            IsFreeTier: false,
            FreeTierNote: "Often includes trial credits on build.nvidia.com"),

        new ProviderDef(
            Id: Custom,
            DisplayName: "Custom (OpenAI-compatible)",
            Style: ApiStyle.OpenAiChatCompletions,
            NeedsAccountId: false,
            NeedsBaseUrl: true,
            DefaultBaseUrl: "",
            DefaultModel: "",
            DocsUrl: "https://platform.openai.com/docs/api-reference/chat",
            Description: "Any OpenAI-compatible host (Ollama, LocalAI, Azure AI, LiteLLM, …). Base URL should end with /v1.",
            IsFreeTier: false,
            FreeTierNote: "Ollama local: http://127.0.0.1:11434/v1 — free offline"),
    };

    /// <summary>Providers marketed as free/easy for shop users (Settings quick picks).</summary>
    public static IReadOnlyList<ProviderDef> FreeTierSuggestions =>
        All.Where(p => p.IsFreeTier).ToList();

    public static ProviderDef Get(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return All[0];
        return All.FirstOrDefault(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase))
               ?? All.First(p => p.Id == Custom);
    }

    public static string ResolveModel(ProviderDef def, string? userModel) =>
        string.IsNullOrWhiteSpace(userModel) ? def.DefaultModel : userModel.Trim();

    public static string ResolveBaseUrl(ProviderDef def, string? userBaseUrl)
    {
        var raw = string.IsNullOrWhiteSpace(userBaseUrl) ? def.DefaultBaseUrl : userBaseUrl.Trim();
        return raw.TrimEnd('/');
    }

    public static string BuildEndpoint(ProviderDef def, string? accountId, string? userBaseUrl, string model)
    {
        if (def.Style == ApiStyle.CloudflareWorkersAi)
        {
            if (string.IsNullOrWhiteSpace(accountId))
                return "";
            var baseUrl = ResolveBaseUrl(def, userBaseUrl);
            return $"{baseUrl}/accounts/{accountId.Trim()}/ai/run/{model}";
        }

        var root = ResolveBaseUrl(def, userBaseUrl);
        if (string.IsNullOrWhiteSpace(root))
            return "";

        if (root.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
            return root;
        return root + "/chat/completions";
    }

    public static bool IsConfigured(
        ProviderDef def,
        bool enableAi,
        string? apiKey,
        string? accountId,
        string? userBaseUrl,
        string? userModel)
    {
        if (!enableAi || string.IsNullOrWhiteSpace(apiKey))
            return false;

        if (def.NeedsAccountId && string.IsNullOrWhiteSpace(accountId))
            return false;

        if (def.NeedsBaseUrl && string.IsNullOrWhiteSpace(userBaseUrl))
            return false;

        var model = ResolveModel(def, userModel);
        if (string.IsNullOrWhiteSpace(model) && def.Style != ApiStyle.CloudflareWorkersAi)
            return false;

        var endpoint = BuildEndpoint(def, accountId, userBaseUrl, model);
        return !string.IsNullOrWhiteSpace(endpoint);
    }

    public static string BuildRequestJson(ProviderDef def, string model, string systemPrompt, string userPrompt, int maxTokens = 1500)
    {
        if (def.Style == ApiStyle.CloudflareWorkersAi)
        {
            var body = new
            {
                messages = new[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = userPrompt }
                },
                max_tokens = maxTokens
            };
            return JsonSerializer.Serialize(body);
        }

        var openAiBody = new Dictionary<string, object?>
        {
            ["model"] = model,
            ["messages"] = new[]
            {
                new Dictionary<string, string> { ["role"] = "system", ["content"] = systemPrompt },
                new Dictionary<string, string> { ["role"] = "user", ["content"] = userPrompt }
            },
            ["max_tokens"] = maxTokens,
            ["temperature"] = 0.3
        };
        return JsonSerializer.Serialize(openAiBody);
    }

    public static string? ExtractAssistantText(string responseJson)
    {
        if (string.IsNullOrWhiteSpace(responseJson))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(responseJson);
            var root = doc.RootElement;

            if (root.TryGetProperty("result", out var result))
            {
                if (result.ValueKind == JsonValueKind.Object &&
                    result.TryGetProperty("response", out var cfResponse) &&
                    cfResponse.ValueKind == JsonValueKind.String)
                {
                    var t = cfResponse.GetString();
                    if (!string.IsNullOrWhiteSpace(t)) return t;
                }
                if (result.ValueKind == JsonValueKind.String)
                {
                    var t = result.GetString();
                    if (!string.IsNullOrWhiteSpace(t)) return t;
                }
            }

            if (root.TryGetProperty("choices", out var choices) &&
                choices.ValueKind == JsonValueKind.Array &&
                choices.GetArrayLength() > 0)
            {
                var first = choices[0];
                if (first.TryGetProperty("message", out var message) &&
                    message.TryGetProperty("content", out var content))
                {
                    if (content.ValueKind == JsonValueKind.String)
                    {
                        var t = content.GetString();
                        if (!string.IsNullOrWhiteSpace(t)) return t;
                    }
                    if (content.ValueKind == JsonValueKind.Array)
                    {
                        var parts = new List<string>();
                        foreach (var part in content.EnumerateArray())
                        {
                            if (part.ValueKind == JsonValueKind.Object &&
                                part.TryGetProperty("text", out var textEl) &&
                                textEl.ValueKind == JsonValueKind.String)
                                parts.Add(textEl.GetString()!);
                            else if (part.ValueKind == JsonValueKind.String)
                                parts.Add(part.GetString()!);
                        }
                        if (parts.Count > 0) return string.Join("", parts);
                    }
                }
                if (first.TryGetProperty("text", out var legacyText) &&
                    legacyText.ValueKind == JsonValueKind.String)
                {
                    var t = legacyText.GetString();
                    if (!string.IsNullOrWhiteSpace(t)) return t;
                }
            }

            if (root.TryGetProperty("response", out var ollama) &&
                ollama.ValueKind == JsonValueKind.String)
            {
                var t = ollama.GetString();
                if (!string.IsNullOrWhiteSpace(t)) return t;
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }
}
