using System.Net;
using System.Text;
using FluentAssertions;
using KSeF.Backend.Infrastructure.KSeF;
using KSeF.Backend.Services.KSeF.Auth;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace KSeF_Backend.Tests.Services;

public class KSeFAuthPollingServiceTests
{
    private const string InProgress = """{"status":{"code":100,"description":"Uwierzytelnianie w toku"}}""";
    private const string Succeeded = """{"status":{"code":200,"description":"Uwierzytelnianie zakończone sukcesem"}}""";

    private readonly KSeFAuthPollingService _sut =
        new(NullLogger<KSeFAuthPollingService>.Instance) { PollingDelay = TimeSpan.Zero };

    [Fact]
    public async Task Waits_until_the_login_is_confirmed()
    {
        var ksef = new ScriptedHandler(
            (HttpStatusCode.OK, InProgress),
            (HttpStatusCode.ServiceUnavailable, ""),
            (HttpStatusCode.OK, Succeeded));

        var token = await PollAsync(ksef);

        token.Should().Be("auth-token");
        ksef.Paths.Should().HaveCount(3).And.OnlyContain(path => path == "/v2/auth/rev2/ref-1");
    }

    [Fact]
    public async Task Stops_with_the_reason_when_ksef_rejects_the_login()
    {
        var ksef = new ScriptedHandler((HttpStatusCode.OK,
            """{"status":{"code":460,"description":"Uwierzytelnianie zakończone niepowodzeniem","details":["Certyfikat odwołany"]}}"""));

        var poll = () => PollAsync(ksef);

        await poll.Should().ThrowAsync<KSeFApiException>()
            .WithMessage("Uwierzytelnianie zakończone niepowodzeniem — Certyfikat odwołany");
        ksef.Paths.Should().ContainSingle();
    }

    [Fact]
    public async Task Stops_when_the_status_request_is_refused()
    {
        var ksef = new ScriptedHandler((HttpStatusCode.Unauthorized, """{"detail":"Nieważny token."}"""));

        var poll = () => PollAsync(ksef);

        await poll.Should().ThrowAsync<KSeFApiException>().WithMessage("Nieważny token.");
        ksef.Paths.Should().ContainSingle();
    }

    private Task<string?> PollAsync(ScriptedHandler ksef) => _sut.PollAuthStatusAsync(
        new HttpClient(ksef) { BaseAddress = new Uri("https://ksef.test/v2/") }, "ref-1", "auth-token");

    private sealed class ScriptedHandler(params (HttpStatusCode Status, string Body)[] responses) : HttpMessageHandler
    {
        public List<string> Paths { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var (status, body) = responses[Paths.Count];
            Paths.Add(request.RequestUri!.AbsolutePath);
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
        }
    }
}
