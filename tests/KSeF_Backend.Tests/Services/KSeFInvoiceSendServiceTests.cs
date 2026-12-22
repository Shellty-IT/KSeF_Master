using System.Net;
using System.Security.Claims;
using System.Text;
using FluentAssertions;
using KSeF.Backend.Models.Requests;
using KSeF.Backend.Models.Responses.Auth;
using KSeF.Backend.Models.Responses.Common;
using KSeF.Backend.Services.Interfaces.KSeF;
using KSeF.Backend.Services.Invoice;
using KSeF.Backend.Services.KSeF.Common;
using KSeF.Backend.Services.KSeF.Invoice;
using KSeF.Backend.Services.KSeF.Session;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace KSeF_Backend.Tests.Services;

public class KSeFInvoiceSendServiceTests
{
    private const string Processing = """{"status":{"code":150,"description":"Trwa przetwarzanie"}}""";

    private readonly KSeFSessionManager _session = new(
        new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "1")], "test"))
            }
        },
        NullLogger<KSeFSessionManager>.Instance);

    public KSeFInvoiceSendServiceTests()
    {
        _session.SetAuthSession("5260001228", new TokenRedeemResponse
        {
            AccessToken = new TokenInfo { Token = "access-token", ValidUntil = DateTime.UtcNow.AddHours(1) }
        }, "Test");
        _session.SetOnlineSession("session-1", DateTime.UtcNow.AddHours(1), new byte[32], new byte[16]);
    }

    [Fact]
    public async Task Returns_the_ksef_number_once_the_invoice_is_accepted()
    {
        var api = new ScriptedApiClient(
            Processing, """{"ksefNumber":"KSEF-1","status":{"code":200,"description":"Sukces"}}""");

        var result = await SendAsync(api);

        result.Success.Should().BeTrue();
        result.KsefNumber.Should().Be("KSEF-1");
        result.ElementReferenceNumber.Should().Be("invoice-1");
        api.StatusUrls.Should().Equal(
            "sessions/session-1/invoices/invoice-1", "sessions/session-1/invoices/invoice-1");
    }

    [Fact]
    public async Task Fails_with_the_reason_when_ksef_rejects_the_invoice()
    {
        var result = await SendAsync(new ScriptedApiClient(
            """{"status":{"code":440,"description":"Duplikat faktury","details":["Numer FV/1 już istnieje"]}}"""));

        result.Success.Should().BeFalse();
        result.Error.Should().Be("KSeF odrzucił fakturę: Duplikat faktury — Numer FV/1 już istnieje");
    }

    [Theory]
    [InlineData(Processing)]
    [InlineData(null)]
    public async Task Treats_a_sent_invoice_without_a_final_status_as_pending(string? status)
    {
        var result = await SendAsync(new ScriptedApiClient(status));

        result.Success.Should().BeTrue();
        result.KsefNumber.Should().BeNull();
        result.ElementReferenceNumber.Should().Be("invoice-1");
    }

    private Task<SendInvoiceResult> SendAsync(IKSeFApiClient api) =>
        new KSeFInvoiceSendService(
            api,
            new StubAuthService(),
            new KSeFCryptoService(),
            null!,
            _session,
            new InvoiceXmlGenerator(NullLogger<InvoiceXmlGenerator>.Instance),
            NullLogger<KSeFInvoiceSendService>.Instance)
        {
            StatusPollingDelay = TimeSpan.Zero
        }.SendInvoiceAsync(new CreateInvoiceRequest
        {
            InvoiceNumber = "FV/1",
            IssueDate = "2026-07-13",
            Seller = new PartyData { Nip = "5260001228", Name = "Sprzedawca", AddressLine1 = "ul. Testowa 1" },
            Buyer = new PartyData { Nip = "5250001009", Name = "Nabywca", AddressLine1 = "ul. Testowa 2" },
            Items = [new InvoiceItem { Name = "Usługa", Quantity = 1m, UnitPriceNet = 1m }]
        });

    private sealed class ScriptedApiClient(params string?[] invoiceStatuses) : IKSeFApiClient
    {
        public List<string> StatusUrls { get; } = [];

        public Task<HttpResponseMessage> GetAsync(string relativeUrl, CancellationToken cancellationToken)
        {
            var body = invoiceStatuses[Math.Min(StatusUrls.Count, invoiceStatuses.Length - 1)];
            StatusUrls.Add(relativeUrl);
            return body is null
                ? throw new HttpRequestException("Brak połączenia")
                : Respond(HttpStatusCode.OK, body);
        }

        public Task<HttpResponseMessage> PostJsonAsync(
            string relativeUrl, object body, CancellationToken cancellationToken) =>
            Respond(HttpStatusCode.Accepted, """{"referenceNumber":"invoice-1"}""");

        public Task<HttpResponseMessage> PostAsync(string relativeUrl, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<HttpResponseMessage> GetPublicAsync(string relativeUrl, CancellationToken cancellationToken) =>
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
