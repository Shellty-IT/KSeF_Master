// Services/KSeF/Invoice/KSeFInvoiceQueryService.cs
using System.Text.Json;
using KSeF.Backend.Infrastructure.KSeF;
using KSeF.Backend.Models.Constants;
using KSeF.Backend.Models.Requests;
using KSeF.Backend.Models.Responses.Invoice;
using KSeF.Backend.Repositories;
using KSeF.Backend.Services.Interfaces.KSeF;
using KSeF.Backend.Services.KSeF.Session;

namespace KSeF.Backend.Services.KSeF.Invoice;

public class KSeFInvoiceQueryService : IKSeFInvoiceQueryService
{
    private const int DefaultMaxResults = 9900;
    private const int MinPageSize = 10;
    private const int MaxPageSize = 250;
    private const int MaxResultsPerDateRange = 10_000;
    private const int MaxPages = 200;

    private readonly IKSeFApiClient _apiClient;
    private readonly IKSeFAuthService _authService;
    private readonly KSeFSessionManager _session;
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly ILogger<KSeFInvoiceQueryService> _logger;

    public KSeFInvoiceQueryService(
        IKSeFApiClient apiClient,
        IKSeFAuthService authService,
        KSeFSessionManager session,
        IInvoiceRepository invoiceRepository,
        ILogger<KSeFInvoiceQueryService> logger)
    {
        _apiClient = apiClient;
        _authService = authService;
        _session = session;
        _invoiceRepository = invoiceRepository;
        _logger = logger;
    }

    public async Task<List<Models.Data.Invoice>> GetCachedInvoicesAsync(int companyProfileId)
    {
        return await _invoiceRepository.GetByCompanyProfileIdAsync(companyProfileId);
    }

    public async Task<List<Models.Data.Invoice>> GetCachedInvoicesAsync(int companyProfileId, InvoiceQueryRequest filter)
    {
        var invoices = await _invoiceRepository.GetByCompanyProfileIdAsync(companyProfileId);

        var direction = filter.SubjectType == KSeFConstants.SubjectType.Subject2
            ? KSeFConstants.Direction.Received
            : KSeFConstants.Direction.Issued;
        var from = filter.DateRange.From;
        var to = filter.DateRange.To;

        return invoices
            .Where(i => i.Direction == direction)
            .Where(i => !i.InvoiceDate.HasValue || (i.InvoiceDate.Value >= from && i.InvoiceDate.Value <= to))
            .ToList();
    }

    public async Task<InvoiceQueryResponse> QueryInvoicesAsync(
        InvoiceQueryRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_session.IsAuthenticated)
            throw new UnauthorizedAccessException("Nie jesteś zalogowany do KSeF");

        await _authService.RefreshTokenIfNeededAsync(cancellationToken);

        var maxResults = request.MaxResults ?? DefaultMaxResults;
        var pageSize = Math.Clamp(request.PageSize ?? MaxPageSize, MinPageSize, MaxPageSize);
        var from = request.DateRange.From.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
        var to = request.DateRange.To.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ");

        var invoices = new List<InvoiceMetadata>();
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        DateTime? permanentStorageHwmDate = null;
        var hasMore = true;
        var pageOffset = 0;
        var pagesProcessed = 0;

        _logger.LogInformation(
            "Pobieranie faktur (SubjectType: {Type}, dateType: {DateType}, od: {From}, do: {To})",
            request.SubjectType, request.DateRange.DateType, from, to);

        while (hasMore && pagesProcessed < MaxPages && invoices.Count < maxResults)
        {
            var page = await FetchPageAsync(request, from, to, pageOffset, pageSize, cancellationToken);
            pagesProcessed++;
            hasMore = page.HasMore;
            permanentStorageHwmDate ??= page.PermanentStorageHwmDate;

            var pageInvoices = page.Invoices ?? [];
            var newInvoices = pageInvoices
                .Where(invoice => seenIds.Add(invoice.KsefNumber) && MatchesClientSideFilters(invoice, request))
                .Take(maxResults - invoices.Count)
                .ToList();
            invoices.AddRange(newInvoices);

            _logger.LogInformation(
                "Iter {Iter}: +{New} faktur (łącznie: {Total}, hasMore: {HasMore}, isTruncated: {Truncated})",
                pagesProcessed, newInvoices.Count, invoices.Count, page.HasMore, page.IsTruncated);

            var rangeExhausted = page.IsTruncated || (pageOffset + 1) * pageSize >= MaxResultsPerDateRange;
            if (!rangeExhausted)
            {
                pageOffset++;
                continue;
            }

            var cursor = GetDateCursor(pageInvoices, request.DateRange.DateType);
            if (cursor is null || cursor == (request.SortDescending ? to : from))
                break;

            if (request.SortDescending)
                to = cursor;
            else
                from = cursor;

            pageOffset = 0;
        }

