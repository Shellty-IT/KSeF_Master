using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace KSeF.Backend.Services.External;

public class SmartQuoteWebhookClient
{
    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<SmartQuoteWebhookClient> _logger;

    public SmartQuoteWebhookClient(
        IConfiguration configuration,
        IHttpClientFactory httpClientFactory,
        ILogger<SmartQuoteWebhookClient> logger)
    {
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    // Retry with exponential backoff (1s, 2s, 4s). Fire-and-forget caller ignores the Task.
    public async Task SendWithRetryAsync(string smartQuoteId, string action, string? externalId, string message)
    {
        const int maxAttempts = 4;
        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            try
            {
                await SendAsync(smartQuoteId, action, externalId, message);
                return;
            }
            catch (Exception ex) when (attempt < maxAttempts - 1)
            {
                var delay = TimeSpan.FromSeconds(Math.Pow(2, attempt)); // 1s, 2s, 4s
                _logger.LogWarning(
                    ex,
                    "Webhook attempt {Attempt}/{Max} failed for {SmartQuoteId}, retrying in {Delay}s",
                    attempt + 1, maxAttempts, smartQuoteId, delay.TotalSeconds);
                await Task.Delay(delay);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "All {Max} webhook attempts failed for {SmartQuoteId}",
                    maxAttempts, smartQuoteId);
            }
        }
    }

    // HMAC-SHA256 signing (timestamp + smartQuoteId + action).
    // SmartQuote verifies the same on receive. Prevents spoofed callbacks and replay attacks.
    private async Task SendAsync(
        string smartQuoteId,
        string action,
        string? externalId,
        string message)
    {
        var webhookUrl = _configuration.GetValue<string>("SmartQuote:WebhookUrl");
        var apiKey = _configuration.GetValue<string>("SmartQuote:ApiKey");

        if (string.IsNullOrEmpty(webhookUrl) || string.IsNullOrEmpty(apiKey))
        {
            _logger.LogWarning("SmartQuote webhook not configured, skipping callback");
            return;
        }

        var payload = new { smartQuoteId, action, externalId, message };
        var jsonBody = JsonSerializer.Serialize(payload);
        var fullUrl = $"{webhookUrl.TrimEnd('/')}/api/ksef/webhook";

        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var signature = ComputeHmacSha256(apiKey, $"{timestamp}.{smartQuoteId}.{action}");

        _logger.LogInformation(
            "Sending webhook to {Url}: {Action} for {SmartQuoteId}",
            fullUrl, action, smartQuoteId);

        var client = _httpClientFactory.CreateClient("SmartQuoteWebhook");
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, fullUrl);
        httpRequest.Headers.Add("X-API-Key", apiKey);
        httpRequest.Headers.Add("X-Timestamp", timestamp);
        httpRequest.Headers.Add("X-Signature", signature);
        httpRequest.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

        using var response = await client.SendAsync(httpRequest);

        if (response.IsSuccessStatusCode)
        {
            _logger.LogInformation("Webhook delivered for {SmartQuoteId}", smartQuoteId);
        }
        else
        {
            _logger.LogWarning(
                "Webhook returned {StatusCode} for {SmartQuoteId}",
                response.StatusCode, smartQuoteId);
            // Throw so the retry wrapper can attempt again
            throw new HttpRequestException($"Webhook non-success: {response.StatusCode}");
        }
    }

    private static string ComputeHmacSha256(string key, string data)
    {
        var keyBytes = Encoding.UTF8.GetBytes(key);
        var dataBytes = Encoding.UTF8.GetBytes(data);
        using var hmac = new HMACSHA256(keyBytes);
        return Convert.ToHexString(hmac.ComputeHash(dataBytes)).ToLowerInvariant();
    }
}
