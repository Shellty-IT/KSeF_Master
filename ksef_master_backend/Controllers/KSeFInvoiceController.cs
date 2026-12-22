using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using KSeF.Backend.Models.Common;
using KSeF.Backend.Models.Constants;
using KSeF.Backend.Models.Data;
using KSeF.Backend.Models.Requests;
using KSeF.Backend.Repositories;
using KSeF.Backend.Services.Interfaces.KSeF;
using KSeF.Backend.Services.Interfaces.Pdf;

namespace KSeF.Backend.Controllers;

[Route("api/ksef")]
[Produces("application/json")]
[Authorize]
public class KSeFInvoiceController : BaseApiController
{
    private readonly ICompanyRepository _companyRepository;
    private readonly ILogger<KSeFInvoiceController> _logger;

    public KSeFInvoiceController(
        ICompanyRepository companyRepository,
        ILogger<KSeFInvoiceController> logger)
    {
        _companyRepository = companyRepository;
        _logger = logger;
    }

    [HttpGet("invoices/cached")]
    public async Task<IActionResult> GetCachedInvoices(
        [FromServices] IInvoiceRepository invoiceRepository)
    {
        var company = await GetCompanyAsync();
        var cached = await invoiceRepository.GetByCompanyProfileIdAsync(company.Id);
        _logger.LogInformation("GetCachedInvoices: zwrócono {Count} faktur z bazy", cached.Count);

        return Ok(ApiResponse<object>.Ok(new
        {
            invoices = cached,
            totalCount = cached.Count,
            fetchedAt = DateTime.UtcNow
        }));
    }

    [HttpPost("invoices/sync")]
    public async Task<IActionResult> SyncInvoices(
        [FromServices] IKSeFInvoiceSyncService syncService,
        CancellationToken ct)
    {
        var company = await GetCompanyAsync();
        _logger.LogInformation("SyncInvoices: companyProfileId={Id}, NIP={Nip}", company.Id, company.Nip);

        var issued = await syncService.SyncInvoicesAsync(
            company.Id, company.Nip, company.KsefEnvironment, KSeFConstants.Direction.Issued, ct);
        var received = await syncService.SyncInvoicesAsync(
            company.Id, company.Nip, company.KsefEnvironment, KSeFConstants.Direction.Received, ct);

        return Ok(ApiResponse<object>.Ok(new
        {
            issued = new { newCount = issued.NewCount, totalFetched = issued.TotalFetched },
            received = new { newCount = received.NewCount, totalFetched = received.TotalFetched },
            hasMore = issued.HasMore || received.HasMore,
            syncedAt = DateTime.UtcNow
        }));
    }

    [HttpPost("invoices")]
    public async Task<IActionResult> GetInvoices(
        [FromBody] InvoiceQueryRequest request,
        [FromServices] IKSeFInvoiceQueryService queryService,
        CancellationToken ct)
    {
        var company = await GetCompanyAsync();
        _logger.LogInformation("GetInvoices: querying KSeF for companyProfileId={Id}", company.Id);

        var response = await queryService.QueryInvoicesAsync(request, ct);

        return Ok(ApiResponse<object>.Ok(response));
    }

    [HttpGet("invoices/stats")]
    public async Task<IActionResult> GetInvoiceStats(
        [FromServices] IKSeFInvoiceStatsService statsService,
        [FromQuery] int months = 3,
        CancellationToken ct = default)
    {
        if (months < 1) months = 1;
        if (months > 12) months = 12;

        _logger.LogInformation("GetInvoiceStats: months={Months}", months);

        var stats = await statsService.GetStatsAsync(months, ct);
        return Ok(ApiResponse<object>.Ok(stats));
    }

    [HttpPost("invoice/send")]
    public async Task<IActionResult> SendInvoice(
        [FromBody] CreateInvoiceRequest request,
        [FromServices] IKSeFInvoiceSendService sendService,
        CancellationToken ct)
    {
        _logger.LogInformation("SendInvoice: {Number}", request.InvoiceNumber);

        var result = await sendService.SendInvoiceAsync(request, ct);

        if (!result.Success)
            return BadRequest(ApiResponse<object?>.Fail(result.Error ?? "Wysyłka faktury nie powiodła się"));

        return Ok(ApiResponse<object>.Ok(new
        {
            elementReferenceNumber = result.ElementReferenceNumber,
            ksefNumber = result.KsefNumber,
            processingCode = result.ProcessingCode,
            processingDescription = result.ProcessingDescription,
            invoiceHash = result.InvoiceHash
        }, result.KsefNumber is null
            ? "Faktura przyjęta do przetwarzania w KSeF"
            : "Faktura przyjęta przez KSeF"));
    }

    [HttpPost("invoice/pdf")]
    public IActionResult GeneratePdf(
        [FromBody] GeneratePdfRequest request,
        [FromServices] IPdfGeneratorService pdfService)
    {
        _logger.LogInformation("GeneratePdf: {Number}", request.InvoiceNumber);

        if (string.IsNullOrEmpty(request.InvoiceHash))
            return BadRequest(ApiResponse<object?>.Fail("Hash faktury jest wymagany"));

        var pdfBytes = pdfService.GeneratePdf(request);
        var fileName = SanitizeFileName(request.InvoiceNumber ?? "faktura") + ".pdf";
        return File(pdfBytes, "application/pdf", fileName);
    }

    [HttpGet("invoice/{ksefNumber}")]
    public async Task<IActionResult> GetInvoiceDetails(
        string ksefNumber,
        [FromServices] IKSeFInvoiceDetailsService detailsService,
        CancellationToken ct)
    {
        _logger.LogInformation("GetInvoiceDetails: {KsefNumber}", ksefNumber);

        if (string.IsNullOrWhiteSpace(ksefNumber))
            return BadRequest(ApiResponse<object?>.Fail("Numer KSeF jest wymagany"));

        var result = await detailsService.GetInvoiceDetailsAsync(ksefNumber, ct);

        if (!result.Success)
            return BadRequest(ApiResponse<object?>.Fail(result.Error ?? "Pobieranie szczegółów faktury nie powiodło się"));

        return Ok(ApiResponse<object>.Ok(result));
    }

    private async Task<CompanyProfile> GetCompanyAsync() =>
        await _companyRepository.GetByUserIdAsync(RequireUserId())
            ?? throw new InvalidOperationException("Brak skonfigurowanej firmy");

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return string.Join("-", name.Split(invalid, StringSplitOptions.RemoveEmptyEntries));
    }
}
