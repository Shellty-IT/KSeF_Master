using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using KSeF.Backend.Services.External;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace KSeF_Backend.Tests.Services;

public class SmartQuoteWebhookClientTests
{
    [Fact]
    public async Task Sends_a_signed_payload_to_the_configured_address()
    {
        var api = new RecordingHandler(HttpStatusCode.OK);

        await BuildClient(api).SendWithRetryAsync("sq-1", "approved", "draft-1", "Faktura zatwierdzona");

        var request = api.Requests.Should().ContainSingle().Subject;
        request.Url.Should().Be("https://smartquote.test/api/ksef/webhook");
        request.ApiKey.Should().Be("test-key");

        var expectedSignature = HMACSHA256.HashData(
            Encoding.UTF8.GetBytes("test-key"),
            Encoding.UTF8.GetBytes($"{request.Timestamp}.sq-1.approved"));
        request.Signature.Should().Be(Convert.ToHexString(expectedSignature).ToLowerInvariant());

        request.Body.GetProperty("smartQuoteId").GetString().Should().Be("sq-1");
        request.Body.GetProperty("action").GetString().Should().Be("approved");
        request.Body.GetProperty("externalId").GetString().Should().Be("draft-1");
        request.Body.GetProperty("message").GetString().Should().Be("Faktura zatwierdzona");
    }

    [Fact]
    public async Task Retries_after_a_failed_delivery()
    {
        var api = new RecordingHandler(HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK);

        await BuildClient(api).SendWithRetryAsync("sq-1", "rejected", null, "Powód");

        api.Requests.Should().HaveCount(2);
    }

    [Fact]
    public async Task Skips_delivery_when_the_webhook_is_not_configured()
    {
        var api = new RecordingHandler();
        var client = new SmartQuoteWebhookClient(
            new ConfigurationBuilder().Build(), api, NullLogger<SmartQuoteWebhookClient>.Instance);

        await client.SendWithRetryAsync("sq-1", "approved", null, "Faktura zatwierdzona");

        api.Requests.Should().BeEmpty();
    }

    private static SmartQuoteWebhookClient BuildClient(RecordingHandler api)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SmartQuote:WebhookUrl"] = "https://smartquote.test/",
                ["SmartQuote:ApiKey"] = "test-key"
            })
            .Build();

        return new SmartQuoteWebhookClient(configuration, api, NullLogger<SmartQuoteWebhookClient>.Instance);
    }

    private sealed record WebhookRequest(
        string Url, string ApiKey, string Timestamp, string Signature, JsonElement Body);

    private sealed class RecordingHandler(params HttpStatusCode[] statuses) : HttpMessageHandler, IHttpClientFactory
    {
        private readonly Queue<HttpStatusCode> _statuses = new(statuses);

        public List<WebhookRequest> Requests { get; } = [];

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests.Add(new WebhookRequest(
                request.RequestUri!.ToString(),
                request.Headers.GetValues("X-API-Key").Single(),
                request.Headers.GetValues("X-Timestamp").Single(),
                request.Headers.GetValues("X-Signature").Single(),
                JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken)).RootElement));

            return new HttpResponseMessage(_statuses.Dequeue());
        }
    }
}
