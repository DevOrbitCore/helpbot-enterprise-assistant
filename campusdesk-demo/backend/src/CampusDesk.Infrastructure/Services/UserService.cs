using CampusDesk.Infrastructure.Data;
using CampusDesk.Infrastructure.Security;
using CampusDesk.Models.Dtos;
using CampusDesk.Models.Entities;
using CampusDesk.Models.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace CampusDesk.Infrastructure.Services;

public interface IUserService
{
    Task<List<Dictionary<string, object?>>> ListUsersAsync(AuthenticatedUserDto currentUser, string? role, string? search, CancellationToken ct = default);
    Task<Dictionary<string, object?>> GetUserAsync(int userId, CancellationToken ct = default);
    Task<Dictionary<string, object?>> CreateUserAsync(UserCreateRequest request, CancellationToken ct = default);
    Task<Dictionary<string, object?>> UpdateUserAsync(int userId, UserUpdateRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> ResetPasswordAsync(int userId, PasswordResetRequest request, CancellationToken ct = default);
    Task<Dictionary<string, object?>> DeleteUserAsync(int userId, AuthenticatedUserDto currentUser, CancellationToken ct = default);
}

public sealed class UserService : IUserService
{
    private readonly CampusDeskDbContext _db;
    private readonly IPasswordHasherService _passwordHasher;

    public UserService(CampusDeskDbContext db, IPasswordHasherService passwordHasher)
    {
        _db = db;
        _passwordHasher = passwordHasher;
    }

    public async Task<List<Dictionary<string, object?>>> ListUsersAsync(
        AuthenticatedUserDto currentUser,
        string? role,
        string? search,
        CancellationToken ct = default)
    {
        if (currentUser.Role == "student")
            throw new ForbiddenException("Students cannot list user accounts.");

        if (currentUser.Role == "professor" && role != "student")
            role = "student";

        var query = _db.Users
            .AsNoTracking()
            .Include(u => u.Department)
            .Include(u => u.StudentProfile)
            .Include(u => u.ProfessorProfile)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(role))
            query = query.Where(u => u.Role == role);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLowerInvariant();
            query = query.Where(u =>
                u.FullName.ToLower().Contains(q) ||
                u.Username.ToLower().Contains(q) ||
                u.Email.ToLower().Contains(q));
        }

        var users = await query
            .OrderBy(u => u.Role)
            .ThenBy(u => u.FullName)
            .ToListAsync(ct);

