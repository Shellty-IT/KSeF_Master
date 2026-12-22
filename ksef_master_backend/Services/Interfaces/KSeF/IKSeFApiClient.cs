namespace KSeF.Backend.Services.Interfaces.KSeF;

public interface IKSeFApiClient
{
    Task<HttpResponseMessage> GetAsync(string relativeUrl, CancellationToken cancellationToken);

    Task<HttpResponseMessage> GetPublicAsync(string relativeUrl, CancellationToken cancellationToken);

    Task<HttpResponseMessage> PostAsync(string relativeUrl, CancellationToken cancellationToken);

    Task<HttpResponseMessage> PostJsonAsync(string relativeUrl, object body, CancellationToken cancellationToken);
}
