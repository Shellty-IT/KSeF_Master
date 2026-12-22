using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using KSeF.Backend.Infrastructure.KSeF;
using KSeF.Backend.Models.Requests;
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

public class KSeFInvoiceQueryServiceTests
{
    [Fact]
    public async Task Query_reads_all_pages_and_skips_duplicates()
    {
        var api = new FakeKSeFApi(
            Page(hasMore: true, Metadata("A", "2026-01-01"), Metadata("B", "2026-01-02")),
            Page(hasMore: false, Metadata("B", "2026-01-02"), Metadata("C", "2026-01-03")));

        var result = await BuildQueryService(api).QueryInvoicesAsync(Query("Subject2"));

        result.Invoices.Select(i => i.KsefNumber).Should().Equal("C", "B", "A");
        result.HasMore.Should().BeFalse();
        result.IsTruncated.Should().BeFalse();
        result.PagesProcessed.Should().Be(2);
        api.Requests.Select(r => r.Url).Should().Equal(
            "https://ksef.test/v2/invoices/query/metadata?sortOrder=Desc&pageOffset=0&pageSize=250",
            "https://ksef.test/v2/invoices/query/metadata?sortOrder=Desc&pageOffset=1&pageSize=250");
        api.Requests.Should().OnlyContain(r => r.Authorization == "Bearer access-token");
    }

    [Theory]
    [InlineData(true, "to")]
    [InlineData(false, "from")]
    public async Task Query_moves_the_date_cursor_when_the_api_truncates_results(
        bool sortDescending,
        string movedBoundary)
    {
        var api = new FakeKSeFApi(
            Page(hasMore: true, isTruncated: true, Metadata("A", "2026-01-15")),
            Page(hasMore: false, Metadata("B", "2026-01-16")));
        var query = Query("Subject2");
        query.SortDescending = sortDescending;

        await BuildQueryService(api).QueryInvoicesAsync(query);

        api.Requests[1].Url.Should().Contain("pageOffset=0");
        api.Requests[1].Body.GetProperty("dateRange").GetProperty(movedBoundary).GetString()
            .Should().Be("2026-01-15T10:00:00.0000000Z");
    }

    [Fact]
    public async Task Query_treats_null_invoices_as_an_empty_page()
    {
        var api = new FakeKSeFApi("""{"hasMore":false,"invoices":null}""");

        var result = await BuildQueryService(api).QueryInvoicesAsync(Query("Subject2"));

        result.Invoices.Should().BeEmpty();
        result.HasMore.Should().BeFalse();
    }

    [Fact]
    public async Task Query_stops_at_the_requested_limit()
    {
        var api = new FakeKSeFApi(
            Page(hasMore: true, Metadata("A", "2026-01-01"), Metadata("B", "2026-01-02")));
        var query = Query("Subject2");
        query.MaxResults = 1;

        var result = await BuildQueryService(api).QueryInvoicesAsync(query);

        result.Invoices.Should().ContainSingle();
        result.HasMore.Should().BeTrue();
        result.IsTruncated.Should().BeTrue();
        api.Requests.Should().ContainSingle();
    }

    [Fact]
    public async Task Query_keeps_downloaded_pages_when_ksef_limits_further_requests()
    {
        var api = new FakeKSeFApi(Page(hasMore: true, Metadata("A", "2026-01-01")));

        var result = await BuildQueryService(api).QueryInvoicesAsync(Query("Subject2"));

        result.Invoices.Should().ContainSingle();
        result.IsTruncated.Should().BeTrue();
    }

    [Fact]
    public async Task Query_fails_when_ksef_limits_the_first_request()
    {
        var query = () => BuildQueryService(new FakeKSeFApi()).QueryInvoicesAsync(Query("Subject2"));

        await query.Should().ThrowAsync<KSeFApiException>()
            .WithMessage("*Too Many Requests — Spróbuj ponownie po 30 sekundach.");
    }

