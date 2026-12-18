using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using KSeF.Backend.Models.Common;
using KSeF.Backend.Models.Requests;
using KSeF.Backend.Services.Interfaces.Auth;

namespace KSeF.Backend.Controllers;

[Route("api/auth/company")]
[Authorize]
public class CertificateController : BaseApiController
{
    private readonly ICertificateService _certificateService;

    public CertificateController(ICertificateService certificateService)
    {
        _certificateService = certificateService;
    }

    [HttpPost("certificate")]
    public async Task<IActionResult> UploadCertificate([FromBody] UploadCertificateRequest request)
    {
        var result = await _certificateService.UploadCertificateAsync(RequireUserId(), request);

        return UserResult(result, "Certyfikat został przesłany");
    }

    [HttpPut("auth-method")]
    public async Task<IActionResult> SwitchAuthMethod([FromBody] SwitchAuthMethodRequest request)
    {
        var result = await _certificateService.SwitchAuthMethodAsync(RequireUserId(), request);

        return UserResult(result, $"Metoda uwierzytelniania zmieniona na: {request.AuthMethod}");
    }

    [HttpDelete("certificate")]
    public async Task<IActionResult> DeleteCertificate()
    {
        var result = await _certificateService.DeleteCertificateAsync(RequireUserId());

        return UserResult(result, "Certyfikat został usunięty");
    }

    [HttpGet("certificate/info")]
    public async Task<IActionResult> GetCertificateInfo()
    {
        var info = await _certificateService.GetCertificateInfoAsync(RequireUserId());

        if (info == null)
            return NotFound(ApiResponse<object?>.Fail("Brak informacji o certyfikacie"));

        return Ok(ApiResponse<object>.Ok(info));
    }
}
