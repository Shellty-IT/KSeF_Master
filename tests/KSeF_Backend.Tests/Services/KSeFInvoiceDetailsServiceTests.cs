using System.Net;
using System.Security.Claims;
using System.Text;
using FluentAssertions;
using KSeF.Backend.Models.Responses.Auth;
using KSeF.Backend.Models.Responses.Common;
using KSeF.Backend.Services.Interfaces.KSeF;
using KSeF.Backend.Services.KSeF.Invoice;
using KSeF.Backend.Services.KSeF.Session;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace KSeF_Backend.Tests.Services;

public class KSeFInvoiceDetailsServiceTests
{
    private const string InvoiceXml = """
        <Faktura xmlns="http://crd.gov.pl/wzor/2025/06/25/13775/">
          <Podmiot1>
            <DaneIdentyfikacyjne><NIP>5260001228</NIP><Nazwa>Sprzedawca</Nazwa></DaneIdentyfikacyjne>
            <Adres><AdresL1>ul. Prosta 1</AdresL1><AdresL2>00-001 Warszawa</AdresL2></Adres>
          </Podmiot1>
          <Podmiot2>
            <DaneIdentyfikacyjne><NIP>5250001009</NIP><Nazwa>Nabywca</Nazwa></DaneIdentyfikacyjne>
          </Podmiot2>
          <Fa>
            <P_1>2026-01-15</P_1><P_2>FV/1/2026</P_2>
            <P_13_1>100.00</P_13_1><P_14_1>23.00</P_14_1>
            <P_13_2>50.00</P_13_2><P_14_2>4.00</P_14_2>
            <P_15>177.00</P_15>
            <FaWiersz><P_7>Usługa</P_7><P_8A>godz.</P_8A><P_8B>2</P_8B><P_9A>50.00</P_9A><P_11>100.00</P_11><P_12>23</P_12></FaWiersz>
          </Fa>
        </Faktura>
        """;

    [Fact]
    public async Task Maps_invoice_xml_and_response_metadata()
    {
        var result = await BuildService(HttpStatusCode.OK, InvoiceXml).GetInvoiceDetailsAsync("ksef-1");

        result.Success.Should().BeTrue();
        result.KsefNumber.Should().Be("ksef-1");
        result.InvoiceHash.Should().Be("hash");
        result.InvoiceXml.Should().Be(InvoiceXml);
        result.InvoiceNumber.Should().Be("FV/1/2026");
        result.IssueDate.Should().Be("2026-01-15");
        result.SellerNip.Should().Be("5260001228");
        result.SellerAddress.Should().Be("ul. Prosta 1, 00-001 Warszawa");
        result.BuyerName.Should().Be("Nabywca");
        result.BuyerAddress.Should().BeNull();
        result.NetTotal.Should().Be(150m);
        result.VatTotal.Should().Be(27m);
        result.GrossTotal.Should().Be(177m);

        var item = result.Items.Should().ContainSingle().Subject;
        item.Name.Should().Be("Usługa");
        item.Quantity.Should().Be(2m);
        item.VatValue.Should().Be(23m);
        item.GrossValue.Should().Be(123m);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, """{"message":"Nie znaleziono"}""", "Błąd pobierania faktury: Nie znaleziono")]
    [InlineData(HttpStatusCode.OK, "", "Brak danych faktury w odpowiedzi")]
    [InlineData(HttpStatusCode.OK, "<Faktura>", "Nie udało się odczytać faktury zwróconej przez KSeF")]
    public async Task Reports_failures_without_partial_data(HttpStatusCode status, string body, string expectedError)
    {
        var result = await BuildService(status, body).GetInvoiceDetailsAsync("ksef-1");

        result.Success.Should().BeFalse();
        result.Error.Should().Be(expectedError);
        result.InvoiceXml.Should().BeNull();
    }

    private static KSeFInvoiceDetailsService BuildService(HttpStatusCode status, string body)
    {
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "1")], "test");
        var session = new KSeFSessionManager(
            new HttpContextAccessor
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            },
            NullLogger<KSeFSessionManager>.Instance);
        session.SetAuthSession("5260001228", new TokenRedeemResponse
        {
            AccessToken = new TokenInfo { Token = "access-token", ValidUntil = DateTime.UtcNow.AddHours(1) }
        }, "Test");

        return new KSeFInvoiceDetailsService(
            new StubApiClient(status, body), session, NullLogger<KSeFInvoiceDetailsService>.Instance);
    }

    private sealed class StubApiClient(HttpStatusCode status, string body) : IKSeFApiClient
    {
        public Task<HttpResponseMessage> GetAsync(string relativeUrl, CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/xml")
            };
            response.Headers.Add("x-ms-meta-hash", "hash");
            return Task.FromResult(response);
        }

        public Task<HttpResponseMessage> GetPublicAsync(string relativeUrl, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<HttpResponseMessage> PostAsync(string relativeUrl, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<HttpResponseMessage> PostJsonAsync(
            string relativeUrl, object body, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
