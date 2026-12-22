// Services/Interfaces/IKSeFCryptoService.cs
namespace KSeF.Backend.Services.Interfaces.KSeF;

public interface IKSeFCryptoService
{
    string EncryptToken(string ksefToken, long timestampMs, string certificateBase64);
    string SignChallenge(string challenge, string ksefToken);
    (byte[] Key, byte[] Iv) GenerateAesKeyAndIv();
    string ComputeSha256Base64(byte[] data);
    byte[] EncryptInvoiceXml(string invoiceXml, byte[] aesKey, byte[] iv);
    string EncryptAesKey(byte[] aesKey, string certificateBase64);
}