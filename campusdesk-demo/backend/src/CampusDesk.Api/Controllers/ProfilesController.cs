using CampusDesk.Api.Auth;
using CampusDesk.Infrastructure.Services;
using CampusDesk.Models.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusDesk.Api.Controllers;

[ApiController]
[Route("api/profiles")]
[Authorize]
public sealed class ProfilesController : ControllerBase
{
    private readonly IProfileService _profiles;

    public ProfilesController(IProfileService profiles) => _profiles = profiles;

    [HttpGet("me")]
    public async Task<IActionResult> GetMyProfile(CancellationToken ct)
        => Ok(await _profiles.GetMyProfileAsync(HttpContext.GetCurrentUser(), ct));

    [HttpPut("me")]
    [Authorize(Roles = "student,professor")]
    public async Task<IActionResult> UpdateMyProfile([FromBody] ProfileUpdateRequest request, CancellationToken ct)
        => Ok(await _profiles.UpdateMyProfileAsync(HttpContext.GetCurrentUser(), request, ct));

    [HttpPost("me/submit")]
    [Authorize(Roles = "student,professor")]
    public async Task<IActionResult> SubmitMyProfile(CancellationToken ct)
        => Ok(await _profiles.SubmitMyProfileAsync(HttpContext.GetCurrentUser(), ct));

    [HttpGet("review")]
    [Authorize(Roles = "hod")]
    public async Task<IActionResult> ListForReview(
        [FromQuery(Name = "profile_type")] string? profileType,
        [FromQuery(Name = "status")] string? statusFilter,
        CancellationToken ct)
        => Ok(await _profiles.ListProfilesForReviewAsync(profileType, statusFilter, ct));

    [HttpPost("review/{profileType}/{profileId:int}/approve")]
    [Authorize(Roles = "hod")]
    public async Task<IActionResult> Approve(string profileType, int profileId, [FromBody] ProfileDecisionRequest? request, CancellationToken ct)
        => Ok(await _profiles.ApproveProfileAsync(profileType, profileId, HttpContext.GetCurrentUser().Id, request?.Reason, ct));

    [HttpPost("review/{profileType}/{profileId:int}/reject")]
    [Authorize(Roles = "hod")]
    public async Task<IActionResult> Reject(string profileType, int profileId, [FromBody] ProfileDecisionRequest request, CancellationToken ct)
        => Ok(await _profiles.RejectProfileAsync(profileType, profileId, HttpContext.GetCurrentUser().Id, request.Reason, ct));

    [HttpPost("review/{profileType}/{profileId:int}/reopen")]
    [Authorize(Roles = "hod")]
    public async Task<IActionResult> Reopen(string profileType, int profileId, [FromBody] ProfileDecisionRequest? request, CancellationToken ct)
        => Ok(await _profiles.ReopenProfileAsync(profileType, profileId, HttpContext.GetCurrentUser().Id, request?.Reason, ct));
}
