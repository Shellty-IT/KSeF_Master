using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using KSeF.Backend.Models.Common;
using KSeF.Backend.Services.Interfaces.KSeF;
using KSeF.Backend.Services.KSeF.Session;

namespace KSeF.Backend.Controllers;

[Route("api/ksef")]
[Produces("application/json")]
[Authorize]
public class KSeFSessionController : BaseApiController
{
    private readonly IKSeFOnlineSessionService _onlineSessionService;
    private readonly KSeFSessionManager _session;
    private readonly ILogger<KSeFSessionController> _logger;

    public KSeFSessionController(
        IKSeFOnlineSessionService onlineSessionService,
        KSeFSessionManager session,
        ILogger<KSeFSessionController> logger)
    {
        _onlineSessionService = onlineSessionService;
        _session = session;
        _logger = logger;
    }

    [HttpPost("session/open")]
    public async Task<IActionResult> OpenSession(CancellationToken ct)
    {
        var result = await _onlineSessionService.OpenOnlineSessionAsync(ct);

        if (!result.Success)
            return BadRequest(ApiResponse<object?>.Fail(result.Error ?? "Otwarcie sesji nie powiodło się"));

        return Ok(ApiResponse<object>.Ok(new
        {
            sessionReferenceNumber = result.SessionReferenceNumber,
            validUntil = result.ValidUntil
        }, "Sesja otwarta"));
    }

    [HttpPost("session/close-and-upo")]
    public async Task<IActionResult> CloseSessionAndGetUpo(CancellationToken ct)
    {
        var result = await _onlineSessionService.CloseSessionAndGetUpoAsync(ct);

        if (!result.Success)
            return BadRequest(ApiResponse<object?>.Fail(result.Error ?? "Zamknięcie sesji nie powiodło się"));

        var upoAvailable = result.UpoXml != null;

        return Ok(ApiResponse<object>.Ok(new
        {
            sessionReferenceNumber = result.SessionReferenceNumber,
            upoAvailable,
            upoReferenceNumber = result.UpoReferenceNumber,
            upoXml = result.UpoXml,
            failedInvoiceCount = result.FailedInvoiceCount
        }, upoAvailable
            ? "Sesja zamknięta, UPO pobrane"
            : "Sesja zamknięta. KSeF jeszcze przygotowuje UPO, spróbuj ponownie za chwilę."));
    }

    [HttpPost("session/close")]
    public IActionResult CloseSession()
    {
        _session.ClearOnlineSession();
        _logger.LogInformation("Online session closed");
        return Ok(ApiResponse.Ok("Sesja wysyłkowa zamknięta"));
    }
}
