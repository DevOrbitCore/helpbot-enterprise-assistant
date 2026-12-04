using CampusDesk.Api.Auth;
using CampusDesk.Infrastructure.Services;
using CampusDesk.Models.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusDesk.Api.Controllers;

[ApiController]
[Route("api")]
public sealed class AuthController : ControllerBase
{
    private readonly IAuthService _auth;

    public AuthController(IAuthService auth) => _auth = auth;

    [HttpGet("health")]
    [AllowAnonymous]
    public IActionResult Health()
        => Ok(new { status = "ok", service = "campusdesk-erp-backend", version = "2.0.0" });

    [HttpPost("auth/login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
        => Ok(await _auth.LoginAsync(request, ct));

    [HttpPost("auth/logout")]
    [Authorize]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        var token = HttpContext.GetRawToken();
        if (!string.IsNullOrEmpty(token))
            await _auth.LogoutAsync(token, ct);
        return Ok(new { logged_out = true });
    }

    [HttpGet("auth/me")]
    [Authorize]
    public IActionResult GetMe()
        => Ok(new { user = HttpContext.GetCurrentUser() });

    [HttpGet("departments")]
    [Authorize]
    public async Task<IActionResult> ListDepartments(CancellationToken ct)
        => Ok(await _auth.ListDepartmentsAsync(ct));

    [HttpGet("notifications")]
    [Authorize]
    public async Task<IActionResult> GetNotifications(CancellationToken ct)
        => Ok(await _auth.GetNotificationsAsync(HttpContext.GetCurrentUser(), ct));

    [HttpGet("dashboard/summary")]
    [Authorize]
    public async Task<IActionResult> GetDashboardSummary(CancellationToken ct)
        => Ok(await _auth.GetDashboardSummaryAsync(HttpContext.GetCurrentUser(), ct));
}
