using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using KSeF.Backend.Services.Interfaces.KSeF;
using KSeF.Backend.Services.KSeF.Session;

namespace KSeF.Backend.Services.KSeF.Common;

public class KSeFApiClient : IKSeFApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IKSeFEnvironmentService _environmentService;
    private readonly KSeFSessionManager _session;

    public KSeFApiClient(
        IHttpClientFactory httpClientFactory,
        IKSeFEnvironmentService environmentService,
        KSeFSessionManager session)
    {
        _httpClientFactory = httpClientFactory;
        _environmentService = environmentService;
        _session = session;
    }

    public Task<HttpResponseMessage> GetAsync(string relativeUrl, CancellationToken cancellationToken) =>
        CreateAuthorizedClient().GetAsync(relativeUrl, cancellationToken);

    public Task<HttpResponseMessage> GetPublicAsync(string relativeUrl, CancellationToken cancellationToken) =>
        CreateClient().GetAsync(relativeUrl, cancellationToken);

    public Task<HttpResponseMessage> PostAsync(string relativeUrl, CancellationToken cancellationToken) =>
        CreateAuthorizedClient().PostAsync(relativeUrl, null, cancellationToken);

    public Task<HttpResponseMessage> PostJsonAsync(
        string relativeUrl,
        object body,
        CancellationToken cancellationToken)
    {
        var content = new StringContent(
            JsonSerializer.Serialize(body, JsonOptions),
            Encoding.UTF8,
            "application/json");

        return CreateAuthorizedClient().PostAsync(relativeUrl, content, cancellationToken);
    }

    private HttpClient CreateAuthorizedClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", _session.AccessToken);
        return client;
    }

    private HttpClient CreateClient()
    {
        var environment = _session.Environment
            ?? throw new InvalidOperationException("Brak środowiska dla aktywnej sesji KSeF");

        var client = _httpClientFactory.CreateClient("KSeF");
        client.BaseAddress = new Uri(_environmentService.GetApiBaseUrl(environment));
        return client;
    }
}
