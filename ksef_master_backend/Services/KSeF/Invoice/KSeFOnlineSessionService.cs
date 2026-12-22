// Services/KSeF/Invoice/KSeFOnlineSessionService.cs
using System.Text.Json;
using System.Security.Cryptography;
using KSeF.Backend.Infrastructure.KSeF;
using KSeF.Backend.Models.Responses.Common;
using KSeF.Backend.Models.Responses.Certificate;
using KSeF.Backend.Models.Responses.Session;
using KSeF.Backend.Services.Interfaces.KSeF;
using KSeF.Backend.Services.KSeF.Session;

namespace KSeF.Backend.Services.KSeF.Invoice;

public class KSeFOnlineSessionService : IKSeFOnlineSessionService
{
    private const int SessionOpenCode = 100;
    private const int FirstErrorCode = 400;
    private const int MaxUpoPollingAttempts = 15;

    private readonly IKSeFApiClient _apiClient;
    private readonly IKSeFAuthService _authService;
    private readonly IKSeFCryptoService _cryptoService;
    private readonly KSeFSessionManager _session;
    private readonly ILogger<KSeFOnlineSessionService> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public KSeFOnlineSessionService(
        IKSeFApiClient apiClient,
        IKSeFAuthService authService,
        IKSeFCryptoService cryptoService,
        KSeFSessionManager session,
        ILogger<KSeFOnlineSessionService> logger)
    {
        _apiClient = apiClient;
        _authService = authService;
        _cryptoService = cryptoService;
        _session = session;
        _logger = logger;
    }

    public TimeSpan UpoPollingDelay { get; init; } = TimeSpan.FromSeconds(2);

    public async Task<SessionResult> OpenOnlineSessionAsync(CancellationToken ct = default)
    {
        if (!_session.IsAuthenticated)
            throw new UnauthorizedAccessException("Brak aktywnej sesji KSeF");

        await _authService.RefreshTokenIfNeededAsync(ct);

        if (_session.HasActiveOnlineSession)
        {
            _logger.LogInformation("Reusing existing online session: {Ref}", _session.SessionReferenceNumber);
            return new SessionResult
            {
                Success = true,
                SessionReferenceNumber = _session.SessionReferenceNumber,
                ValidUntil = _session.SessionValidUntil ?? DateTime.UtcNow.AddHours(1)
            };
        }

        byte[]? aesKey = null;
        byte[]? iv = null;

        try
        {
            var environment = _session.Environment
                ?? throw new InvalidOperationException("Brak środowiska dla aktywnej sesji KSeF");
            var certificates = _session.GetCachedCertificates(environment)
                ?? await FetchCertificatesAsync(environment, ct);

            var now = DateTime.UtcNow;
            var symCert = certificates.FirstOrDefault(c =>
                c.ValidFrom <= now && c.ValidTo > now &&
                c.Usage?.Any(u =>
                    u.Equals("SymmetricKeyEncryption", StringComparison.OrdinalIgnoreCase)) == true);

            if (symCert == null)
                return Fail("Brak ważnego certyfikatu do szyfrowania klucza symetrycznego");

            if (string.IsNullOrWhiteSpace(symCert.PublicKeyId))
                return Fail("Certyfikat KSeF nie zawiera identyfikatora klucza publicznego");

            (aesKey, iv) = _cryptoService.GenerateAesKeyAndIv();
            var encryptedSymmetricKey = _cryptoService.EncryptAesKey(aesKey, symCert.Certificate);

            var requestBody = new
            {
                formCode = new
                {
                    systemCode = "FA (3)",
                    schemaVersion = "1-0E",
                    value = "FA"
                },
                encryption = new
                {
                    encryptedSymmetricKey,
                    initializationVector = Convert.ToBase64String(iv),
                    publicKeyId = symCert.PublicKeyId
                }
            };

            _logger.LogInformation("Otwieram sesję online dla NIP: {Nip}", _session.Nip);

            using var response = await _apiClient.PostJsonAsync("sessions/online", requestBody, ct);
            var responseBody = await response.Content.ReadAsStringAsync(ct);

            _logger.LogInformation("Open session response: {Status}", response.StatusCode);

            if (!response.IsSuccessStatusCode)
            {
                var error = KSeFErrorParser.Parse(responseBody);
                _logger.LogError("Open session error: {Error} | Status: {Status}",
                    error, response.StatusCode);
                return Fail($"Błąd otwierania sesji [{response.StatusCode}]: {error}");
            }

            var sessionResponse = JsonSerializer.Deserialize<OpenSessionResponse>(responseBody, JsonOptions);

            if (sessionResponse == null || string.IsNullOrEmpty(sessionResponse.ReferenceNumber))
                return Fail("Brak referenceNumber w odpowiedzi sesji");

            _session.SetOnlineSession(sessionResponse.ReferenceNumber, sessionResponse.ValidUntil, aesKey, iv);

            _logger.LogInformation("Sesja online otwarta: {Ref}, ważna do: {ValidUntil}",
                sessionResponse.ReferenceNumber, sessionResponse.ValidUntil);

            return new SessionResult
            {
                Success = true,
                SessionReferenceNumber = sessionResponse.ReferenceNumber,
                ValidUntil = sessionResponse.ValidUntil
            };
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogError(ex, "Błąd otwierania sesji online");
            return Fail("Nie udało się otworzyć sesji online KSeF");
        }
        finally
        {
            if (aesKey is not null)
                CryptographicOperations.ZeroMemory(aesKey);
            if (iv is not null)
                CryptographicOperations.ZeroMemory(iv);
        }
    }

