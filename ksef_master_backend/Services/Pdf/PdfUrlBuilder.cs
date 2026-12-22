using System.Globalization;
using KSeF.Backend.Infrastructure;
using KSeF.Backend.Services.Interfaces.KSeF;

namespace KSeF.Backend.Services.Pdf;

public class PdfUrlBuilder
{
    private readonly IKSeFEnvironmentService _environmentService;

    public PdfUrlBuilder(IKSeFEnvironmentService environmentService)
    {
        _environmentService = environmentService;
    }

    public string BuildVerificationUrl(string sellerNip, string issueDate, string invoiceHash, string environment)
    {
        if (!FieldFormats.IsNip(sellerNip))
            return string.Empty;

        var formattedDate = FormatDateForUrl(issueDate);
        var hashBase64Url = ConvertToBase64Url(invoiceHash);
        if (formattedDate is null || hashBase64Url is null)
            return string.Empty;

        var baseUrl = _environmentService.GetQrBaseUrl(environment).TrimEnd('/');

        return $"{baseUrl}/invoice/{sellerNip}/{formattedDate}/{hashBase64Url}";
    }

    private static string? FormatDateForUrl(string issueDate)
    {
        return FieldFormats.TryParseIsoDate(issueDate, out var date)
            ? date.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture)
            : null;
    }

    private static string? ConvertToBase64Url(string base64)
    {
        try
        {
            var hashBytes = Convert.FromBase64String(base64);
            if (hashBytes.Length != 32)
                return null;

            return Convert.ToBase64String(hashBytes)
                .Replace("+", "-")
                .Replace("/", "_")
                .TrimEnd('=');
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
