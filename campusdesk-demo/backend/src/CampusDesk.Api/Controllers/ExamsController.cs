using CampusDesk.Api.Auth;
using CampusDesk.Infrastructure.Services;
using CampusDesk.Models.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusDesk.Api.Controllers;

[ApiController]
[Route("api/exams")]
[Authorize]
public sealed class ExamsController : ControllerBase
{
    private readonly IExamService _exams;

    public ExamsController(IExamService exams) => _exams = exams;

    [HttpGet]
    public async Task<IActionResult> ListExams(CancellationToken ct)
        => Ok(await _exams.ListExamsAsync(HttpContext.GetCurrentUser(), ct));

    [HttpPost]
    [Authorize(Roles = "hod,professor")]
    public async Task<IActionResult> CreateExam([FromBody] ExamCreateRequest request, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await _exams.CreateExamAsync(request, HttpContext.GetCurrentUser(), ct));

    [HttpGet("{examId:int}")]
    public async Task<IActionResult> GetExamDetail(int examId, CancellationToken ct)
        => Ok(await _exams.GetExamDetailAsync(examId, HttpContext.GetCurrentUser(), ct));

    [HttpPut("{examId:int}")]
    [Authorize(Roles = "hod,professor")]
    public async Task<IActionResult> UpdateExam(int examId, [FromBody] ExamUpdateRequest request, CancellationToken ct)
        => Ok(await _exams.UpdateExamAsync(examId, request, HttpContext.GetCurrentUser(), ct));

    [HttpDelete("{examId:int}")]
    [Authorize(Roles = "hod,professor")]
    public async Task<IActionResult> DeleteExam(int examId, CancellationToken ct)
        => Ok(await _exams.DeleteExamAsync(examId, HttpContext.GetCurrentUser(), ct));

    [HttpPost("{examId:int}/start")]
    [Authorize(Roles = "student")]
    public async Task<IActionResult> StartAttempt(int examId, CancellationToken ct)
        => Ok(await _exams.StartAttemptAsync(examId, HttpContext.GetCurrentUser(), ct));

    [HttpPut("{examId:int}/save-progress")]
    [Authorize(Roles = "student")]
    public async Task<IActionResult> SaveProgress(int examId, [FromBody] SaveAnswersRequest request, CancellationToken ct)
        => Ok(await _exams.SaveProgressAsync(examId, request, HttpContext.GetCurrentUser(), ct));

    [HttpPost("{examId:int}/submit")]
    [Authorize(Roles = "student")]
    public async Task<IActionResult> SubmitAttempt(int examId, [FromBody] SaveAnswersRequest request, CancellationToken ct)
        => Ok(await _exams.SubmitAttemptAsync(examId, request, HttpContext.GetCurrentUser(), ct));

    [HttpPost("attempts/{attemptId:int}/evaluate")]
    [Authorize(Roles = "hod,professor")]
    public async Task<IActionResult> EvaluateAttempt(int attemptId, [FromBody] EvaluateAttemptRequest request, CancellationToken ct)
        => Ok(await _exams.EvaluateAttemptAsync(attemptId, request, HttpContext.GetCurrentUser(), ct));

    [HttpPost("{examId:int}/publish-results")]
    [Authorize(Roles = "hod,professor")]
    public async Task<IActionResult> PublishResults(int examId, CancellationToken ct)
        => Ok(await _exams.PublishResultsAsync(examId, HttpContext.GetCurrentUser(), ct));
}
