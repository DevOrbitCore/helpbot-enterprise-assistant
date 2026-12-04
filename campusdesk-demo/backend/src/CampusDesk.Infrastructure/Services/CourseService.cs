using System.Text.Json;
using CampusDesk.Infrastructure.Data;
using CampusDesk.Models.Dtos;
using CampusDesk.Models.Entities;
using CampusDesk.Models.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace CampusDesk.Infrastructure.Services;

public interface ICourseService
{
    Task<List<Dictionary<string, object?>>> ListCoursesAsync(AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> CreateCourseAsync(CourseCreateRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> GetCourseDetailAsync(int courseId, AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> UpdateCourseAsync(int courseId, CourseUpdateRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> DeleteCourseAsync(int courseId, AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> RegisterForCourseAsync(int courseId, AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> CreateActivityAsync(int courseId, ActivityCreateRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> SubmitActivityAsync(int activityId, ActivitySubmissionRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> GradeSubmissionAsync(int submissionId, SubmissionGradeRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default);
}

public sealed class CourseService : ICourseService
{
    private readonly CampusDeskDbContext _db;

    public CourseService(CampusDeskDbContext db) => _db = db;

    public async Task<List<Dictionary<string, object?>>> ListCoursesAsync(AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var role = currentUser.Role;
        var uid = currentUser.Id;

        if (role == "student")
        {
            var courses = await _db.Courses
                .AsNoTracking()
                .Include(c => c.Professor)
                .Include(c => c.Department)
                .Include(c => c.Registrations.Where(r => r.StudentId == uid))
                .Include(c => c.Activities.Where(a => a.IsPublished))
                .Where(c => c.Status == "Published" || c.Registrations.Any(r => r.StudentId == uid))
                .OrderBy(c => c.Code)
                .ToListAsync(ct);

            return courses.Select(c =>
            {
                var reg = c.Registrations.FirstOrDefault();
                var d = MapCourseBase(c);
                d["registration_id"] = reg?.Id;
                d["registration_status"] = reg?.Status;
                d["progress_percent"] = reg?.ProgressPercent ?? 0;
                d["activity_count"] = c.Activities.Count;
                d["is_registered"] = reg is not null;
                return d;
            }).ToList();
        }

        var query = _db.Courses
            .AsNoTracking()
            .Include(c => c.Professor)
            .Include(c => c.Department)
            .Include(c => c.Registrations)
            .Include(c => c.Activities)
            .AsQueryable();

        if (role == "professor")
            query = query.Where(c => c.ProfessorId == uid);

        var managed = await query.OrderByDescending(c => c.CreatedAt).ToListAsync(ct);
        return managed.Select(c =>
        {
            var d = MapCourseBase(c);
            d["enrolled_count"] = c.Registrations.Count;
            d["activity_count"] = c.Activities.Count;
            return d;
        }).ToList();
    }

    public async Task<Dictionary<string, object?>> CreateCourseAsync(CourseCreateRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await _db.Courses.AnyAsync(c => c.Code == code, ct))
            throw new ConflictException("Course code already exists.");

        var profId = currentUser.Role == "professor" ? currentUser.Id : (request.ProfessorId ?? currentUser.Id);
        var deptId = request.DepartmentId ?? currentUser.DepartmentId;
        var now = DateTimeOffset.UtcNow;

        var course = new Course
        {
            Code = code,
            Name = request.Name.Trim(),
            Description = request.Description.Trim(),
            DepartmentId = deptId,
            ProfessorId = profId,
            AcademicYear = request.AcademicYear.Trim(),
            Duration = request.Duration.Trim(),
            LearningMaterial = request.LearningMaterial.Trim(),
            Status = request.Status,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Courses.Add(course);
        await _db.SaveChangesAsync(ct);

        var created = await _db.Courses
            .AsNoTracking()
            .Include(c => c.Professor)
            .Include(c => c.Department)
            .FirstAsync(c => c.Id == course.Id, ct);
        return MapCourseBase(created);
    }

    public async Task<Dictionary<string, object?>> GetCourseDetailAsync(int courseId, AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var course = await _db.Courses
            .AsNoTracking()
            .Include(c => c.Professor)
            .Include(c => c.Department)
            .FirstOrDefaultAsync(c => c.Id == courseId, ct)
            ?? throw new NotFoundException("Course not found.");

        if (currentUser.Role == "professor" && course.ProfessorId != currentUser.Id)
            throw new ForbiddenException("You can only manage your assigned courses.");

        var result = MapCourseBase(course);

        if (currentUser.Role == "student")
        {
            var reg = await _db.CourseRegistrations
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.CourseId == courseId && r.StudentId == currentUser.Id, ct);

            result["is_registered"] = reg is not null;
            result["registration"] = reg is null ? null : MapRegistration(reg);

            var acts = await _db.CourseActivities
                .AsNoTracking()
                .Include(a => a.Submissions.Where(s => s.StudentId == currentUser.Id))
                .Where(a => a.CourseId == courseId && a.IsPublished)
                .OrderByDescending(a => a.CreatedAt)
                .ToListAsync(ct);

            result["activities"] = acts.Select(a =>
            {
                var ad = MapActivityBase(a);
                var sub = a.Submissions.FirstOrDefault();
                ad["my_submission"] = sub is null ? null : MapSubmission(sub);
                return ad;
            }).ToList();

            return result;
        }

        var enrolled = await _db.CourseRegistrations
            .AsNoTracking()
            .Include(r => r.Student).ThenInclude(u => u.StudentProfile)
            .Where(r => r.CourseId == courseId)
            .OrderBy(r => r.Student.FullName)
            .ToListAsync(ct);

        result["enrolled_students"] = enrolled.Select(r =>
        {
            var rd = MapRegistration(r);
            rd["student_name"] = r.Student.FullName;
            rd["student_email"] = r.Student.Email;
            rd["student_code"] = r.Student.StudentProfile?.StudentCode;
            return rd;
        }).ToList();

        var allActs = await _db.CourseActivities
            .AsNoTracking()
            .Include(a => a.Submissions)
                .ThenInclude(s => s.Student)
                    .ThenInclude(u => u.StudentProfile)
            .Where(a => a.CourseId == courseId)
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync(ct);

        result["activities"] = allActs.Select(a =>
        {
            var ad = MapActivityBase(a);
            ad["submissions"] = a.Submissions
                .OrderByDescending(s => s.SubmittedAt)
                .Select(s =>
                {
                    var sd = MapSubmission(s);
                    sd["student_name"] = s.Student.FullName;
                    sd["student_code"] = s.Student.StudentProfile?.StudentCode;
                    return sd;
                }).ToList();
            return ad;
        }).ToList();

        return result;
    }

    public async Task<Dictionary<string, object?>> UpdateCourseAsync(int courseId, CourseUpdateRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var course = await _db.Courses.Include(c => c.Professor).Include(c => c.Department)
            .FirstOrDefaultAsync(c => c.Id == courseId, ct)
            ?? throw new NotFoundException("Course not found.");

        if (currentUser.Role == "professor" && course.ProfessorId != currentUser.Id)
            throw new ForbiddenException("Cannot edit another professor's course.");

        if (request.Name is not null) course.Name = request.Name.Trim();
        if (request.Description is not null) course.Description = request.Description.Trim();
        if (request.DepartmentId.HasValue) course.DepartmentId = request.DepartmentId;
        if (currentUser.Role == "hod" && request.ProfessorId.HasValue) course.ProfessorId = request.ProfessorId.Value;
        if (request.AcademicYear is not null) course.AcademicYear = request.AcademicYear.Trim();
        if (request.Duration is not null) course.Duration = request.Duration.Trim();
        if (request.LearningMaterial is not null) course.LearningMaterial = request.LearningMaterial.Trim();
        if (request.Status is not null) course.Status = request.Status;
        course.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(ct);
        return MapCourseBase(course);
    }

    public async Task<Dictionary<string, object?>> DeleteCourseAsync(int courseId, AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == courseId, ct)
            ?? throw new NotFoundException("Course not found.");

        if (currentUser.Role == "professor" && course.ProfessorId != currentUser.Id)
            throw new ForbiddenException("Cannot delete another professor's course.");

        try
        {
            _db.Courses.Remove(course);
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw new ConflictException("Course has linked examination attempts that must be retained for audit purposes.");
        }

        return new Dictionary<string, object?> { ["deleted"] = true, ["id"] = courseId };
    }

    public async Task<Dictionary<string, object?>> RegisterForCourseAsync(int courseId, AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == courseId && c.Status == "Published", ct)
            ?? throw new NotFoundException("Published course not found.");

        if (await _db.CourseRegistrations.AnyAsync(r => r.CourseId == courseId && r.StudentId == currentUser.Id, ct))
            throw new ConflictException("You are already registered for this course.");

        var reg = new CourseRegistration
        {
            CourseId = course.Id,
            StudentId = currentUser.Id,
            Status = "Registered",
            ProgressPercent = 0,
            RegisteredAt = DateTimeOffset.UtcNow
        };
        _db.CourseRegistrations.Add(reg);
        await _db.SaveChangesAsync(ct);
        return MapRegistration(reg);
    }

    public async Task<Dictionary<string, object?>> CreateActivityAsync(int courseId, ActivityCreateRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var cleanQuestions = request.Questions.Select(q => q.Trim()).Where(q => !string.IsNullOrEmpty(q)).ToList();
        if (cleanQuestions.Count == 0)
            throw new BadRequestException("At least one question is required.");

        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == courseId, ct)
            ?? throw new NotFoundException("Course not found.");

        if (currentUser.Role == "professor" && course.ProfessorId != currentUser.Id)
            throw new ForbiddenException("Cannot add activity to another professor's course.");

        var now = DateTimeOffset.UtcNow;
        var act = new CourseActivity
        {
            CourseId = courseId,
            Title = request.Title.Trim(),
            Instructions = request.Instructions.Trim(),
            QuestionsJson = JsonSerializer.Serialize(cleanQuestions),
            MaxMarks = request.MaxMarks,
            Deadline = request.Deadline.Trim(),
            IsPublished = request.IsPublished,
            CreatedBy = currentUser.Id,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.CourseActivities.Add(act);
        await _db.SaveChangesAsync(ct);
        return MapActivityBase(act);
    }

    public async Task<Dictionary<string, object?>> SubmitActivityAsync(int activityId, ActivitySubmissionRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var act = await _db.CourseActivities.FirstOrDefaultAsync(a => a.Id == activityId && a.IsPublished, ct)
            ?? throw new NotFoundException("Published activity not found.");

        var reg = await _db.CourseRegistrations.FirstOrDefaultAsync(r => r.CourseId == act.CourseId && r.StudentId == currentUser.Id, ct)
            ?? throw new ForbiddenException("Register for the course before submitting activities.");

        var existing = await _db.ActivitySubmissions
            .FirstOrDefaultAsync(s => s.ActivityId == activityId && s.StudentId == currentUser.Id, ct);

        var now = DateTimeOffset.UtcNow;
        if (existing is not null)
        {
            existing.AnswersJson = JsonSerializer.Serialize(request.Answers);
            existing.Status = "Submitted";
            existing.SubmittedAt = now;
        }
        else
        {
            existing = new ActivitySubmission
            {
                ActivityId = activityId,
                StudentId = currentUser.Id,
                AnswersJson = JsonSerializer.Serialize(request.Answers),
                Status = "Submitted",
                SubmittedAt = now
            };
            _db.ActivitySubmissions.Add(existing);
        }

        await _db.SaveChangesAsync(ct);

        var progress = await RecalculateProgressAsync(reg, ct);
        var result = MapSubmission(existing);
        result["course_progress_percent"] = progress;
        return result;
    }

    public async Task<Dictionary<string, object?>> GradeSubmissionAsync(int submissionId, SubmissionGradeRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var sub = await _db.ActivitySubmissions
            .Include(s => s.Activity).ThenInclude(a => a.Course)
            .FirstOrDefaultAsync(s => s.Id == submissionId, ct)
            ?? throw new NotFoundException("Submission not found.");

        if (currentUser.Role == "professor" && sub.Activity.Course.ProfessorId != currentUser.Id)
            throw new ForbiddenException("Cannot grade submissions outside your courses.");

        if (request.MarksAwarded > sub.Activity.MaxMarks)
            throw new BadRequestException($"Marks cannot exceed maximum marks ({sub.Activity.MaxMarks}).");

        sub.MarksAwarded = request.MarksAwarded;
        sub.Feedback = request.Feedback.Trim();
        sub.Status = "Graded";
        sub.GradedAt = DateTimeOffset.UtcNow;
        sub.GradedBy = currentUser.Id;
        await _db.SaveChangesAsync(ct);

        return MapSubmission(sub);
    }

    private async Task<int> RecalculateProgressAsync(CourseRegistration reg, CancellationToken ct)
    {
        var totalPub = await _db.CourseActivities.CountAsync(a => a.CourseId == reg.CourseId && a.IsPublished, ct);
        var progress = 0;
        if (totalPub > 0)
        {
            var submitted = await _db.ActivitySubmissions
                .CountAsync(s => s.StudentId == reg.StudentId && s.Activity.CourseId == reg.CourseId && s.Activity.IsPublished, ct);
            progress = Math.Min(100, (int)Math.Round((double)submitted / totalPub * 100));
        }

        var newStatus = totalPub > 0 && progress >= 100 ? "Completed" : "Registered";
        reg.ProgressPercent = progress;
        reg.Status = newStatus;
        reg.CompletedAt = newStatus == "Completed" ? (reg.CompletedAt ?? DateTimeOffset.UtcNow) : null;
        await _db.SaveChangesAsync(ct);
        return progress;
    }

    private static Dictionary<string, object?> MapCourseBase(Course c) => new()
    {
        ["id"] = c.Id,
        ["code"] = c.Code,
        ["name"] = c.Name,
        ["description"] = c.Description,
        ["department_id"] = c.DepartmentId,
        ["department_name"] = c.Department?.Name,
        ["professor_id"] = c.ProfessorId,
        ["professor_name"] = c.Professor?.FullName,
        ["academic_year"] = c.AcademicYear,
        ["duration"] = c.Duration,
        ["learning_material"] = c.LearningMaterial,
        ["status"] = c.Status,
        ["created_at"] = c.CreatedAt.ToString("O"),
        ["updated_at"] = c.UpdatedAt.ToString("O")
    };

    private static Dictionary<string, object?> MapRegistration(CourseRegistration r) => new()
    {
        ["id"] = r.Id,
        ["course_id"] = r.CourseId,
        ["student_id"] = r.StudentId,
        ["status"] = r.Status,
        ["progress_percent"] = r.ProgressPercent,
        ["registered_at"] = r.RegisteredAt.ToString("O"),
        ["completed_at"] = r.CompletedAt?.ToString("O")
    };

    private static Dictionary<string, object?> MapActivityBase(CourseActivity a) => new()
    {
        ["id"] = a.Id,
        ["course_id"] = a.CourseId,
        ["title"] = a.Title,
        ["instructions"] = a.Instructions,
        ["questions"] = JsonSerializer.Deserialize<List<string>>(a.QuestionsJson) ?? new List<string>(),
        ["max_marks"] = a.MaxMarks,
        ["deadline"] = a.Deadline,
        ["is_published"] = a.IsPublished,
        ["created_by"] = a.CreatedBy,
        ["created_at"] = a.CreatedAt.ToString("O"),
        ["updated_at"] = a.UpdatedAt.ToString("O")
    };

    private static Dictionary<string, object?> MapSubmission(ActivitySubmission s) => new()
    {
        ["id"] = s.Id,
        ["activity_id"] = s.ActivityId,
        ["student_id"] = s.StudentId,
        ["answers"] = JsonSerializer.Deserialize<List<string>>(s.AnswersJson) ?? new List<string>(),
        ["status"] = s.Status,
        ["marks_awarded"] = s.MarksAwarded,
        ["feedback"] = s.Feedback,
        ["submitted_at"] = s.SubmittedAt.ToString("O"),
        ["graded_at"] = s.GradedAt?.ToString("O"),
        ["graded_by"] = s.GradedBy
    };
}