        _logger.LogInformation(
            "Pobieranie zakończone: {Count} faktur w {Iterations} iteracjach",
            invoices.Count, pagesProcessed);

        return new InvoiceQueryResponse
        {
            HasMore = hasMore,
            IsTruncated = hasMore || invoices.Count >= maxResults,
            PermanentStorageHwmDate = permanentStorageHwmDate,
            Invoices = SortByDate(invoices, request.SortDescending),
            TotalCount = invoices.Count,
            FetchedAt = DateTime.UtcNow,
            PagesProcessed = pagesProcessed
        };
    }

    private async Task<InvoiceQueryResponse> FetchPageAsync(
        InvoiceQueryRequest request,
        string from,
        string to,
        int pageOffset,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var sortOrder = request.SortDescending ? "Desc" : "Asc";
        var url = $"invoices/query/metadata?sortOrder={sortOrder}&pageOffset={pageOffset}&pageSize={pageSize}";

        using var response = await _apiClient.PostJsonAsync(url, BuildQueryBody(request, from, to), cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw new KSeFApiException(
                $"Pobieranie metadanych faktur nie powiodło się: {KSeFErrorParser.Parse(content)}",
                response.StatusCode);

        return JsonSerializer.Deserialize<InvoiceQueryResponse>(content)
            ?? throw new JsonException("KSeF zwrócił pustą odpowiedź na zapytanie o metadane faktur");
    }

    private static Dictionary<string, object> BuildQueryBody(InvoiceQueryRequest request, string from, string to)
    {
        var body = new Dictionary<string, object>
        {
            ["subjectType"] = request.SubjectType,
            ["dateRange"] = new { dateType = request.DateRange.DateType, from, to }
        };

        if (request.AmountFrom.HasValue || request.AmountTo.HasValue)
            body["amount"] = new { type = "Brutto", from = request.AmountFrom, to = request.AmountTo };

        if (!string.IsNullOrWhiteSpace(request.ContractorNip))
        {
            var contractorNip = request.ContractorNip.Trim();
            if (request.SubjectType == KSeFConstants.SubjectType.Subject1)
                body["buyerIdentifier"] = new { type = "Nip", value = contractorNip };
            else
                body["sellerNip"] = contractorNip;
        }

        if (!string.IsNullOrWhiteSpace(request.InvoiceNumber))
            body["invoiceNumber"] = request.InvoiceNumber.Trim();

        if (!string.IsNullOrWhiteSpace(request.Currency))
            body["currencyCodes"] = new[] { request.Currency.Trim().ToUpperInvariant() };

        return body;
    }

    private static bool MatchesClientSideFilters(InvoiceMetadata invoice, InvoiceQueryRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ContractorName))
            return true;

        var contractorName = request.SubjectType == KSeFConstants.SubjectType.Subject1
            ? invoice.Buyer?.Name
            : invoice.Seller?.Name;

        return contractorName?.Contains(
            request.ContractorName.Trim(), StringComparison.OrdinalIgnoreCase) == true;
    }

    private static string? GetDateCursor(IEnumerable<InvoiceMetadata> invoices, string dateType)
    {
        var lastDate = invoices
            .Select(invoice => dateType switch
            {
                KSeFConstants.DateType.Issue => invoice.IssueDate,
                KSeFConstants.DateType.Invoicing => invoice.InvoicingDate?.ToString("O"),
                _ => invoice.PermanentStorageDate?.ToString("O")
            })
            .LastOrDefault(date => !string.IsNullOrEmpty(date));

        return DateTimeOffset.TryParse(lastDate, out var parsed)
            ? parsed.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ")
            : lastDate;
    }

    private static List<InvoiceMetadata> SortByDate(List<InvoiceMetadata> invoices, bool descending)
    {
        static DateTime SortKey(InvoiceMetadata invoice) =>
            invoice.InvoicingDate ?? invoice.PermanentStorageDate ?? DateTime.MinValue;

        return descending
            ? invoices.OrderByDescending(SortKey).ToList()
            : invoices.OrderBy(SortKey).ToList();
    }
}
