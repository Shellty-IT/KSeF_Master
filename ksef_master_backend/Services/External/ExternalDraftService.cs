// Services/External/ExternalDraftService.cs
using Microsoft.EntityFrameworkCore;
using Npgsql;
using KSeF.Backend.Models;
using KSeF.Backend.Models.Data;
using KSeF.Backend.Models.Requests;
using KSeF.Backend.Services.Interfaces.External;

namespace KSeF.Backend.Services.External;

public class DuplicateSmartQuoteIdException : Exception
{
    public string ExistingDraftId { get; }
    public DuplicateSmartQuoteIdException(string existingDraftId)
        : base("A draft with this SmartQuote ID already exists") => ExistingDraftId = existingDraftId;
}

public class ExternalDraftService : IExternalDraftService
{
    private readonly AppDbContext _db;
    private readonly SmartQuoteWebhookClient _webhookClient;
    private readonly ILogger<ExternalDraftService> _logger;

    public ExternalDraftService(
        AppDbContext db,
        SmartQuoteWebhookClient webhookClient,
        ILogger<ExternalDraftService> logger)
    {
        _db = db;
        _webhookClient = webhookClient;
        _logger = logger;
    }

    public async Task<ExternalDraft?> GetByIdAsync(string id, string sellerNip)
    {
        return await _db.ExternalDrafts.FirstOrDefaultAsync(d => d.Id == id && d.SellerNip == sellerNip);
    }

    public async Task<ExternalDraft?> GetBySmartQuoteIdAsync(string smartQuoteId)
    {
        return await _db.ExternalDrafts.FirstOrDefaultAsync(d => d.SmartQuoteId == smartQuoteId);
    }

    public async Task<List<ExternalDraft>> GetAllAsync(string? statusFilter, string sellerNip)
    {
        var query = _db.ExternalDrafts.Where(d => d.SellerNip == sellerNip);

        if (!string.IsNullOrEmpty(statusFilter) &&
            Enum.TryParse<ExternalDraftStatus>(statusFilter, true, out var status))
        {
            query = query.Where(d => d.Status == status);
        }

        return await query.OrderByDescending(d => d.CreatedAt).ToListAsync();
    }

    public async Task<ExternalDraft> ImportAsync(SmartQuoteImportRequest request)
    {
        var draft = new ExternalDraft
        {
            SmartQuoteId = request.SmartQuoteId,
            OfferNumber = request.OfferNumber,
            IssueDate = request.IssueDate,
            DueDate = request.DueDate,
            SellerName = request.Seller.Name,
            SellerNip = request.Seller.Nip,
            SellerAddress = request.Seller.Address,
            SellerCity = request.Seller.City,
            SellerPostalCode = request.Seller.PostalCode,
            BuyerName = request.Buyer.Name,
            BuyerNip = request.Buyer.Nip,
            BuyerAddress = request.Buyer.Address,
            BuyerCity = request.Buyer.City,
            BuyerPostalCode = request.Buyer.PostalCode,
            Items = request.Items.Select(i => new ExternalDraftItem
            {
                Name = i.Name,
                Description = i.Description,
                Quantity = i.Quantity,
                Unit = i.Unit,
                UnitPrice = i.UnitPrice,
                VatRate = i.VatRate,
                Discount = i.Discount,
                TotalNet = i.TotalNet,
                TotalVat = i.TotalVat,
                TotalGross = i.TotalGross
            }).ToList(),
            TotalNet = request.TotalNet,
            TotalVat = request.TotalVat,
            TotalGross = request.TotalGross,
            Currency = request.Currency.ToUpperInvariant(),
            PaymentDays = request.PaymentDays
        };

        _db.ExternalDrafts.Add(draft);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            // Race condition: two simultaneous requests for the same smartQuoteId.
            // The unique index caught the duplicate — return the existing draft id.
            _db.ChangeTracker.Clear();
            var existing = await _db.ExternalDrafts
                .Where(d => d.SmartQuoteId == request.SmartQuoteId)
                .Select(d => d.Id)
                .FirstOrDefaultAsync();

            throw new DuplicateSmartQuoteIdException(existing ?? "unknown");
        }

        _logger.LogInformation(
            "Imported SmartQuote draft: {SmartQuoteId} -> {DraftId}",
            request.SmartQuoteId, draft.Id);

        return draft;
    }

    public async Task<ExternalDraft?> ApproveAsync(string id, string processedBy, string sellerNip)
    {
        var draft = await ProcessPendingAsync(id, sellerNip, ExternalDraftStatus.APPROVED, processedBy);
        if (draft == null) return null;

        _logger.LogInformation(
            "Approved draft: {DraftId} (SmartQuoteId: {SmartQuoteId})",
            id, draft.SmartQuoteId);

        _ = _webhookClient.SendWithRetryAsync(draft.SmartQuoteId, "approved", draft.Id, "Faktura zatwierdzona");

        return draft;
    }

    public async Task<ExternalDraft?> RejectAsync(string id, string processedBy, string reason, string sellerNip)
    {
        var draft = await ProcessPendingAsync(id, sellerNip, ExternalDraftStatus.REJECTED, processedBy, reason);
        if (draft == null) return null;

        _logger.LogInformation(
            "Rejected draft: {DraftId} (SmartQuoteId: {SmartQuoteId}), reason: {Reason}",
            id, draft.SmartQuoteId, reason);

        _ = _webhookClient.SendWithRetryAsync(draft.SmartQuoteId, "rejected", null, reason);

        return draft;
    }

    // Fix #2: atomic conditional UPDATE prevents double-approve race condition.
    private async Task<ExternalDraft?> ProcessPendingAsync(
        string id,
        string sellerNip,
        ExternalDraftStatus status,
        string processedBy,
        string? rejectionReason = null)
    {
        var processedAt = DateTime.UtcNow;
        var affected = await _db.ExternalDrafts
            .Where(d => d.Id == id && d.SellerNip == sellerNip && d.Status == ExternalDraftStatus.PENDING)
            .ExecuteUpdateAsync(update => update
                .SetProperty(d => d.Status, status)
                .SetProperty(d => d.ProcessedAt, processedAt)
                .SetProperty(d => d.ProcessedBy, processedBy)
                .SetProperty(d => d.RejectionReason, rejectionReason));

        return affected == 0
            ? null
            : await _db.ExternalDrafts.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id);
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: "23505" };
}
