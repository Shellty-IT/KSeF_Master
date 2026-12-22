// Services/Interfaces/IKSeFInvoiceQueryService.cs
using KSeF.Backend.Models.Requests;
using KSeF.Backend.Models.Responses.Invoice;

namespace KSeF.Backend.Services.Interfaces.KSeF;

public interface IKSeFInvoiceQueryService
{
    Task<InvoiceQueryResponse> QueryInvoicesAsync(
        InvoiceQueryRequest request,
        CancellationToken cancellationToken = default);
}