        return users.Select(u => new Dictionary<string, object?>
        {
            ["id"] = u.Id,
            ["username"] = u.Username,
            ["email"] = u.Email,
            ["role"] = u.Role,
            ["full_name"] = u.FullName,
            ["department_id"] = u.DepartmentId,
            ["is_active"] = u.IsActive,
            ["created_at"] = u.CreatedAt.ToString("O"),
            ["updated_at"] = u.UpdatedAt.ToString("O"),
            ["department_name"] = u.Department?.Name,
            ["department_code"] = u.Department?.Code,
            ["member_code"] = u.StudentProfile?.StudentCode ?? u.ProfessorProfile?.ProfessorCode ?? "",
            ["profile_status"] = u.StudentProfile?.Status ?? u.ProfessorProfile?.Status ?? "N/A"
        }).ToList();
    }

    public async Task<Dictionary<string, object?>> GetUserAsync(int userId, CancellationToken ct = default)
    {
        var u = await _db.Users
            .AsNoTracking()
            .Include(x => x.Department)
            .FirstOrDefaultAsync(x => x.Id == userId, ct)
            ?? throw new NotFoundException("User not found.");

        return new Dictionary<string, object?>
        {
            ["id"] = u.Id,
            ["username"] = u.Username,
            ["email"] = u.Email,
            ["role"] = u.Role,
            ["full_name"] = u.FullName,
            ["department_id"] = u.DepartmentId,
            ["is_active"] = u.IsActive,
            ["created_at"] = u.CreatedAt.ToString("O"),
            ["updated_at"] = u.UpdatedAt.ToString("O"),
            ["department_name"] = u.Department?.Name
        };
    }

    public async Task<Dictionary<string, object?>> CreateUserAsync(UserCreateRequest request, CancellationToken ct = default)
    {
        var username = request.Username.Trim().ToLowerInvariant();
        var email = request.Email.Trim().ToLowerInvariant();

        var exists = await _db.Users.AnyAsync(u => u.Username.ToLower() == username || u.Email.ToLower() == email, ct);
        if (exists)
            throw new ConflictException("A user with that username or email already exists.");

        var now = DateTimeOffset.UtcNow;
        var user = new User
        {
            Username = username,
            Email = email,
            PasswordHash = _passwordHasher.HashPassword(request.Password),
            Role = request.Role,
            FullName = request.FullName.Trim(),
            DepartmentId = request.DepartmentId,
            IsActive = request.IsActive,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync(ct);

        if (user.Role == "student")
        {
            _db.StudentProfiles.Add(new StudentProfile
            {
                UserId = user.Id,
                StudentCode = $"STU-{user.Id:D4}",
                Program = request.Program.Trim(),
                AcademicYear = request.AcademicYear.Trim(),
                Status = "Draft",
                CreatedAt = now,
                UpdatedAt = now
            });
            await _db.SaveChangesAsync(ct);
        }
        else if (user.Role == "professor")
        {
            _db.ProfessorProfiles.Add(new ProfessorProfile
            {
                UserId = user.Id,
                ProfessorCode = $"PROF-{user.Id:D4}",
                Designation = request.Designation.Trim(),
                Status = "Draft",
                CreatedAt = now,
                UpdatedAt = now
            });
            await _db.SaveChangesAsync(ct);
        }

        return await GetUserAsync(user.Id, ct);
    }

    public async Task<Dictionary<string, object?>> UpdateUserAsync(
        int userId,
        UserUpdateRequest request,
        AuthenticatedUserDto currentUser,
        CancellationToken ct = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundException("User not found.");

        if (userId == currentUser.Id && request.IsActive == false)
            throw new BadRequestException("You cannot deactivate your own HOD account.");

        if (request.Email is not null)
        {
            var nextEmail = request.Email.Trim().ToLowerInvariant();
            if (await _db.Users.AnyAsync(u => u.Id != userId && u.Email.ToLower() == nextEmail, ct))
                throw new ConflictException("Email is already in use.");
            user.Email = nextEmail;
        }

        if (request.FullName is not null) user.FullName = request.FullName.Trim();
        if (request.Role is not null) user.Role = request.Role;
        if (request.DepartmentId.HasValue) user.DepartmentId = request.DepartmentId;
        if (request.IsActive.HasValue) user.IsActive = request.IsActive.Value;
        user.UpdatedAt = DateTimeOffset.UtcNow;

        if (!user.IsActive)
        {
            var activeSessions = await _db.UserSessions
                .Where(s => s.UserId == userId && s.RevokedAt == null)
                .ToListAsync(ct);
            var now = DateTimeOffset.UtcNow;
            foreach (var s in activeSessions) s.RevokedAt = now;
        }

        await _db.SaveChangesAsync(ct);
        return await GetUserAsync(userId, ct);
    }

    public async Task<Dictionary<string, object?>> ResetPasswordAsync(int userId, PasswordResetRequest request, CancellationToken ct = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundException("User not found.");

        user.PasswordHash = _passwordHasher.HashPassword(request.NewPassword);
        user.UpdatedAt = DateTimeOffset.UtcNow;

        var activeSessions = await _db.UserSessions
            .Where(s => s.UserId == userId && s.RevokedAt == null)
            .ToListAsync(ct);
        var now = DateTimeOffset.UtcNow;
        foreach (var s in activeSessions) s.RevokedAt = now;

        await _db.SaveChangesAsync(ct);
        return new Dictionary<string, object?> { ["reset"] = true, ["user_id"] = userId };
    }

    public async Task<Dictionary<string, object?>> DeleteUserAsync(int userId, AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        if (userId == currentUser.Id)
            throw new BadRequestException("You cannot delete your own HOD account.");

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundException("User not found.");

        try
        {
            _db.Users.Remove(user);
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw new ConflictException(
                "This user has historical academic, payment, or examination records that must be retained for audit purposes. Deactivate the account instead.");
        }

        return new Dictionary<string, object?> { ["deleted"] = true, ["id"] = userId };
    }
}
