using System.Text.Json.Serialization;

namespace KSeF.Backend.Models.Responses.Invoice;

public class SendInvoiceApiResponse
{
    [JsonPropertyName("referenceNumber")]
    public string ReferenceNumber { get; set; } = string.Empty;
}