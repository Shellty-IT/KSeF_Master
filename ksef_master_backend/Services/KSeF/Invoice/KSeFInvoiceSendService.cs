// Services/KSeF/Invoice/KSeFInvoiceSendService.cs
using System.Text;
using System.Text.Json;
using KSeF.Backend.Infrastructure.KSeF;
using KSeF.Backend.Models.Requests;
using KSeF.Backend.Models.Responses.Invoice;
using KSeF.Backend.Models.Responses.Common;
using KSeF.Backend.Services.Interfaces.KSeF;
using KSeF.Backend.Services.KSeF.Session;
using KSeF.Backend.Services.Invoice;

namespace KSeF.Backend.Services.KSeF.Invoice;

public class KSeFInvoiceSendService : IKSeFInvoiceSendService
{
    private const int AcceptedCode = 200;
    private const int FirstErrorCode = 400;
    private const int MaxStatusPollingAttempts = 15;

    private readonly IKSeFApiClient _apiClient;
    private readonly IKSeFAuthService _authService;
    private readonly IKSeFCryptoService _cryptoService;
    private readonly IKSeFOnlineSessionService _sessionService;
    private readonly KSeFSessionManager _session;
    private readonly InvoiceXmlGenerator _xmlGenerator;
    private readonly ILogger<KSeFInvoiceSendService> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public KSeFInvoiceSendService(
        IKSeFApiClient apiClient,
        IKSeFAuthService authService,
        IKSeFCryptoService cryptoService,
        IKSeFOnlineSessionService sessionService,
        KSeFSessionManager session,
        InvoiceXmlGenerator xmlGenerator,
        ILogger<KSeFInvoiceSendService> logger)
    {
        _apiClient = apiClient;
        _authService = authService;
        _cryptoService = cryptoService;
        _sessionService = sessionService;
        _session = session;
        _xmlGenerator = xmlGenerator;
        _logger = logger;
    }

    public TimeSpan StatusPollingDelay { get; init; } = TimeSpan.FromSeconds(2);

    public async Task<SendInvoiceResult> SendInvoiceAsync(
        CreateInvoiceRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_session.IsAuthenticated)
            throw new UnauthorizedAccessException("Brak aktywnej sesji KSeF");

        await _authService.RefreshTokenIfNeededAsync(cancellationToken);

        var sessionNip = _session.Nip;
        if (!string.IsNullOrEmpty(sessionNip) && request.Seller != null && request.Seller.Nip != sessionNip)
            request.Seller.Nip = sessionNip;

        if (!_session.HasActiveOnlineSession)
        {
            _logger.LogInformation("Brak aktywnej sesji wysyłkowej — otwieram automatycznie");
            var sessionResult = await _sessionService.OpenOnlineSessionAsync(cancellationToken);
            if (!sessionResult.Success)
                return Fail($"Nie można otworzyć sesji wysyłkowej: {sessionResult.Error}");
        }

        try
        {
            var invoiceXml = _xmlGenerator.Generate(request);
            var invoiceBytes = new UTF8Encoding(false).GetBytes(invoiceXml);
            var invoiceHash = _cryptoService.ComputeSha256Base64(invoiceBytes);

            var encryptedInvoice = _cryptoService.EncryptInvoiceXml(invoiceXml, _session.AesKey!, _session.Iv!);
            var encryptedInvoiceHash = _cryptoService.ComputeSha256Base64(encryptedInvoice);

            var requestBody = new
            {
                invoiceHash,
                invoiceSize = invoiceBytes.Length,
                encryptedInvoiceHash,
                encryptedInvoiceSize = encryptedInvoice.Length,
                encryptedInvoiceContent = Convert.ToBase64String(encryptedInvoice),
                offlineMode = false
            };

            var sessionReference = _session.SessionReferenceNumber!;

            _logger.LogInformation("Wysyłanie faktury {Number} do sesji {Ref}",
                request.InvoiceNumber, sessionReference);

            using var response = await _apiClient.PostJsonAsync(
                $"sessions/online/{sessionReference}/invoices", requestBody, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            _logger.LogInformation("Send invoice response: {Status}", response.StatusCode);

            if (!response.IsSuccessStatusCode)
            {
                var error = KSeFErrorParser.Parse(responseBody);
                _logger.LogError("Send invoice error: {Error} | Status: {Status}", error, response.StatusCode);
                return Fail($"Błąd wysyłania faktury: {error}");
            }

            var invoiceReference = JsonSerializer
                .Deserialize<SendInvoiceApiResponse>(responseBody, JsonOptions)!.ReferenceNumber;
            var invoice = await WaitForInvoiceStatusAsync(sessionReference, invoiceReference, cancellationToken);

            if (invoice?.Status.Code >= FirstErrorCode)
                return Fail($"KSeF odrzucił fakturę: {invoice.Status.FullDescription}");

            return new SendInvoiceResult
            {
                Success = true,
                ElementReferenceNumber = invoiceReference,
                KsefNumber = invoice?.KsefNumber,
                ProcessingCode = invoice?.Status.Code,
                ProcessingDescription = invoice?.Status.Description,
                InvoiceHash = invoiceHash
            };
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(ex, "Błąd wysyłania faktury: {Number}", request.InvoiceNumber);
            return Fail("Nie udało się wysłać faktury do KSeF");
        }
    }

    private async Task<SessionInvoiceStatusResponse?> WaitForInvoiceStatusAsync(
        string sessionReference,
        string invoiceReference,
        CancellationToken cancellationToken)
    {
        SessionInvoiceStatusResponse? invoice = null;

        try
        {
            for (var attempt = 1; attempt <= MaxStatusPollingAttempts; attempt++)
            {
                await Task.Delay(StatusPollingDelay, cancellationToken);

                using var response = await _apiClient.GetAsync(
                    $"sessions/{sessionReference}/invoices/{invoiceReference}", cancellationToken);
                var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Nie udało się sprawdzić statusu faktury {Ref}: {Error}",
                        invoiceReference, KSeFErrorParser.Parse(responseBody));
                    break;
                }

                invoice = JsonSerializer.Deserialize<SessionInvoiceStatusResponse>(responseBody, JsonOptions);
                if (invoice?.Status.Code >= AcceptedCode)
                    break;
            }
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Nie udało się sprawdzić statusu faktury {Ref}", invoiceReference);
        }

        return invoice;
    }

    private static SendInvoiceResult Fail(string error) =>
        new() { Success = false, Error = error };
}
