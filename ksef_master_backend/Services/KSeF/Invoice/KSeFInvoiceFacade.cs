// Services/KSeF/Invoice/KSeFInvoiceFacade.cs
using KSeF.Backend.Models.Requests;
using KSeF.Backend.Models.Responses.Invoice;
using KSeF.Backend.Models.Responses.Stats;
using KSeF.Backend.Models.Responses.Common;
using KSeF.Backend.Services.Interfaces.KSeF;

namespace KSeF.Backend.Services.KSeF.Invoice;

public class KSeFInvoiceFacade : IKSeFInvoiceService
{
    private readonly IKSeFInvoiceSyncService _syncService;
    private readonly IKSeFInvoiceDetailsService _detailsService;
    private readonly IKSeFInvoiceStatsService _statsService;
    private readonly IKSeFOnlineSessionService _sessionService;
    private readonly IKSeFInvoiceSendService _sendService;

    public KSeFInvoiceFacade(
        IKSeFInvoiceSyncService syncService,
        IKSeFInvoiceDetailsService detailsService,
        IKSeFInvoiceStatsService statsService,
        IKSeFOnlineSessionService sessionService,
        IKSeFInvoiceSendService sendService)
    {
        _syncService = syncService;
        _detailsService = detailsService;
        _statsService = statsService;
        _sessionService = sessionService;
        _sendService = sendService;
    }

    public Task<InvoiceSyncResult> SyncInvoicesAsync(
        int companyProfileId,
        string nip,
        string environment,
        string direction,
        CancellationToken ct = default)
        => _syncService.SyncInvoicesAsync(companyProfileId, nip, environment, direction, ct);

    public Task<InvoiceDetailsResult> GetInvoiceDetailsAsync(string ksefNumber, CancellationToken ct = default)
        => _detailsService.GetInvoiceDetailsAsync(ksefNumber, ct);

    public Task<InvoiceStatsResponse> GetInvoiceStatsAsync(int months = 3, CancellationToken ct = default)
        => _statsService.GetStatsAsync(months, ct);

    public Task<SessionResult> OpenOnlineSessionAsync(CancellationToken ct = default)
        => _sessionService.OpenOnlineSessionAsync(ct);

    public Task<SendInvoiceResult> SendInvoiceAsync(CreateInvoiceRequest invoiceData, CancellationToken ct = default)
        => _sendService.SendInvoiceAsync(invoiceData, ct);
}
