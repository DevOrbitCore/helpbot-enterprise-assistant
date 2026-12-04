using CampusDesk.Api.Auth;
using CampusDesk.Infrastructure.Services;
using CampusDesk.Models.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusDesk.Api.Controllers;

[ApiController]
[Route("api/courses")]
[Authorize]
public sealed class CoursesController : ControllerBase
{
    private readonly ICourseService _courses;

    public CoursesController(ICourseService courses) => _courses = courses;

    [HttpGet]
    public async Task<IActionResult> ListCourses(CancellationToken ct)
        => Ok(await _courses.ListCoursesAsync(HttpContext.GetCurrentUser(), ct));

    [HttpPost]
    [Authorize(Roles = "hod,professor")]
    public async Task<IActionResult> CreateCourse([FromBody] CourseCreateRequest request, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await _courses.CreateCourseAsync(request, HttpContext.GetCurrentUser(), ct));

    [HttpGet("{courseId:int}")]
    public async Task<IActionResult> GetCourseDetail(int courseId, CancellationToken ct)
        => Ok(await _courses.GetCourseDetailAsync(courseId, HttpContext.GetCurrentUser(), ct));

    [HttpPut("{courseId:int}")]
    [Authorize(Roles = "hod,professor")]
    public async Task<IActionResult> UpdateCourse(int courseId, [FromBody] CourseUpdateRequest request, CancellationToken ct)
        => Ok(await _courses.UpdateCourseAsync(courseId, request, HttpContext.GetCurrentUser(), ct));

    [HttpDelete("{courseId:int}")]
    [Authorize(Roles = "hod,professor")]
    public async Task<IActionResult> DeleteCourse(int courseId, CancellationToken ct)
        => Ok(await _courses.DeleteCourseAsync(courseId, HttpContext.GetCurrentUser(), ct));

    [HttpPost("{courseId:int}/register")]
    [Authorize(Roles = "student")]
    public async Task<IActionResult> Register(int courseId, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await _courses.RegisterForCourseAsync(courseId, HttpContext.GetCurrentUser(), ct));

    [HttpPost("{courseId:int}/activities")]
    [Authorize(Roles = "hod,professor")]
    public async Task<IActionResult> CreateActivity(int courseId, [FromBody] ActivityCreateRequest request, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await _courses.CreateActivityAsync(courseId, request, HttpContext.GetCurrentUser(), ct));

    [HttpPost("activities/{activityId:int}/submit")]
    [Authorize(Roles = "student")]
    public async Task<IActionResult> SubmitActivity(int activityId, [FromBody] ActivitySubmissionRequest request, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await _courses.SubmitActivityAsync(activityId, request, HttpContext.GetCurrentUser(), ct));

    [HttpPost("submissions/{submissionId:int}/grade")]
    [Authorize(Roles = "hod,professor")]
    public async Task<IActionResult> GradeSubmission(int submissionId, [FromBody] SubmissionGradeRequest request, CancellationToken ct)
        => Ok(await _courses.GradeSubmissionAsync(submissionId, request, HttpContext.GetCurrentUser(), ct));
}
