using System.Text.Json.Serialization;
using KSeF.Backend.Models.Responses.Common;

namespace KSeF.Backend.Models.Responses.Invoice;

public class SessionInvoiceStatusResponse
{
    [JsonPropertyName("ksefNumber")]
    public string? KsefNumber { get; set; }

    [JsonPropertyName("status")]
    public StatusInfo Status { get; set; } = new();
}
