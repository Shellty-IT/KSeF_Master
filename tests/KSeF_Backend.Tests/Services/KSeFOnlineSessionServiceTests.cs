using System.Net;
using System.Security.Claims;
using System.Text;
using FluentAssertions;
using KSeF.Backend.Models.Responses.Auth;
using KSeF.Backend.Models.Responses.Common;
using KSeF.Backend.Services.Interfaces.KSeF;
using KSeF.Backend.Services.KSeF.Common;
using KSeF.Backend.Services.KSeF.Invoice;
using KSeF.Backend.Services.KSeF.Session;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace KSeF_Backend.Tests.Services;

public class KSeFOnlineSessionServiceTests
{
    private const string UpoXml = "<Potwierdzenie><Opis>Przyjęto</Opis></Potwierdzenie>";
    private const string Open = """{"status":{"code":100,"description":"Sesja interaktywna otwarta"}}""";
    private const string Closed = """{"status":{"code":170,"description":"Sesja interaktywna zamknięta"}}""";
    private const string Processed = """
        {"status":{"code":200,"description":"Sesja interaktywna przetworzona pomyślnie"},
         "upo":{"pages":[{"referenceNumber":"upo-1","downloadUrl":"https://ksef.test/upo-1"}]},
         "invoiceCount":3,"successfulInvoiceCount":2,"failedInvoiceCount":1}
        """;

    private readonly KSeFSessionManager _session = new(
        new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "1")], "test"))
            }
        },
        NullLogger<KSeFSessionManager>.Instance);

    [Fact]
    public async Task Closes_the_open_session_and_waits_for_its_upo()
    {
        Connect();
        OpenSession();
        var api = new ScriptedApiClient(Open, Closed, Processed);

        var result = await BuildService(api).CloseSessionAndGetUpoAsync();

        result.Success.Should().BeTrue();
        result.SessionReferenceNumber.Should().Be("session-1");
        result.UpoReferenceNumber.Should().Be("upo-1");
        result.UpoXml.Should().Be(UpoXml);
        result.FailedInvoiceCount.Should().Be(1);
        _session.HasActiveOnlineSession.Should().BeFalse();
        api.Requests.Should().Equal(
            "GET sessions/session-1",
            "POST sessions/online/session-1/close",
            "GET sessions/session-1",
            "GET sessions/session-1",
            "GET sessions/session-1/upo/upo-1");
    }

    [Fact]
    public async Task Allows_a_later_attempt_when_the_upo_is_not_ready_yet()
    {
        Connect();
        OpenSession();

        var pending = await BuildService(new ScriptedApiClient(Open, Closed)).CloseSessionAndGetUpoAsync();

        pending.Success.Should().BeTrue();
        pending.UpoXml.Should().BeNull();

        var retryApi = new ScriptedApiClient(Processed);
        var retried = await BuildService(retryApi).CloseSessionAndGetUpoAsync();

        retried.UpoXml.Should().Be(UpoXml);
        retryApi.Requests.Should().NotContain(request => request.StartsWith("POST"));
    }

    [Fact]
    public async Task Gets_the_upo_of_a_session_that_expired_and_was_closed_by_ksef()
    {
        Connect();
        OpenSession(DateTime.UtcNow.AddMinutes(-1));
        var api = new ScriptedApiClient(Processed);

        var result = await BuildService(api).CloseSessionAndGetUpoAsync();

        result.UpoXml.Should().Be(UpoXml);
        api.Requests.Should().NotContain(request => request.StartsWith("POST"));
    }

    [Fact]
    public async Task Reports_a_closed_session_without_valid_invoices()
    {
        Connect();
        OpenSession();
        var api = new ScriptedApiClient(
            Open, """{"status":{"code":445,"description":"Błąd weryfikacji, brak poprawnych faktur"}}""");

        var result = await BuildService(api).CloseSessionAndGetUpoAsync();

        result.Success.Should().BeFalse();
        result.Error.Should().Be(
            "Sesja zamknięta, ale KSeF nie wystawił UPO: Błąd weryfikacji, brak poprawnych faktur");
    }

    [Fact]
    public async Task Keeps_the_session_when_ksef_refuses_to_close_it()
    {
        Connect();
        OpenSession();
        var api = new ScriptedApiClient(Open) { CloseStatus = HttpStatusCode.BadRequest };

        var result = await BuildService(api).CloseSessionAndGetUpoAsync();

        result.Success.Should().BeFalse();
        result.Error.Should().Be("Błąd zamykania sesji: Odmowa");
        _session.SessionReferenceNumber.Should().Be("session-1");
    }

    [Theory]
    [InlineData(false, "Brak aktywnego połączenia z KSeF")]
    [InlineData(true, "Brak sesji wysyłkowej do zamknięcia")]
    public async Task Fails_without_calling_ksef_when_there_is_nothing_to_close(bool connected, string expectedError)
    {
        if (connected)
            Connect();
        var api = new ScriptedApiClient();

        var result = await BuildService(api).CloseSessionAndGetUpoAsync();

        result.Success.Should().BeFalse();
        result.Error.Should().Be(expectedError);
        api.Requests.Should().BeEmpty();
    }

    private void Connect() => _session.SetAuthSession("5260001228", new TokenRedeemResponse
    {
        AccessToken = new TokenInfo { Token = "access-token", ValidUntil = DateTime.UtcNow.AddHours(1) }
    }, "Test");

    private void OpenSession(DateTime? validUntil = null) =>
        _session.SetOnlineSession("session-1", validUntil ?? DateTime.UtcNow.AddHours(1), [1, 2], [3, 4]);

    private KSeFOnlineSessionService BuildService(IKSeFApiClient api) => new(
        api,
        new StubAuthService(),
        new KSeFCryptoService(),
        _session,
        NullLogger<KSeFOnlineSessionService>.Instance)
    {
        UpoPollingDelay = TimeSpan.Zero
    };

    private sealed class ScriptedApiClient(params string[] sessionStatuses) : IKSeFApiClient
    {
        private int _statusIndex;

        public HttpStatusCode CloseStatus { get; init; } = HttpStatusCode.NoContent;
        public List<string> Requests { get; } = [];

        public Task<HttpResponseMessage> GetAsync(string relativeUrl, CancellationToken cancellationToken)
        {
            Requests.Add($"GET {relativeUrl}");
            var body = relativeUrl.Contains("/upo/")
                ? UpoXml
                : sessionStatuses[Math.Min(_statusIndex++, sessionStatuses.Length - 1)];
            return Respond(HttpStatusCode.OK, body);
        }

        public Task<HttpResponseMessage> PostAsync(string relativeUrl, CancellationToken cancellationToken)
        {
            Requests.Add($"POST {relativeUrl}");
            return Respond(CloseStatus, """{"message":"Odmowa"}""");
        }

        public Task<HttpResponseMessage> GetPublicAsync(string relativeUrl, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<HttpResponseMessage> PostJsonAsync(
            string relativeUrl, object body, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        private static Task<HttpResponseMessage> Respond(HttpStatusCode status, string body) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8) });
    }

    private sealed class StubAuthService : IKSeFAuthService
    {
        public Task<AuthResult> LoginAsync(
            string nip, string ksefToken, string environment = "Test", CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<bool> RefreshTokenIfNeededAsync(CancellationToken ct = default) => Task.FromResult(false);

        public void Logout() => throw new NotSupportedException();
    }
}