    [Fact]
    public async Task Query_filters_by_buyer_for_issued_and_by_seller_for_received_invoices()
    {
        var issuedApi = new FakeKSeFApi(Page(hasMore: false));
        var receivedApi = new FakeKSeFApi(Page(hasMore: false));
        var issued = Query("Subject1");
        var received = Query("Subject2");
        issued.ContractorNip = received.ContractorNip = " 5250001009 ";
        received.AmountFrom = 100m;
        received.Currency = "eur";

        await BuildQueryService(issuedApi).QueryInvoicesAsync(issued);
        await BuildQueryService(receivedApi).QueryInvoicesAsync(received);

        var issuedBody = issuedApi.Requests.Single().Body;
        issuedBody.GetProperty("buyerIdentifier").GetProperty("value").GetString().Should().Be("5250001009");
        issuedBody.TryGetProperty("sellerNip", out _).Should().BeFalse();

        var receivedBody = receivedApi.Requests.Single().Body;
        receivedBody.GetProperty("sellerNip").GetString().Should().Be("5250001009");
        receivedBody.GetProperty("currencyCodes")[0].GetString().Should().Be("EUR");
        receivedBody.GetProperty("amount").GetProperty("from").GetDecimal().Should().Be(100m);
        receivedBody.GetProperty("amount").TryGetProperty("to", out _).Should().BeFalse();
    }

    private static InvoiceQueryRequest Query(string subjectType) => new()
    {
        SubjectType = subjectType,
        DateRange = new DateRangeFilter
        {
            From = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            To = new DateTime(2026, 1, 31, 0, 0, 0, DateTimeKind.Utc)
        }
    };

    private static object Metadata(string ksefNumber, string date) => new
    {
        ksefNumber,
        invoicingDate = $"{date}T10:00:00Z",
        permanentStorageDate = $"{date}T10:00:00Z"
    };

    private static string Page(bool hasMore, params object[] invoices) =>
        Page(hasMore, isTruncated: false, invoices);

    private static string Page(bool hasMore, bool isTruncated, params object[] invoices) =>
        JsonSerializer.Serialize(new { hasMore, isTruncated, invoices });

    private static KSeFInvoiceQueryService BuildQueryService(FakeKSeFApi api)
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
            AccessToken = new TokenInfo { Token = "access-token", ValidUntil = DateTime.UtcNow.AddHours(1) },
            RefreshToken = new TokenInfo { Token = "refresh-token", ValidUntil = DateTime.UtcNow.AddDays(1) }
        }, "Test");

        return new KSeFInvoiceQueryService(
            apiClient: new KSeFApiClient(api, new FakeEnvironmentService(), session),
            authService: new FakeAuthService(),
            session: session,
            logger: NullLogger<KSeFInvoiceQueryService>.Instance);
    }

    private sealed record ApiRequest(string Url, string? Authorization, JsonElement Body);

    private sealed class FakeKSeFApi(params string[] responses) : HttpMessageHandler, IHttpClientFactory
    {
        private const string TooManyRequests = """
            {"status":{"code":429,"description":"Too Many Requests","details":["Spróbuj ponownie po 30 sekundach."]}}
            """;

        private readonly Queue<string> _responses = new(responses);

        public List<ApiRequest> Requests { get; } = [];

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            Requests.Add(new ApiRequest(
                request.RequestUri!.ToString(),
                request.Headers.Authorization?.ToString(),
                JsonDocument.Parse(body).RootElement));

            var isLimited = !_responses.TryDequeue(out var response);
            return new HttpResponseMessage(isLimited ? HttpStatusCode.TooManyRequests : HttpStatusCode.OK)
            {
                Content = new StringContent(response ?? TooManyRequests, Encoding.UTF8, "application/json")
            };
        }
    }

    private sealed class FakeEnvironmentService : IKSeFEnvironmentService
    {
        public string GetApiBaseUrl(string environment) => "https://ksef.test/v2/";
        public string GetQrBaseUrl(string environment) => throw new NotSupportedException();
    }

    private sealed class FakeAuthService : IKSeFAuthService
    {
        public Task<AuthResult> LoginAsync(string nip, string ksefToken, string environment, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<bool> RefreshTokenIfNeededAsync(CancellationToken ct) => Task.FromResult(true);
        public void Logout() => throw new NotSupportedException();
    }
}
