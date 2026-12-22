using System.Text.Json.Serialization;

namespace KSeF.Backend.Models.Responses.Common;

public class StatusInfo
{
    [JsonPropertyName("code")]
    public int Code { get; set; }

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("details")]
    public List<string>? Details { get; set; }

    [JsonIgnore]
    public string FullDescription => Details is { Count: > 0 }
        ? $"{Description} — {string.Join("; ", Details)}"
        : Description;
}