using System.Security.Claims;
using KSeF.Backend.Models.Common;
using KSeF.Backend.Models.Responses;
using Microsoft.AspNetCore.Mvc;

namespace KSeF.Backend.Controllers;

[ApiController]
public abstract class BaseApiController : ControllerBase
{
    protected int? GetUserId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(claim, out var id) ? id : null;
    }

    protected int RequireUserId() =>
        GetUserId() ?? throw new UnauthorizedAccessException("Token nie zawiera identyfikatora użytkownika");

    protected IActionResult UserResult(AppAuthResult result, string message) =>
        result.Success
            ? Ok(ApiResponse<object>.Ok(new { user = result.User }, message))
            : BadRequest(ApiResponse<object?>.Fail(result.Error ?? "Nieznany błąd"));
}
