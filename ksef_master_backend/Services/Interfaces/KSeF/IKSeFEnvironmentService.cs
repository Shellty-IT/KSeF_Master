namespace KSeF.Backend.Services.Interfaces.KSeF;

public interface IKSeFEnvironmentService
{
    string GetApiBaseUrl(string environment);
    string GetQrBaseUrl(string environment);
}