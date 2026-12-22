using System.Text.Json.Serialization;
using KSeF.Backend.Models.Responses.Common;

namespace KSeF.Backend.Models.Responses.Session;

public class SessionStatusResponse
{
    [JsonPropertyName("status")]
    public StatusInfo Status { get; set; } = new();

    [JsonPropertyName("upo")]
    public SessionUpo? Upo { get; set; }

    [JsonPropertyName("failedInvoiceCount")]
    public int? FailedInvoiceCount { get; set; }
}

public class SessionUpo
{
    [JsonPropertyName("pages")]
    public List<SessionUpoPage> Pages { get; set; } = [];
}

public class SessionUpoPage
{
    [JsonPropertyName("referenceNumber")]
    public string ReferenceNumber { get; set; } = string.Empty;
}
