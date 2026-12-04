using CampusDesk.Infrastructure.Data;
using CampusDesk.Infrastructure.Security;
using CampusDesk.Models.Dtos;
using CampusDesk.Models.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace CampusDesk.Infrastructure.Services;

public interface IAuthService
{
    Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task LogoutAsync(string rawToken, CancellationToken ct = default);
    Task<List<DepartmentDto>> ListDepartmentsAsync(CancellationToken ct = default);
    Task<List<NotificationDto>> GetNotificationsAsync(AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> GetDashboardSummaryAsync(AuthenticatedUserDto currentUser, CancellationToken ct = default);
}

public sealed class AuthService : IAuthService
{
    private readonly CampusDeskDbContext _db;
    private readonly IPasswordHasherService _passwordHasher;
    private readonly ISessionTokenService _sessionTokens;

    public AuthService(
        CampusDeskDbContext db,
        IPasswordHasherService passwordHasher,
        ISessionTokenService sessionTokens)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _sessionTokens = sessionTokens;
    }

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var ident = request.Identifier.Trim().ToLowerInvariant();
        var user = await _db.Users
            .Include(u => u.Department)
            .FirstOrDefaultAsync(u => u.Username.ToLower() == ident || u.Email.ToLower() == ident, ct);

        if (user is null || !_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
            throw new UnauthorizedException("Invalid username/email or password.");

        if (!user.IsActive)
            throw new ForbiddenException("This account has been deactivated. Contact the HOD office.");

        var token = await _sessionTokens.CreateSessionAsync(user.Id, ct);

        return new LoginResponse
        {
            AccessToken = token,
            TokenType = "bearer",
            User = new AuthenticatedUserDto
            {
                Id = user.Id,
                Username = user.Username,
                Email = user.Email,
                Role = user.Role,
                FullName = user.FullName,
                DepartmentId = user.DepartmentId,
                DepartmentName = user.Department?.Name,
                DepartmentCode = user.Department?.Code,
                IsActive = user.IsActive
            }
        };
    }

    public Task LogoutAsync(string rawToken, CancellationToken ct = default)
        => _sessionTokens.RevokeSessionAsync(rawToken, ct);

    public async Task<List<DepartmentDto>> ListDepartmentsAsync(CancellationToken ct = default)
    {
        return await _db.Departments
            .AsNoTracking()
            .OrderBy(d => d.Name)
            .Select(d => new DepartmentDto
            {
                Id = d.Id,
                Code = d.Code,
                Name = d.Name
            })
            .ToListAsync(ct);
    }

