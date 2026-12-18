using KSeF.Backend.Models.Requests;

namespace KSeF.Backend.Services.Interfaces.Pdf;

public interface IPdfGeneratorService
{
    /// <summary>
    /// Generuje PDF faktury na podstawie danych lokalnych
    /// </summary>
    byte[] GeneratePdf(GeneratePdfRequest request);
}