    public async Task<SessionUpoResult> CloseSessionAndGetUpoAsync(CancellationToken ct = default)
    {
        await _authService.RefreshTokenIfNeededAsync(ct);

        if (!_session.IsAuthenticated)
            return FailUpo("Brak aktywnego połączenia z KSeF");

        var sessionReference = _session.LastSessionReference;
        if (sessionReference == null)
            return FailUpo("Brak sesji wysyłkowej do zamknięcia");

        try
        {
            var session = await GetSessionStatusAsync(sessionReference, ct);
            if (session.Status.Code == SessionOpenCode)
                await CloseSessionAsync(sessionReference, ct);

            _session.MarkOnlineSessionClosed();

            session = await WaitForUpoAsync(sessionReference, ct);
            if (session.Status.Code >= FirstErrorCode)
                return FailUpo($"Sesja zamknięta, ale KSeF nie wystawił UPO: {session.Status.FullDescription}");

            var upoReference = session.Upo?.Pages.FirstOrDefault()?.ReferenceNumber;

            return new SessionUpoResult
            {
                Success = true,
                SessionReferenceNumber = sessionReference,
                UpoReferenceNumber = upoReference,
                UpoXml = upoReference == null ? null : await GetUpoAsync(sessionReference, upoReference, ct),
                FailedInvoiceCount = session.FailedInvoiceCount ?? 0
            };
        }
        catch (KSeFApiException ex)
        {
            _logger.LogError(ex, "KSeF odrzucił operację na sesji {Ref}", sessionReference);
            return FailUpo(ex.Message);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogError(ex, "Błąd zamykania sesji {Ref}", sessionReference);
            return FailUpo("Nie udało się zamknąć sesji i pobrać UPO");
        }
    }

    private async Task CloseSessionAsync(string sessionReference, CancellationToken ct)
    {
        using var response = await _apiClient.PostAsync($"sessions/online/{sessionReference}/close", ct);
        await ReadSuccessBodyAsync(response, "Błąd zamykania sesji", ct);
        _logger.LogInformation("Sesja online zamknięta: {Ref}", sessionReference);
    }

    private async Task<SessionStatusResponse> WaitForUpoAsync(string sessionReference, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            var session = await GetSessionStatusAsync(sessionReference, ct);
            var isProcessed = session.Upo?.Pages.Count > 0 || session.Status.Code >= FirstErrorCode;

            if (isProcessed || attempt == MaxUpoPollingAttempts)
                return session;

            await Task.Delay(UpoPollingDelay, ct);
        }
    }

    private async Task<SessionStatusResponse> GetSessionStatusAsync(string sessionReference, CancellationToken ct)
    {
        using var response = await _apiClient.GetAsync($"sessions/{sessionReference}", ct);
        var responseBody = await ReadSuccessBodyAsync(response, "Błąd pobierania statusu sesji", ct);

        return JsonSerializer.Deserialize<SessionStatusResponse>(responseBody, JsonOptions)
            ?? throw new InvalidOperationException("Pusta odpowiedź statusu sesji KSeF");
    }

    private async Task<string> GetUpoAsync(string sessionReference, string upoReference, CancellationToken ct)
    {
        using var response = await _apiClient.GetAsync($"sessions/{sessionReference}/upo/{upoReference}", ct);
        return await ReadSuccessBodyAsync(response, "Sesja zamknięta, ale nie udało się pobrać UPO", ct);
    }

    private static async Task<string> ReadSuccessBodyAsync(
        HttpResponseMessage response,
        string errorPrefix,
        CancellationToken ct)
    {
        var responseBody = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
            throw new KSeFApiException(
                $"{errorPrefix}: {KSeFErrorParser.Parse(responseBody)}",
                response.StatusCode);

        return responseBody;
    }

    private async Task<List<CertificateInfo>> FetchCertificatesAsync(string environment, CancellationToken ct)
    {
        using var response = await _apiClient.GetPublicAsync("security/public-key-certificates", ct);
        var responseBody = await ReadSuccessBodyAsync(response, "Błąd pobierania certyfikatów", ct);

        var certificates = ParseCertificates(responseBody);
        if (certificates.Count > 0)
            _session.SetCertificates(environment, certificates);

        return certificates;
    }

    private static List<CertificateInfo> ParseCertificates(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var certificates = root.ValueKind == JsonValueKind.Array
            ? root
            : root.GetProperty("certificates");

        return certificates.Deserialize<List<CertificateInfo>>(JsonOptions) ?? [];
    }

    private static SessionResult Fail(string error) =>
        new() { Success = false, Error = error };

    private static SessionUpoResult FailUpo(string error) =>
        new() { Success = false, Error = error };
}
