using System.Net;
using System.Text;
using System.Text.Json;

namespace LaptopTesterPro.Core.Services;

public sealed record FeedbackSubmission(
    string Category,
    string Subject,
    string Message,
    string? ReplyToEmail,
    string AppVersion,
    string Locale,
    string? DeviceSummary = null);

public sealed record FeedbackSendResult(bool Success, string? ErrorCode = null);

public interface IFeedbackService
{
    Task<FeedbackSendResult> SendAsync(
        FeedbackSubmission submission,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Sends feedback to the LaptopTester backend. Gmail credentials intentionally
/// live only in Firebase Secret Manager; the desktop client never receives an
/// SMTP username, password, OAuth token, or relay permission.
/// </summary>
public sealed class FeedbackService : IFeedbackService
{
    internal const string Endpoint =
        "https://us-central1-laptoptester.cloudfunctions.net/submitFeedback";
    internal const int MaxSubjectLength = 120;
    internal const int MaxMessageLength = 5000;

    private static readonly HttpClient SharedHttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(20)
    };

    private readonly HttpClient _httpClient;
    private readonly string _endpoint;

    public FeedbackService() : this(SharedHttpClient, Endpoint) { }

    internal FeedbackService(HttpClient httpClient, string endpoint)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _endpoint = string.IsNullOrWhiteSpace(endpoint) ? Endpoint : endpoint;
    }

    public async Task<FeedbackSendResult> SendAsync(
        FeedbackSubmission submission,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(submission);

        var category = NormalizeCategory(submission.Category);
        var subject = (submission.Subject ?? string.Empty).Trim();
        var message = (submission.Message ?? string.Empty).Trim();
        var replyTo = (submission.ReplyToEmail ?? string.Empty).Trim();

        if (subject.Length is < 3 or > MaxSubjectLength ||
            message.Length is < 10 or > MaxMessageLength ||
            (!string.IsNullOrEmpty(replyTo) && !IsPlausibleEmail(replyTo)))
        {
            return new FeedbackSendResult(false, "INVALID_INPUT");
        }

        var payload = new
        {
            category,
            subject,
            message,
            replyToEmail = string.IsNullOrEmpty(replyTo) ? null : replyTo,
            appVersion = Limit(submission.AppVersion, 32),
            locale = NormalizeLocale(submission.Locale),
            deviceSummary = Limit(submission.DeviceSummary, 300)
        };

        try
        {
            using var content = new StringContent(
                JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var response = await _httpClient.PostAsync(
                _endpoint, content, cancellationToken).ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
                return new FeedbackSendResult(true);

            var errorCode = response.StatusCode == HttpStatusCode.TooManyRequests
                ? "RATE_LIMITED"
                : await TryReadErrorCodeAsync(response, cancellationToken).ConfigureAwait(false);
            return new FeedbackSendResult(false, errorCode ?? "SERVER_ERROR");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new FeedbackSendResult(false, "TIMEOUT");
        }
        catch (HttpRequestException)
        {
            return new FeedbackSendResult(false, "NETWORK_ERROR");
        }
        catch (JsonException)
        {
            return new FeedbackSendResult(false, "SERVER_ERROR");
        }
    }

    internal static string NormalizeCategory(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "bug" => "bug",
        "feature" => "feature",
        "report" => "report",
        "hardware" => "hardware",
        _ => "other"
    };

    private static string NormalizeLocale(string? value) =>
        string.Equals(value, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "vi";

    private static string? Limit(string? value, int maxLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return null;
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private static bool IsPlausibleEmail(string value)
    {
        if (value.Length > 254 || value.Any(char.IsWhiteSpace)) return false;
        var at = value.IndexOf('@');
        return at > 0 && at == value.LastIndexOf('@') && at < value.Length - 3 &&
               value[(at + 1)..].Contains('.');
    }

    private static async Task<string?> TryReadErrorCodeAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = await response.Content
                .ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(
                stream, cancellationToken: cancellationToken).ConfigureAwait(false);
            return document.RootElement.TryGetProperty("errorCode", out var value)
                ? value.GetString()
                : null;
        }
        catch
        {
            return null;
        }
    }
}
