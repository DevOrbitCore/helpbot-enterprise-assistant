using CampusDesk.Infrastructure.Data;
using CampusDesk.Models.Dtos;
using CampusDesk.Models.Entities;
using CampusDesk.Models.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace CampusDesk.Infrastructure.Services;

public interface IProfileService
{
    Task<Dictionary<string, object?>> GetMyProfileAsync(AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> UpdateMyProfileAsync(AuthenticatedUserDto currentUser, ProfileUpdateRequest request, CancellationToken ct = default);
    Task<Dictionary<string, object?>> SubmitMyProfileAsync(AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<List<Dictionary<string, object?>>> ListProfilesForReviewAsync(string? profileType, string? statusFilter, CancellationToken ct = default);
    Task<Dictionary<string, object?>> ApproveProfileAsync(string profileType, int profileId, int actorId, string? reason, CancellationToken ct = default);
    Task<Dictionary<string, object?>> RejectProfileAsync(string profileType, int profileId, int actorId, string reason, CancellationToken ct = default);
    Task<Dictionary<string, object?>> ReopenProfileAsync(string profileType, int profileId, int actorId, string? reason, CancellationToken ct = default);
}

public sealed class ProfileService : IProfileService
{
    private readonly CampusDeskDbContext _db;

    public ProfileService(CampusDeskDbContext db) => _db = db;

    public async Task<Dictionary<string, object?>> GetMyProfileAsync(AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var role = currentUser.Role;
        var uid = currentUser.Id;

        if (role == "student")
        {
            var sp = await _db.StudentProfiles
                .Include(p => p.User).ThenInclude(u => u.Department)
                .FirstOrDefaultAsync(p => p.UserId == uid, ct);

            if (sp is null)
            {
                sp = new StudentProfile { UserId = uid, StudentCode = $"STU-{uid:D4}", Status = "Draft" };
                _db.StudentProfiles.Add(sp);
                await _db.SaveChangesAsync(ct);
                sp = await _db.StudentProfiles
                    .Include(p => p.User).ThenInclude(u => u.Department)
                    .FirstAsync(p => p.UserId == uid, ct);
            }

            var history = await GetHistoryAsync("student", sp.Id, ct);
            return MapStudentProfile(sp, history);
        }

        if (role == "professor")
        {
            var pp = await _db.ProfessorProfiles
                .Include(p => p.User).ThenInclude(u => u.Department)
                .FirstOrDefaultAsync(p => p.UserId == uid, ct);

            if (pp is null)
            {
                pp = new ProfessorProfile { UserId = uid, ProfessorCode = $"PROF-{uid:D4}", Status = "Draft" };
                _db.ProfessorProfiles.Add(pp);
                await _db.SaveChangesAsync(ct);
                pp = await _db.ProfessorProfiles
                    .Include(p => p.User).ThenInclude(u => u.Department)
                    .FirstAsync(p => p.UserId == uid, ct);
            }

            var courses = await _db.Courses
                .AsNoTracking()
                .Where(c => c.ProfessorId == uid)
                .OrderBy(c => c.Code)
                .Select(c => new Dictionary<string, object?>
                {
                    ["id"] = c.Id,
                    ["code"] = c.Code,
                    ["name"] = c.Name,
                    ["status"] = c.Status
                })
                .ToListAsync(ct);

            var history = await GetHistoryAsync("professor", pp.Id, ct);
            return MapProfessorProfile(pp, courses, history);
        }

        return new Dictionary<string, object?>
        {
            ["profile_type"] = "hod",
            ["user_id"] = uid,
            ["full_name"] = currentUser.FullName,
            ["username"] = currentUser.Username,
            ["email"] = currentUser.Email,
            ["role"] = "hod",
            ["department_name"] = currentUser.DepartmentName,
            ["status"] = "Approved",
            ["is_editable"] = false,
            ["history"] = Array.Empty<object>()
        };
    }

    public async Task<Dictionary<string, object?>> UpdateMyProfileAsync(
        AuthenticatedUserDto currentUser,
        ProfileUpdateRequest request,
        CancellationToken ct = default)
    {
        var uid = currentUser.Id;
        var now = DateTimeOffset.UtcNow;

        if (currentUser.Role == "student")
        {
            var sp = await _db.StudentProfiles.Include(p => p.User).FirstOrDefaultAsync(p => p.UserId == uid, ct);
            if (sp is null)
            {
                await GetMyProfileAsync(currentUser, ct);
                sp = await _db.StudentProfiles.Include(p => p.User).FirstAsync(p => p.UserId == uid, ct);
            }

            if (sp.Status != "Draft" && sp.Status != "Rejected")
                throw new ConflictException($"Profile is currently '{sp.Status}' and locked from editing.");

            if (request.FullName is not null)
            {
                sp.User.FullName = request.FullName.Trim();
                sp.User.UpdatedAt = now;
            }
            if (request.PhotoUrl is not null) sp.PhotoUrl = request.PhotoUrl;
            if (request.Phone is not null) sp.Phone = request.Phone;
            if (request.Address is not null) sp.Address = request.Address;
            if (request.Program is not null) sp.Program = request.Program;
            if (request.AcademicYear is not null) sp.AcademicYear = request.AcademicYear;
            if (request.GuardianContact is not null) sp.GuardianContact = request.GuardianContact;
            if (request.Bio is not null) sp.Bio = request.Bio;
            sp.UpdatedAt = now;

            await _db.SaveChangesAsync(ct);
            return await GetMyProfileAsync(currentUser, ct);
        }

        if (currentUser.Role == "professor")
        {
            var pp = await _db.ProfessorProfiles.Include(p => p.User).FirstOrDefaultAsync(p => p.UserId == uid, ct);
            if (pp is null)
            {
                await GetMyProfileAsync(currentUser, ct);
                pp = await _db.ProfessorProfiles.Include(p => p.User).FirstAsync(p => p.UserId == uid, ct);
            }

            if (pp.Status != "Draft" && pp.Status != "Rejected")
                throw new ConflictException($"Profile is currently '{pp.Status}' and locked from editing.");

            if (request.FullName is not null)
            {
                pp.User.FullName = request.FullName.Trim();
                pp.User.UpdatedAt = now;
            }
            if (request.PhotoUrl is not null) pp.PhotoUrl = request.PhotoUrl;
            if (request.Phone is not null) pp.Phone = request.Phone;
            if (request.OfficeLocation is not null) pp.OfficeLocation = request.OfficeLocation;
            if (request.Designation is not null) pp.Designation = request.Designation;
            if (request.Qualification is not null) pp.Qualification = request.Qualification;
            if (request.Specialization is not null) pp.Specialization = request.Specialization;
            if (request.Bio is not null) pp.Bio = request.Bio;
            pp.UpdatedAt = now;

            await _db.SaveChangesAsync(ct);
            return await GetMyProfileAsync(currentUser, ct);
        }

        throw new ForbiddenException("HOD profiles cannot be edited through this endpoint.");
    }

    public async Task<Dictionary<string, object?>> SubmitMyProfileAsync(AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var uid = currentUser.Id;
        var now = DateTimeOffset.UtcNow;

        if (currentUser.Role == "student")
        {
            var sp = await _db.StudentProfiles.FirstOrDefaultAsync(p => p.UserId == uid, ct)
                ?? throw new NotFoundException("Student profile not found.");
            if (sp.Status != "Draft" && sp.Status != "Rejected")
                throw new ConflictException($"Profile cannot be submitted from '{sp.Status}' status.");

            sp.Status = "Submitted";
            sp.RejectionReason = "";
            sp.SubmittedAt = now;
            sp.UpdatedAt = now;
            _db.ProfileApprovalHistories.Add(new ProfileApprovalHistory
            {
                ProfileType = "student",
                ProfileId = sp.Id,
                Action = "Submitted",
                ActorUserId = uid,
                Reason = "Submitted to HOD office for verification",
                CreatedAt = now
            });
            await _db.SaveChangesAsync(ct);
            return await GetMyProfileAsync(currentUser, ct);
        }

        if (currentUser.Role == "professor")
        {
            var pp = await _db.ProfessorProfiles.FirstOrDefaultAsync(p => p.UserId == uid, ct)
                ?? throw new NotFoundException("Professor profile not found.");
            if (pp.Status != "Draft" && pp.Status != "Rejected")
                throw new ConflictException($"Profile cannot be submitted from '{pp.Status}' status.");

            pp.Status = "Submitted";
            pp.RejectionReason = "";
            pp.SubmittedAt = now;
            pp.UpdatedAt = now;
            _db.ProfileApprovalHistories.Add(new ProfileApprovalHistory
            {
                ProfileType = "professor",
                ProfileId = pp.Id,
                Action = "Submitted",
                ActorUserId = uid,
                Reason = "Submitted to HOD office for verification",
                CreatedAt = now
            });
            await _db.SaveChangesAsync(ct);
            return await GetMyProfileAsync(currentUser, ct);
        }

        throw new ForbiddenException("Only student and professor profiles can be submitted.");
    }

    public async Task<List<Dictionary<string, object?>>> ListProfilesForReviewAsync(
        string? profileType,
        string? statusFilter,
        CancellationToken ct = default)
    {
        var results = new List<Dictionary<string, object?>>();

        if (string.IsNullOrWhiteSpace(profileType) || profileType == "student")
        {
            var q = _db.StudentProfiles
                .AsNoTracking()
                .Include(p => p.User).ThenInclude(u => u.Department)
                .AsQueryable();
            if (!string.IsNullOrWhiteSpace(statusFilter))
                q = q.Where(p => p.Status == statusFilter);

            var list = await q.ToListAsync(ct);
            results.AddRange(list
                .OrderBy(p => StatusPriority(p.Status))
                .ThenByDescending(p => p.UpdatedAt)
                .Select(p => MapStudentProfile(p, null)));
        }

        if (string.IsNullOrWhiteSpace(profileType) || profileType == "professor")
        {
            var q = _db.ProfessorProfiles
                .AsNoTracking()
                .Include(p => p.User).ThenInclude(u => u.Department)
                .AsQueryable();
            if (!string.IsNullOrWhiteSpace(statusFilter))
                q = q.Where(p => p.Status == statusFilter);

            var list = await q.ToListAsync(ct);
            results.AddRange(list
                .OrderBy(p => StatusPriority(p.Status))
                .ThenByDescending(p => p.UpdatedAt)
                .Select(p => MapProfessorProfile(p, null, null)));
        }

        return results;
    }

    public Task<Dictionary<string, object?>> ApproveProfileAsync(string profileType, int profileId, int actorId, string? reason, CancellationToken ct = default)
        => TransitionByHodAsync(profileType, profileId, "Approved", "Approved", actorId, string.IsNullOrWhiteSpace(reason) ? "Approved by HOD" : reason, ct);

    public Task<Dictionary<string, object?>> RejectProfileAsync(string profileType, int profileId, int actorId, string reason, CancellationToken ct = default)
        => TransitionByHodAsync(profileType, profileId, "Rejected", "Rejected", actorId, reason, ct);

    public Task<Dictionary<string, object?>> ReopenProfileAsync(string profileType, int profileId, int actorId, string? reason, CancellationToken ct = default)
        => TransitionByHodAsync(profileType, profileId, "Draft", "Reopened", actorId, string.IsNullOrWhiteSpace(reason) ? "Reopened by HOD for editing" : reason, ct);

    private async Task<Dictionary<string, object?>> TransitionByHodAsync(
        string profileType,
        int profileId,
        string newStatus,
        string action,
        int actorId,
        string reason,
        CancellationToken ct)
    {
        if (profileType != "student" && profileType != "professor")
            throw new BadRequestException("Invalid profile type.");

        if (action == "Rejected" && string.IsNullOrWhiteSpace(reason))
            throw new BadRequestException("A rejection reason is required when rejecting a profile.");

        var now = DateTimeOffset.UtcNow;

        if (profileType == "student")
        {
            var sp = await _db.StudentProfiles.Include(p => p.User).ThenInclude(u => u.Department)
                .FirstOrDefaultAsync(p => p.Id == profileId, ct)
                ?? throw new NotFoundException("Profile not found.");

            if ((action == "Approved" || action == "Rejected") && sp.Status != "Submitted")
                throw new ConflictException("Only Submitted profiles can be approved or rejected.");

            sp.Status = newStatus;
            sp.RejectionReason = action == "Rejected" ? reason.Trim() : "";
            sp.ReviewedAt = now;
            sp.ReviewedBy = actorId;
            sp.UpdatedAt = now;

            _db.ProfileApprovalHistories.Add(new ProfileApprovalHistory
            {
                ProfileType = "student",
                ProfileId = profileId,
                Action = action,
                ActorUserId = actorId,
                Reason = reason.Trim(),
                CreatedAt = now
            });
            await _db.SaveChangesAsync(ct);
            return MapStudentProfile(sp, null);
        }
        else
        {
            var pp = await _db.ProfessorProfiles.Include(p => p.User).ThenInclude(u => u.Department)
                .FirstOrDefaultAsync(p => p.Id == profileId, ct)
                ?? throw new NotFoundException("Profile not found.");

            if ((action == "Approved" || action == "Rejected") && pp.Status != "Submitted")
                throw new ConflictException("Only Submitted profiles can be approved or rejected.");

            pp.Status = newStatus;
            pp.RejectionReason = action == "Rejected" ? reason.Trim() : "";
            pp.ReviewedAt = now;
            pp.ReviewedBy = actorId;
            pp.UpdatedAt = now;

            _db.ProfileApprovalHistories.Add(new ProfileApprovalHistory
            {
                ProfileType = "professor",
                ProfileId = profileId,
                Action = action,
                ActorUserId = actorId,
                Reason = reason.Trim(),
                CreatedAt = now
            });
            await _db.SaveChangesAsync(ct);
            return MapProfessorProfile(pp, null, null);
        }
    }

    private async Task<List<Dictionary<string, object?>>> GetHistoryAsync(string profileType, int profileId, CancellationToken ct)
    {
        var items = await _db.ProfileApprovalHistories
            .AsNoTracking()
            .Include(h => h.Actor)
            .Where(h => h.ProfileType == profileType && h.ProfileId == profileId)
            .OrderByDescending(h => h.CreatedAt)
            .ToListAsync(ct);

        return items.Select(h => new Dictionary<string, object?>
        {
            ["id"] = h.Id,
            ["profile_type"] = h.ProfileType,
            ["profile_id"] = h.ProfileId,
            ["action"] = h.Action,
            ["actor_user_id"] = h.ActorUserId,
            ["actor_name"] = h.Actor?.FullName,
            ["reason"] = h.Reason,
            ["created_at"] = h.CreatedAt.ToString("O")
        }).ToList();
    }

    private static int StatusPriority(string status) => status switch
    {
        "Submitted" => 0,
        "Rejected" => 1,
        "Draft" => 2,
        _ => 3
    };

    private static Dictionary<string, object?> MapStudentProfile(StudentProfile sp, List<Dictionary<string, object?>>? history)
    {
        var dict = new Dictionary<string, object?>
        {
            ["id"] = sp.Id,
            ["user_id"] = sp.UserId,
            ["profile_type"] = "student",
            ["student_code"] = sp.StudentCode,
            ["username"] = sp.User.Username,
            ["email"] = sp.User.Email,
            ["full_name"] = sp.User.FullName,
            ["role"] = sp.User.Role,
            ["department_id"] = sp.User.DepartmentId,
            ["department_name"] = sp.User.Department?.Name,
            ["photo_url"] = sp.PhotoUrl,
            ["phone"] = sp.Phone,
            ["address"] = sp.Address,
            ["program"] = sp.Program,
            ["academic_year"] = sp.AcademicYear,
            ["guardian_contact"] = sp.GuardianContact,
            ["bio"] = sp.Bio,
            ["status"] = sp.Status,
            ["is_editable"] = sp.Status == "Draft" || sp.Status == "Rejected",
            ["rejection_reason"] = sp.RejectionReason,
            ["submitted_at"] = sp.SubmittedAt?.ToString("O"),
            ["reviewed_at"] = sp.ReviewedAt?.ToString("O"),
            ["reviewed_by"] = sp.ReviewedBy,
            ["created_at"] = sp.CreatedAt.ToString("O"),
            ["updated_at"] = sp.UpdatedAt.ToString("O")
        };
        if (history is not null) dict["history"] = history;
        return dict;
    }

    private static Dictionary<string, object?> MapProfessorProfile(
        ProfessorProfile pp,
        List<Dictionary<string, object?>>? assignedCourses,
        List<Dictionary<string, object?>>? history)
    {
        var dict = new Dictionary<string, object?>
        {
            ["id"] = pp.Id,
            ["user_id"] = pp.UserId,
            ["profile_type"] = "professor",
            ["professor_code"] = pp.ProfessorCode,
            ["username"] = pp.User.Username,
            ["email"] = pp.User.Email,
            ["full_name"] = pp.User.FullName,
            ["role"] = pp.User.Role,
            ["department_id"] = pp.User.DepartmentId,
            ["department_name"] = pp.User.Department?.Name,
            ["photo_url"] = pp.PhotoUrl,
            ["phone"] = pp.Phone,
            ["office_location"] = pp.OfficeLocation,
            ["designation"] = pp.Designation,
            ["qualification"] = pp.Qualification,
            ["specialization"] = pp.Specialization,
            ["bio"] = pp.Bio,
            ["status"] = pp.Status,
            ["is_editable"] = pp.Status == "Draft" || pp.Status == "Rejected",
            ["rejection_reason"] = pp.RejectionReason,
            ["submitted_at"] = pp.SubmittedAt?.ToString("O"),
            ["reviewed_at"] = pp.ReviewedAt?.ToString("O"),
            ["reviewed_by"] = pp.ReviewedBy,
            ["created_at"] = pp.CreatedAt.ToString("O"),
            ["updated_at"] = pp.UpdatedAt.ToString("O")
        };
        if (assignedCourses is not null) dict["assigned_courses"] = assignedCourses;
        if (history is not null) dict["history"] = history;
        return dict;
    }
}
