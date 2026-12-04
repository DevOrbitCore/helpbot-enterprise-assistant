using CampusDesk.Api.Auth;
using CampusDesk.Infrastructure.Services;
using CampusDesk.Models.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusDesk.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize]
public sealed class UsersController : ControllerBase
{
    private readonly IUserService _users;

    public UsersController(IUserService users) => _users = users;

    [HttpGet]
    public async Task<IActionResult> ListUsers([FromQuery] string? role, [FromQuery] string? search, CancellationToken ct)
        => Ok(await _users.ListUsersAsync(HttpContext.GetCurrentUser(), role, search, ct));

    [HttpGet("{userId:int}")]
    [Authorize(Roles = "hod")]
    public async Task<IActionResult> GetUser(int userId, CancellationToken ct)
        => Ok(await _users.GetUserAsync(userId, ct));

    [HttpPost]
    [Authorize(Roles = "hod")]
    public async Task<IActionResult> CreateUser([FromBody] UserCreateRequest request, CancellationToken ct)
    {
        var created = await _users.CreateUserAsync(request, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("{userId:int}")]
    [Authorize(Roles = "hod")]
    public async Task<IActionResult> UpdateUser(int userId, [FromBody] UserUpdateRequest request, CancellationToken ct)
        => Ok(await _users.UpdateUserAsync(userId, request, HttpContext.GetCurrentUser(), ct));

    [HttpPost("{userId:int}/reset-password")]
    [Authorize(Roles = "hod")]
    public async Task<IActionResult> ResetPassword(int userId, [FromBody] PasswordResetRequest request, CancellationToken ct)
        => Ok(await _users.ResetPasswordAsync(userId, request, ct));

    [HttpDelete("{userId:int}")]
    [Authorize(Roles = "hod")]
    public async Task<IActionResult> DeleteUser(int userId, CancellationToken ct)
        => Ok(await _users.DeleteUserAsync(userId, HttpContext.GetCurrentUser(), ct));
}
