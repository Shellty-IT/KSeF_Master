using System.Globalization;
using System.Security.Claims;
using FluentAssertions;
using KSeF.Backend.Models.Requests;
using KSeF.Backend.Models.Responses.Auth;
using KSeF.Backend.Models.Responses.Common;
using KSeF.Backend.Models.Responses.Invoice;
using KSeF.Backend.Repositories;
using KSeF.Backend.Services.Interfaces.KSeF;
using KSeF.Backend.Services.KSeF.Invoice;
using KSeF.Backend.Services.KSeF.Session;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using InvoiceModel = KSeF.Backend.Models.Data.Invoice;

namespace KSeF_Backend.Tests.Services;

public class KSeFInvoiceSyncServiceTests
{
    private static readonly DateTime StoredAt = new(2026, 7, 13, 9, 22, 56, DateTimeKind.Utc);

    private readonly KSeFSessionManager _session = new(
        new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "1")], "test"))
            }
        },
        NullLogger<KSeFSessionManager>.Instance);

    public KSeFInvoiceSyncServiceTests()
    {
        _session.SetAuthSession("5260001228", new TokenRedeemResponse
        {
            AccessToken = new TokenInfo { Token = "access-token", ValidUntil = DateTime.UtcNow.AddHours(1) }
        }, "Test");
    }

    [Fact]
    public async Task Resumes_shortly_before_the_last_permanently_stored_invoice()
    {
        var repository = new StubRepository { LatestStorageDate = DateTime.UtcNow.AddDays(-1) };
        var query = new StubQueryService();

        await SyncAsync(repository, query);

        var range = query.Requests.Should().ContainSingle().Subject.DateRange;
        range.From.Should().Be(repository.LatestStorageDate.Value.AddHours(-2));
        range.DateType.Should().Be("PermanentStorage");
        range.RestrictToPermanentStorageHwmDate.Should().BeTrue();
    }

    [Fact]
    public async Task Stores_ksef_dates_in_utc()
    {
        var repository = new StubRepository { LatestStorageDate = StoredAt };
        var localDate = DateTime.Parse(
            "2026-07-13T09:22:56+00:00", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
        var query = new StubQueryService
        {
            Response = new InvoiceQueryResponse
            {
                Invoices = [new InvoiceMetadata { KsefNumber = "KSEF-1", PermanentStorageDate = localDate }]
            }
        };

        await SyncAsync(repository, query);

        var stored = repository.Saved.First().PermanentStorageDate!.Value;
        stored.Should().Be(StoredAt);
        stored.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public async Task Keeps_a_partial_result_and_stops_when_ksef_has_more_invoices()
    {
        var repository = new StubRepository { LatestStorageDate = DateTime.UtcNow.AddMonths(-10) };
        var query = new StubQueryService
        {
            Response = new InvoiceQueryResponse
            {
                IsTruncated = true,
                TotalCount = 1,
                Invoices = [new InvoiceMetadata { KsefNumber = "KSEF-1" }]
            }
        };

        var result = await SyncAsync(repository, query);

        result.HasMore.Should().BeTrue();
        result.NewCount.Should().Be(1);
        repository.Saved.Should().ContainSingle();
        query.Requests.Should().ContainSingle();
    }

    private Task<InvoiceSyncResult> SyncAsync(StubRepository repository, StubQueryService query) =>
        new KSeFInvoiceSyncService(_session, repository, query, NullLogger<KSeFInvoiceSyncService>.Instance)
            .SyncInvoicesAsync(7, "5260001228", "Test", "received");

    private sealed class StubQueryService : IKSeFInvoiceQueryService
    {
        public InvoiceQueryResponse Response { get; init; } = new();
        public List<InvoiceQueryRequest> Requests { get; } = [];

        public Task<InvoiceQueryResponse> QueryInvoicesAsync(
            InvoiceQueryRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult(Response);
        }
    }

    private sealed class StubRepository : IInvoiceRepository
    {
        public DateTime? LatestStorageDate { get; init; }
        public List<InvoiceModel> Saved { get; } = [];

        public Task<DateTime?> GetLatestPermanentStorageDateAsync(
            int companyProfileId, string environment, string direction) => Task.FromResult(LatestStorageDate);

        public Task<List<string>> GetExistingKsefNumbersAsync(int companyProfileId) =>
            Task.FromResult(new List<string>());

        public Task UpsertManyAsync(List<InvoiceModel> invoices)
        {
            Saved.AddRange(invoices);
            return Task.CompletedTask;
        }

        public Task<List<InvoiceModel>> GetByCompanyProfileIdAsync(int companyProfileId) =>
            throw new NotSupportedException();

        public Task DeleteByCompanyProfileIdAsync(int companyProfileId) => throw new NotSupportedException();
    }
}
