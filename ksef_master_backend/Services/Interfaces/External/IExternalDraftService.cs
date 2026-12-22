// Services/Interfaces/External/IExternalDraftService.cs
using KSeF.Backend.Models;
using KSeF.Backend.Models.Requests;

namespace KSeF.Backend.Services.Interfaces.External;

public interface IExternalDraftService
{
    Task<ExternalDraft?> GetByIdAsync(string id, string sellerNip);
    Task<ExternalDraft?> GetBySmartQuoteIdAsync(string smartQuoteId);
    Task<List<ExternalDraft>> GetAllAsync(string? statusFilter, string sellerNip);
    Task<ExternalDraft> ImportAsync(SmartQuoteImportRequest request);
    Task<ExternalDraft?> ApproveAsync(string id, string processedBy, string sellerNip);
    Task<ExternalDraft?> RejectAsync(string id, string processedBy, string reason, string sellerNip);
}
