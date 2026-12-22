using System.Text.Json;
using System.Text.Json.Nodes;

namespace KSeF.Backend.Infrastructure.KSeF;

public static class KSeFErrorParser
{
    private const string UnknownError = "Nieznany błąd KSeF";

    public static string Parse(string responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
            return UnknownError;

        try
        {
            var node = JsonNode.Parse(responseBody);
            if (node == null) return UnknownError;

            var msg = Describe((node["exception"]?["exceptionDetailList"] as JsonArray)?.FirstOrDefault())
                ?? Describe((node["errors"] as JsonArray)?.FirstOrDefault())
                ?? Describe(node["status"] as JsonObject)
                ?? node["detail"]?.GetValue<string>()
                ?? node["message"]?.GetValue<string>()
                ?? node["error"]?.GetValue<string>()
                ?? node["description"]?.GetValue<string>();

            return !string.IsNullOrEmpty(msg) ? msg : UnknownError;
        }
        catch
        {
            return responseBody.Length > 300 ? responseBody[..300] : responseBody;
        }
    }

    private static string? Describe(JsonNode? error)
    {
        var description = (error?["exceptionDescription"] ?? error?["description"])?.GetValue<string>();
        if (string.IsNullOrEmpty(description))
            return null;

        return error?["details"] is JsonArray { Count: > 0 } details
            ? $"{description} — {string.Join("; ", details.Select(detail => detail?.GetValue<string>()))}"
            : description;
    }
}