    public async Task<List<NotificationDto>> GetNotificationsAsync(AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var items = new List<NotificationDto>();
        var role = currentUser.Role;
        var uid = currentUser.Id;

        if (role == "hod")
        {
            var pendingStu = await _db.StudentProfiles.CountAsync(p => p.Status == "Submitted", ct);
            var pendingProf = await _db.ProfessorProfiles.CountAsync(p => p.Status == "Submitted", ct);
            if (pendingStu + pendingProf > 0)
            {
                items.Add(new NotificationDto
                {
                    Id = "pending-profiles",
                    Severity = "warning",
                    Title = $"{pendingStu + pendingProf} profile approval(s) awaiting review",
                    Detail = $"{pendingStu} student, {pendingProf} professor profile(s) submitted.",
                    Route = "/approvals"
                });
            }

            var unpaid = await _db.FeeAssignments.CountAsync(f => f.Status != "Paid", ct);
            if (unpaid > 0)
            {
                items.Add(new NotificationDto
                {
                    Id = "outstanding-fees",
                    Severity = "info",
                    Title = $"{unpaid} active fee assignment(s) pending settlement",
                    Detail = "Review fee collection status in Fee Management.",
                    Route = "/fees"
                });
            }
        }
        else if (role == "professor")
        {
            var profProfile = await _db.ProfessorProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == uid, ct);
            if (profProfile is not null && profProfile.Status == "Rejected")
            {
                items.Add(new NotificationDto
                {
                    Id = "profile-rejected",
                    Severity = "danger",
                    Title = "Your profile was returned for revision",
                    Detail = string.IsNullOrWhiteSpace(profProfile.RejectionReason) ? "Review feedback and resubmit." : profProfile.RejectionReason,
                    Route = "/profile"
                });
            }

            var ungraded = await _db.ActivitySubmissions
                .CountAsync(s => s.Status == "Submitted" && s.Activity.Course.ProfessorId == uid, ct);
            if (ungraded > 0)
            {
                items.Add(new NotificationDto
                {
                    Id = "ungraded-activities",
                    Severity = "warning",
                    Title = $"{ungraded} student activity submission(s) awaiting grading",
                    Detail = "Open Courses to review and provide marks.",
                    Route = "/courses"
                });
            }

            var unscoredExams = await _db.ExamAttempts
                .CountAsync(a => a.Status == "Submitted" && a.Examination.CreatedBy == uid, ct);
            if (unscoredExams > 0)
            {
                items.Add(new NotificationDto
                {
                    Id = "unscored-exams",
                    Severity = "info",
                    Title = $"{unscoredExams} submitted exam attempt(s) ready for evaluation",
                    Detail = "Review short answers and publish results.",
                    Route = "/exams"
                });
            }
        }
        else if (role == "student")
        {
            var stuProfile = await _db.StudentProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == uid, ct);
            if (stuProfile is not null && stuProfile.Status == "Rejected")
            {
                items.Add(new NotificationDto
                {
                    Id = "student-profile-rejected",
                    Severity = "danger",
                    Title = "Profile returned by HOD office",
                    Detail = string.IsNullOrWhiteSpace(stuProfile.RejectionReason) ? "Update your profile and resubmit." : stuProfile.RejectionReason,
                    Route = "/profile"
                });
            }

            var pendingFees = await _db.FeeAssignments
                .AsNoTracking()
                .Where(f => f.StudentId == uid && f.Status != "Paid")
                .ToListAsync(ct);
            if (pendingFees.Count > 0)
            {
                var bal = pendingFees.Sum(f => f.Amount - f.PaidAmount);
                items.Add(new NotificationDto
                {
                    Id = "student-pending-fees",
                    Severity = "warning",
                    Title = $"{pendingFees.Count} pending fee item(s) (${bal:F2} due)",
                    Detail = "Proceed to Fee Information to pay via the demo gateway.",
                    Route = "/fees"
                });
            }

            var assignedExamIds = await _db.ExamAssignments
                .Where(ea => ea.StudentId == uid && ea.Examination.IsPublished)
                .Select(ea => ea.ExamId)
                .ToListAsync(ct);

            var completedExamIds = await _db.ExamAttempts
                .Where(a => a.StudentId == uid && a.Status != "InProgress")
                .Select(a => a.ExamId)
                .ToListAsync(ct);

