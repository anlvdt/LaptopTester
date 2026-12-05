using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class FeedbackServiceTests
{
    [Fact]
    public async Task SendAsync_posts_sanitized_payload_without_smtp_credentials()
    {
        string? requestBody = null;
        var handler = new StubHandler(async request =>
        {
            requestBody = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"success\":true}")
            };
        });
        var service = new FeedbackService(new HttpClient(handler), "https://example.test/feedback");

        var result = await service.SendAsync(new FeedbackSubmission(
            "bug", "  Keyboard issue  ", "  Reset does not clear the service state.  ",
            "user@example.com", "3.8.17", "en", "Windows 11"));

        result.Success.Should().BeTrue();
        using var json = JsonDocument.Parse(requestBody!);
        json.RootElement.GetProperty("subject").GetString().Should().Be("Keyboard issue");
        requestBody.Should().NotContain("smtp.gmail.com");
        requestBody!.ToLowerInvariant().Should().NotContain("password");
    }

    [Fact]
    public async Task SendAsync_maps_rate_limit_and_rejects_invalid_input_locally()
    {
        var calls = 0;
        var handler = new StubHandler(_ =>
        {
            calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests));
        });
        var service = new FeedbackService(new HttpClient(handler), "https://example.test/feedback");

        var invalid = await service.SendAsync(new FeedbackSubmission(
            "bug", "x", "short", null, "3.8.17", "vi"));
        invalid.ErrorCode.Should().Be("INVALID_INPUT");
        calls.Should().Be(0);

        var limited = await service.SendAsync(new FeedbackSubmission(
            "bug", "Valid subject", "A sufficiently detailed feedback message", null, "3.8.17", "vi"));
        limited.ErrorCode.Should().Be("RATE_LIMITED");
        calls.Should().Be(1);
    }

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> callback)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => callback(request);
    }
}
