using CampusDesk.Api.Auth;
using CampusDesk.Infrastructure.Services;
using CampusDesk.Models.Dtos;
using CampusDesk.Models.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusDesk.Api.Controllers;

[ApiController]
[Route("api/library")]
[Authorize]
public sealed class LibraryController : ControllerBase
{
    private readonly ILibraryService _library;

    public LibraryController(ILibraryService library) => _library = library;

    [HttpGet]
    public async Task<IActionResult> ListBooks([FromQuery] string? subject, [FromQuery] string? search, CancellationToken ct)
        => Ok(await _library.ListBooksAsync(subject, search, ct));

    [HttpPost]
    [Authorize(Roles = "hod,professor")]
    [RequestSizeLimit(25 * 1024 * 1024)]
    public async Task<IActionResult> UploadBook(
        [FromForm] string title,
        [FromForm] string? description,
        [FromForm] string? subject,
        IFormFile? file,
        CancellationToken ct)
    {
        if (file is null)
            throw new BadRequestException("PDF file is required.");

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, ct);

        var created = await _library.UploadBookAsync(
            title,
            description ?? string.Empty,
            subject ?? "General",
            file.FileName,
            ms.ToArray(),
            HttpContext.GetCurrentUser(),
            ct);

        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("{bookId:int}")]
    [Authorize(Roles = "hod,professor")]
    public async Task<IActionResult> UpdateBook(int bookId, [FromBody] LibraryUpdateRequest request, CancellationToken ct)
        => Ok(await _library.UpdateBookAsync(bookId, request, HttpContext.GetCurrentUser(), ct));

    [HttpDelete("{bookId:int}")]
    [Authorize(Roles = "hod,professor")]
    public async Task<IActionResult> DeleteBook(int bookId, CancellationToken ct)
        => Ok(await _library.DeleteBookAsync(bookId, HttpContext.GetCurrentUser(), ct));

    [HttpGet("{bookId:int}/file")]
    public async Task<IActionResult> ServeBookPdf(int bookId, [FromQuery] bool download = false, CancellationToken ct = default)
    {
        var result = await _library.GetBookFileAsync(bookId, ct);
        var disposition = download ? "attachment" : "inline";
        var safeFileName = result.FileName.Replace("\"", "");
        Response.Headers.ContentDisposition = $"{disposition}; filename=\"{safeFileName}\"";
        return PhysicalFile(result.FullPath, result.MimeType);
    }
}
