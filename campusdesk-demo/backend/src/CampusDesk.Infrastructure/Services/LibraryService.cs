using CampusDesk.Infrastructure.Data;
using CampusDesk.Models.Dtos;
using CampusDesk.Models.Entities;
using CampusDesk.Models.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CampusDesk.Infrastructure.Services;

public sealed record LibraryPdfFileResult(string FullPath, string FileName, string MimeType);

public interface ILibraryService
{
    Task<List<Dictionary<string, object?>>> ListBooksAsync(string? subject, string? search, CancellationToken ct = default);
    Task<Dictionary<string, object?>> UploadBookAsync(string title, string description, string subject, string originalFileName, byte[] content, AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> UpdateBookAsync(int bookId, LibraryUpdateRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> DeleteBookAsync(int bookId, AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<LibraryPdfFileResult> GetBookFileAsync(int bookId, CancellationToken ct = default);
}

public sealed class LibraryService : ILibraryService
{
    private static readonly byte[] PdfMagicHeader = "%PDF-"u8.ToArray();

    private readonly CampusDeskDbContext _db;
    private readonly LibraryStorageOptions _storage;

    public LibraryService(CampusDeskDbContext db, IOptions<LibraryStorageOptions> storage)
    {
        _db = db;
        _storage = storage.Value;
    }

    private string GetUploadsRoot()
    {
        var configured = string.IsNullOrWhiteSpace(_storage.UploadsPath) ? "data/library_pdfs" : _storage.UploadsPath;
        return Path.GetFullPath(configured);
    }

    private string ResolveSafeFilePath(string storedPath)
    {
        var root = GetUploadsRoot();
        var fileNameOnly = Path.GetFileName(storedPath);
        var full = Path.GetFullPath(Path.Combine(root, fileNameOnly));
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new BadRequestException("Invalid stored file path.");
        return full;
    }

    public async Task<List<Dictionary<string, object?>>> ListBooksAsync(string? subject, string? search, CancellationToken ct = default)
    {
        var query = _db.LibraryBooks
            .AsNoTracking()
            .Include(b => b.Uploader)
            .Include(b => b.Department)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(subject))
        {
            var s = subject.Trim().ToLowerInvariant();
            query = query.Where(b => b.Subject.ToLower() == s);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLowerInvariant();
            query = query.Where(b =>
                b.Title.ToLower().Contains(q) ||
                b.Description.ToLower().Contains(q) ||
                b.Subject.ToLower().Contains(q));
        }

        var books = await query.OrderByDescending(b => b.CreatedAt).ToListAsync(ct);
        return books.Select(b => new Dictionary<string, object?>
        {
            ["id"] = b.Id,
            ["title"] = b.Title,
            ["description"] = b.Description,
            ["subject"] = b.Subject,
            ["department_id"] = b.DepartmentId,
            ["file_name"] = b.FileName,
            ["file_size_bytes"] = b.FileSizeBytes,
            ["mime_type"] = b.MimeType,
            ["uploaded_by"] = b.UploadedBy,
            ["created_at"] = b.CreatedAt.ToString("O"),
            ["updated_at"] = b.UpdatedAt.ToString("O"),
            ["uploaded_by_name"] = b.Uploader?.FullName,
            ["department_name"] = b.Department?.Name
        }).ToList();
    }

    public async Task<Dictionary<string, object?>> UploadBookAsync(
        string title,
        string description,
        string subject,
        string originalFileName,
        byte[] content,
        AuthenticatedUserDto currentUser,
        CancellationToken ct = default)
    {
        var cleanName = Path.GetFileName(string.IsNullOrWhiteSpace(originalFileName) ? "document.pdf" : originalFileName);
        if (!cleanName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            throw new BadRequestException("Only PDF (.pdf) documents are allowed in the Academic Library.");

        if (content.Length == 0)
            throw new BadRequestException("Uploaded PDF file is empty.");

        var maxMb = _storage.MaxPdfMb > 0 ? _storage.MaxPdfMb : 15;
        if (content.Length > (long)maxMb * 1024 * 1024)
            throw new PayloadTooLargeException($"PDF file exceeds maximum size of {maxMb} MB.");

        if (content.Length < PdfMagicHeader.Length || !content.AsSpan(0, PdfMagicHeader.Length).SequenceEqual(PdfMagicHeader))
            throw new BadRequestException("Invalid PDF file content. File signature must begin with %PDF-.");

        var root = GetUploadsRoot();
        Directory.CreateDirectory(root);

        var storedFilename = $"{Guid.NewGuid():N}.pdf";
        var fullPath = ResolveSafeFilePath(storedFilename);
        await File.WriteAllBytesAsync(fullPath, content, ct);

        var now = DateTimeOffset.UtcNow;
        var book = new LibraryBook
        {
            Title = title.Trim(),
            Description = description.Trim(),
            Subject = string.IsNullOrWhiteSpace(subject) ? "General" : subject.Trim(),
            DepartmentId = currentUser.DepartmentId,
            FileName = cleanName,
            StoredPath = storedFilename,
            FileSizeBytes = content.Length,
            MimeType = "application/pdf",
            UploadedBy = currentUser.Id,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.LibraryBooks.Add(book);
        await _db.SaveChangesAsync(ct);

        return new Dictionary<string, object?>
        {
            ["id"] = book.Id,
            ["title"] = book.Title,
            ["description"] = book.Description,
            ["subject"] = book.Subject,
            ["department_id"] = book.DepartmentId,
            ["file_name"] = book.FileName,
            ["file_size_bytes"] = book.FileSizeBytes,
            ["mime_type"] = book.MimeType,
            ["uploaded_by"] = book.UploadedBy,
            ["created_at"] = book.CreatedAt.ToString("O"),
            ["uploaded_by_name"] = currentUser.FullName
        };
    }

    public async Task<Dictionary<string, object?>> UpdateBookAsync(int bookId, LibraryUpdateRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var book = await _db.LibraryBooks.FirstOrDefaultAsync(b => b.Id == bookId, ct)
            ?? throw new NotFoundException("Library material not found.");

        if (currentUser.Role == "professor" && book.UploadedBy != currentUser.Id)
            throw new ForbiddenException("You can only edit materials you uploaded.");

        if (request.Title is not null) book.Title = request.Title.Trim();
        if (request.Description is not null) book.Description = request.Description.Trim();
        if (request.Subject is not null) book.Subject = request.Subject.Trim();
        book.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(ct);

        return new Dictionary<string, object?>
        {
            ["id"] = book.Id,
            ["title"] = book.Title,
            ["description"] = book.Description,
            ["subject"] = book.Subject,
            ["file_name"] = book.FileName,
            ["file_size_bytes"] = book.FileSizeBytes,
            ["uploaded_by"] = book.UploadedBy,
            ["created_at"] = book.CreatedAt.ToString("O"),
            ["updated_at"] = book.UpdatedAt.ToString("O")
        };
    }

    public async Task<Dictionary<string, object?>> DeleteBookAsync(int bookId, AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var book = await _db.LibraryBooks.FirstOrDefaultAsync(b => b.Id == bookId, ct)
            ?? throw new NotFoundException("Library material not found.");

        if (currentUser.Role == "professor" && book.UploadedBy != currentUser.Id)
            throw new ForbiddenException("You can only delete materials you uploaded.");

        var storedPath = book.StoredPath;
        _db.LibraryBooks.Remove(book);
        await _db.SaveChangesAsync(ct);

        var fullPath = ResolveSafeFilePath(storedPath);
        if (File.Exists(fullPath))
            File.Delete(fullPath);

        return new Dictionary<string, object?> { ["deleted"] = true, ["id"] = bookId };
    }

    public async Task<LibraryPdfFileResult> GetBookFileAsync(int bookId, CancellationToken ct = default)
    {
        var book = await _db.LibraryBooks.AsNoTracking().FirstOrDefaultAsync(b => b.Id == bookId, ct)
            ?? throw new NotFoundException("Library material not found.");

        var fullPath = ResolveSafeFilePath(book.StoredPath);
        if (!File.Exists(fullPath))
            throw new NotFoundException("Stored PDF file is missing on server.");

        return new LibraryPdfFileResult(fullPath, book.FileName, book.MimeType);
    }
}