            var openExams = assignedExamIds.Count(id => !completedExamIds.Contains(id));
            if (openExams > 0)
            {
                items.Add(new NotificationDto
                {
                    Id = "student-open-exams",
                    Severity = "info",
                    Title = $"{openExams} assigned online examination(s) available",
                    Detail = "Visit Online Exams to view instructions and start.",
                    Route = "/exams"
                });
            }
        }

        return items;
    }

    public async Task<Dictionary<string, object?>> GetDashboardSummaryAsync(AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var role = currentUser.Role;
        var uid = currentUser.Id;

        if (role == "hod")
        {
            var totalStudents = await _db.Users.CountAsync(u => u.Role == "student", ct);
            var totalProfessors = await _db.Users.CountAsync(u => u.Role == "professor", ct);
            var totalCourses = await _db.Courses.CountAsync(ct);
            var pendingApprovals = await _db.StudentProfiles.CountAsync(p => p.Status == "Submitted", ct)
                + await _db.ProfessorProfiles.CountAsync(p => p.Status == "Submitted", ct);
            var totalRegistrations = await _db.CourseRegistrations.CountAsync(ct);
            var examAttempts = await _db.ExamAttempts.CountAsync(ct);
            var activeExams = await _db.Examinations.CountAsync(e => e.IsPublished, ct);
            var totalAssigned = await _db.FeeAssignments.SumAsync(f => (decimal?)f.Amount, ct) ?? 0m;
            var totalCollected = await _db.FeeAssignments.SumAsync(f => (decimal?)f.PaidAmount, ct) ?? 0m;

            return new Dictionary<string, object?>
            {
                ["role"] = "hod",
                ["metrics"] = new Dictionary<string, object?>
                {
                    ["total_students"] = totalStudents,
                    ["total_professors"] = totalProfessors,
                    ["total_courses"] = totalCourses,
                    ["pending_profile_approvals"] = pendingApprovals,
                    ["course_registrations"] = totalRegistrations,
                    ["published_exams"] = activeExams,
                    ["exam_attempts"] = examAttempts,
                    ["total_fees_assigned"] = Math.Round(totalAssigned, 2),
                    ["total_fees_collected"] = Math.Round(totalCollected, 2),
                    ["outstanding_fees"] = Math.Round(totalAssigned - totalCollected, 2)
                }
            };
        }

        if (role == "professor")
        {
            var myCourses = await _db.Courses.CountAsync(c => c.ProfessorId == uid, ct);
            var myStudents = await _db.CourseRegistrations
                .Where(cr => cr.Course.ProfessorId == uid)
                .Select(cr => cr.StudentId)
                .Distinct()
                .CountAsync(ct);
            var pendingGrading = await _db.ActivitySubmissions
                .CountAsync(s => s.Status == "Submitted" && s.Activity.Course.ProfessorId == uid, ct);
            var myExams = await _db.Examinations.CountAsync(e => e.CreatedBy == uid, ct);
            var profStatus = await _db.ProfessorProfiles
                .Where(p => p.UserId == uid)
                .Select(p => p.Status)
                .FirstOrDefaultAsync(ct) ?? "Draft";

            return new Dictionary<string, object?>
            {
                ["role"] = "professor",
                ["profile_status"] = profStatus,
                ["metrics"] = new Dictionary<string, object?>
                {
                    ["assigned_courses"] = myCourses,
                    ["enrolled_students"] = myStudents,
                    ["pending_activity_reviews"] = pendingGrading,
                    ["managed_exams"] = myExams
                }
            };
        }

        var stuStatus = await _db.StudentProfiles
            .Where(p => p.UserId == uid)
            .Select(p => p.Status)
            .FirstOrDefaultAsync(ct) ?? "Draft";
        var registeredCourses = await _db.CourseRegistrations.CountAsync(cr => cr.StudentId == uid, ct);
        var completedActivities = await _db.ActivitySubmissions.CountAsync(s => s.StudentId == uid, ct);
        var assignedExams = await _db.ExamAssignments.CountAsync(ea => ea.StudentId == uid && ea.Examination.IsPublished, ct);
        var stuAssigned = await _db.FeeAssignments.Where(f => f.StudentId == uid).SumAsync(f => (decimal?)f.Amount, ct) ?? 0m;
        var stuPaid = await _db.FeeAssignments.Where(f => f.StudentId == uid).SumAsync(f => (decimal?)f.PaidAmount, ct) ?? 0m;

        return new Dictionary<string, object?>
        {
            ["role"] = "student",
            ["profile_status"] = stuStatus,
            ["metrics"] = new Dictionary<string, object?>
            {
                ["registered_courses"] = registeredCourses,
                ["completed_activities"] = completedActivities,
                ["assigned_exams"] = assignedExams,
                ["outstanding_balance"] = Math.Round(stuAssigned - stuPaid, 2)
            }
        };
    }
}
