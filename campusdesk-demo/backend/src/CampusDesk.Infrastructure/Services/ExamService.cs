using System.Globalization;
using System.Text.Json;
using CampusDesk.Infrastructure.Data;
using CampusDesk.Models.Dtos;
using CampusDesk.Models.Entities;
using CampusDesk.Models.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace CampusDesk.Infrastructure.Services;

public interface IExamService
{
    Task<List<Dictionary<string, object?>>> ListExamsAsync(AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> CreateExamAsync(ExamCreateRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> GetExamDetailAsync(int examId, AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> UpdateExamAsync(int examId, ExamUpdateRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> DeleteExamAsync(int examId, AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> StartAttemptAsync(int examId, AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> SaveProgressAsync(int examId, SaveAnswersRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> SubmitAttemptAsync(int examId, SaveAnswersRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> EvaluateAttemptAsync(int attemptId, EvaluateAttemptRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> PublishResultsAsync(int examId, AuthenticatedUserDto currentUser, CancellationToken ct = default);
}

public sealed class ExamService : IExamService
{
    private readonly CampusDeskDbContext _db;

    public ExamService(CampusDeskDbContext db) => _db = db;

    private static DateTimeOffset ParseUtcTimestamp(string value, string fieldName)
    {
        if (DateTimeOffset.TryParse(value.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var dto))
            return dto;
        throw new BadRequestException($"Invalid date/time format for '{fieldName}'.");
    }

    public async Task<List<Dictionary<string, object?>>> ListExamsAsync(AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var role = currentUser.Role;
        var uid = currentUser.Id;

        if (role == "student")
        {
            var exams = await _db.ExamAssignments
                .AsNoTracking()
                .Where(ea => ea.StudentId == uid && ea.Examination.IsPublished)
                .Include(ea => ea.Examination).ThenInclude(e => e.Course)
                .Include(ea => ea.Examination).ThenInclude(e => e.Creator)
                .Include(ea => ea.Examination).ThenInclude(e => e.Questions)
                .Include(ea => ea.Examination).ThenInclude(e => e.Attempts.Where(a => a.StudentId == uid))
                .Select(ea => ea.Examination)
                .OrderByDescending(e => e.StartAt)
                .ToListAsync(ct);

            return exams.Select(e =>
            {
                var att = e.Attempts.FirstOrDefault();
                var d = MapExamBase(e);
                d["attempt_id"] = att?.Id;
                d["attempt_status"] = att?.Status;
                d["total_score"] = e.ResultsPublished ? att?.TotalScore : null;
                d["max_score"] = att?.MaxScore;
                d["submitted_at"] = att?.SubmittedAt?.ToString("O");
                d["question_count"] = e.Questions.Count;
                return d;
            }).ToList();
        }

        var query = _db.Examinations
            .AsNoTracking()
            .Include(e => e.Course)
            .Include(e => e.Creator)
            .Include(e => e.Questions)
            .Include(e => e.Assignments)
            .Include(e => e.Attempts)
            .AsQueryable();

        if (role == "professor")
            query = query.Where(e => e.CreatedBy == uid);

        var list = await query.OrderByDescending(e => e.CreatedAt).ToListAsync(ct);
        return list.Select(e =>
        {
            var d = MapExamBase(e);
            d["question_count"] = e.Questions.Count;
            d["assigned_count"] = e.Assignments.Count;
            d["attempt_count"] = e.Attempts.Count;
            return d;
        }).ToList();
    }

    public async Task<Dictionary<string, object?>> CreateExamAsync(ExamCreateRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == request.CourseId, ct)
            ?? throw new NotFoundException("Course not found.");

        if (currentUser.Role == "professor" && course.ProfessorId != currentUser.Id)
            throw new ForbiddenException("Cannot create an exam for another professor's course.");

        var now = DateTimeOffset.UtcNow;
        var exam = new Examination
        {
            CourseId = request.CourseId,
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Instructions = request.Instructions.Trim(),
            DurationMinutes = request.DurationMinutes,
            StartAt = ParseUtcTimestamp(request.StartAt, "start_at"),
            EndAt = ParseUtcTimestamp(request.EndAt, "end_at"),
            IsPublished = request.IsPublished,
            ResultsPublished = false,
            CreatedBy = currentUser.Id,
            CreatedAt = now,
            UpdatedAt = now
        };

        for (var i = 0; i < request.Questions.Count; i++)
        {
            var q = request.Questions[i];
            exam.Questions.Add(new ExamQuestion
            {
                OrderIndex = i,
                QuestionType = q.QuestionType,
                Prompt = q.Prompt.Trim(),
                OptionsJson = JsonSerializer.Serialize(q.Options),
                CorrectAnswer = q.CorrectAnswer.Trim(),
                Marks = q.Marks
            });
        }

        var targetStudents = request.AssignedStudentIds.Count > 0
            ? request.AssignedStudentIds.Distinct().ToList()
            : await _db.CourseRegistrations.Where(r => r.CourseId == request.CourseId).Select(r => r.StudentId).Distinct().ToListAsync(ct);

        foreach (var sid in targetStudents)
            exam.Assignments.Add(new ExamAssignment { StudentId = sid });

        _db.Examinations.Add(exam);
        await _db.SaveChangesAsync(ct);

        return MapExamBase(exam);
    }

    public async Task<Dictionary<string, object?>> GetExamDetailAsync(int examId, AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var exam = await _db.Examinations
            .AsNoTracking()
            .Include(e => e.Course)
            .Include(e => e.Creator)
            .Include(e => e.Questions)
            .Include(e => e.Assignments)
            .FirstOrDefaultAsync(e => e.Id == examId, ct)
            ?? throw new NotFoundException("Examination not found.");

        var result = MapExamBase(exam);

        if (currentUser.Role == "student")
        {
            var isAssigned = exam.Assignments.Any(a => a.StudentId == currentUser.Id);
            if (!isAssigned || !exam.IsPublished)
                throw new ForbiddenException("This examination is not available to you.");

            result["questions"] = exam.Questions.OrderBy(q => q.OrderIndex).Select(q => new Dictionary<string, object?>
            {
                ["id"] = q.Id,
                ["order_index"] = q.OrderIndex,
                ["question_type"] = q.QuestionType,
                ["prompt"] = q.Prompt,
                ["options"] = JsonSerializer.Deserialize<List<string>>(q.OptionsJson) ?? new List<string>(),
                ["marks"] = q.Marks
            }).ToList();

            var attempt = await _db.ExamAttempts
                .AsNoTracking()
                .Include(a => a.Answers)
                .FirstOrDefaultAsync(a => a.ExamId == examId && a.StudentId == currentUser.Id, ct);

            if (attempt is not null)
            {
                var attDict = MapAttempt(attempt);
                var ansList = attempt.Answers.Select(a =>
                {
                    var ad = MapAnswer(a);
                    if (!exam.ResultsPublished)
                    {
                        ad["is_correct"] = null;
                        ad["marks_awarded"] = null;
                        ad["feedback"] = "";
                    }
                    return ad;
                }).ToList();

                if (!exam.ResultsPublished)
                {
                    attDict["objective_score"] = null;
                    attDict["subjective_score"] = null;
                    attDict["total_score"] = null;
                }
                attDict["answers"] = ansList;
                result["my_attempt"] = attDict;
            }
            else
            {
                result["my_attempt"] = null;
            }

            return result;
        }

        if (currentUser.Role == "professor" && exam.CreatedBy != currentUser.Id)
            throw new ForbiddenException("You can only manage your own examinations.");

        result["questions"] = exam.Questions.OrderBy(q => q.OrderIndex).Select(q => new Dictionary<string, object?>
        {
            ["id"] = q.Id,
            ["exam_id"] = q.ExamId,
            ["order_index"] = q.OrderIndex,
            ["question_type"] = q.QuestionType,
            ["prompt"] = q.Prompt,
            ["options"] = JsonSerializer.Deserialize<List<string>>(q.OptionsJson) ?? new List<string>(),
            ["correct_answer"] = q.CorrectAnswer,
            ["marks"] = q.Marks
        }).ToList();

        result["assigned_student_ids"] = exam.Assignments.Select(a => a.StudentId).ToList();

        var attempts = await _db.ExamAttempts
            .AsNoTracking()
            .Include(a => a.Student).ThenInclude(s => s.StudentProfile)
            .Include(a => a.Answers)
            .Where(a => a.ExamId == examId)
            .OrderByDescending(a => a.StartedAt)
            .ToListAsync(ct);

        result["attempts"] = attempts.Select(a =>
        {
            var ad = MapAttempt(a);
            ad["student_name"] = a.Student.FullName;
            ad["student_code"] = a.Student.StudentProfile?.StudentCode;
            ad["answers"] = a.Answers.Select(MapAnswer).ToList();
            return ad;
        }).ToList();

        return result;
    }

    public async Task<Dictionary<string, object?>> UpdateExamAsync(int examId, ExamUpdateRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var exam = await _db.Examinations
            .Include(e => e.Assignments)
            .Include(e => e.Questions)
            .FirstOrDefaultAsync(e => e.Id == examId, ct)
            ?? throw new NotFoundException("Examination not found.");

        if (currentUser.Role == "professor" && exam.CreatedBy != currentUser.Id)
            throw new ForbiddenException("Cannot edit another professor's examination.");

        if (request.Title is not null) exam.Title = request.Title.Trim();
        if (request.Description is not null) exam.Description = request.Description.Trim();
        if (request.Instructions is not null) exam.Instructions = request.Instructions.Trim();
        if (request.DurationMinutes.HasValue) exam.DurationMinutes = request.DurationMinutes.Value;
        if (request.StartAt is not null) exam.StartAt = ParseUtcTimestamp(request.StartAt, "start_at");
        if (request.EndAt is not null) exam.EndAt = ParseUtcTimestamp(request.EndAt, "end_at");
        if (request.IsPublished.HasValue) exam.IsPublished = request.IsPublished.Value;
        exam.UpdatedAt = DateTimeOffset.UtcNow;

        if (request.AssignedStudentIds is not null)
        {
            _db.ExamAssignments.RemoveRange(exam.Assignments);
            foreach (var sid in request.AssignedStudentIds.Distinct())
                _db.ExamAssignments.Add(new ExamAssignment { ExamId = examId, StudentId = sid });
        }

        if (request.Questions is not null)
        {
            var hasAttempts = await _db.ExamAttempts.AnyAsync(a => a.ExamId == examId, ct);
            if (hasAttempts)
                throw new ConflictException("Cannot replace exam questions after students have already started attempts.");

            _db.ExamQuestions.RemoveRange(exam.Questions);
            for (var i = 0; i < request.Questions.Count; i++)
            {
                var q = request.Questions[i];
                _db.ExamQuestions.Add(new ExamQuestion
                {
                    ExamId = examId,
                    OrderIndex = i,
                    QuestionType = q.QuestionType,
                    Prompt = q.Prompt.Trim(),
                    OptionsJson = JsonSerializer.Serialize(q.Options),
                    CorrectAnswer = q.CorrectAnswer.Trim(),
                    Marks = q.Marks
                });
            }
        }

        await _db.SaveChangesAsync(ct);
        return MapExamBase(exam);
    }

    public async Task<Dictionary<string, object?>> DeleteExamAsync(int examId, AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var exam = await _db.Examinations.FirstOrDefaultAsync(e => e.Id == examId, ct)
            ?? throw new NotFoundException("Examination not found.");

        if (currentUser.Role == "professor" && exam.CreatedBy != currentUser.Id)
            throw new ForbiddenException("Cannot delete another professor's examination.");

        try
        {
            _db.Examinations.Remove(exam);
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw new ConflictException("Examination has student attempt records that must be retained for audit purposes.");
        }

        return new Dictionary<string, object?> { ["deleted"] = true, ["id"] = examId };
    }

    public async Task<Dictionary<string, object?>> StartAttemptAsync(int examId, AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var exam = await _db.Examinations.Include(e => e.Questions)
            .FirstOrDefaultAsync(e => e.Id == examId && e.IsPublished, ct)
            ?? throw new NotFoundException("Published examination not found.");

        var assigned = await _db.ExamAssignments.AnyAsync(a => a.ExamId == examId && a.StudentId == currentUser.Id, ct);
        if (!assigned)
            throw new ForbiddenException("You are not assigned to this examination.");

        var now = DateTimeOffset.UtcNow;
        if (now < exam.StartAt)
            throw new ForbiddenException("Examination has not opened yet.");
        if (now > exam.EndAt)
            throw new ForbiddenException("Examination availability window has closed.");

        var existing = await _db.ExamAttempts.FirstOrDefaultAsync(a => a.ExamId == examId && a.StudentId == currentUser.Id, ct);
        if (existing is not null)
        {
            if (existing.Status != "InProgress")
                throw new ConflictException("You have already submitted this examination.");
            return MapAttempt(existing);
        }

        var attempt = new ExamAttempt
        {
            ExamId = examId,
            StudentId = currentUser.Id,
            Status = "InProgress",
            StartedAt = now,
            MaxScore = exam.Questions.Sum(q => q.Marks)
        };
        _db.ExamAttempts.Add(attempt);
        await _db.SaveChangesAsync(ct);
        return MapAttempt(attempt);
    }

    public async Task<Dictionary<string, object?>> SaveProgressAsync(int examId, SaveAnswersRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var attempt = await _db.ExamAttempts
            .Include(a => a.Answers)
            .FirstOrDefaultAsync(a => a.ExamId == examId && a.StudentId == currentUser.Id, ct)
            ?? throw new NotFoundException("Start the examination before saving answers.");

        if (attempt.Status != "InProgress")
            throw new ConflictException("Submitted examinations cannot be modified.");

        var validQids = await _db.ExamQuestions.Where(q => q.ExamId == examId).Select(q => q.Id).ToHashSetAsync(ct);
        foreach (var (qidStr, answerText) in request.Answers)
        {
            if (!int.TryParse(qidStr, out var qid) || !validQids.Contains(qid))
                continue;

            var existingAns = attempt.Answers.FirstOrDefault(a => a.QuestionId == qid);
            if (existingAns is not null)
            {
                existingAns.AnswerText = answerText ?? "";
            }
            else
            {
                _db.ExamAnswers.Add(new ExamAnswer
                {
                    AttemptId = attempt.Id,
                    QuestionId = qid,
                    AnswerText = answerText ?? ""
                });
            }
        }

        await _db.SaveChangesAsync(ct);
        return new Dictionary<string, object?> { ["saved"] = true, ["attempt_id"] = attempt.Id };
    }

    public async Task<Dictionary<string, object?>> SubmitAttemptAsync(int examId, SaveAnswersRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var attempt = await _db.ExamAttempts
            .Include(a => a.Answers)
            .FirstOrDefaultAsync(a => a.ExamId == examId && a.StudentId == currentUser.Id, ct)
            ?? throw new NotFoundException("No active examination attempt found.");

        if (attempt.Status != "InProgress")
            throw new ConflictException("Examination attempt has already been submitted.");

        var questions = await _db.ExamQuestions.Where(q => q.ExamId == examId).ToListAsync(ct);
        decimal objScore = 0m;
        var hasShortAnswer = false;

        foreach (var q in questions)
        {
            var ansText = request.Answers.TryGetValue(q.Id.ToString(), out var raw) ? (raw ?? "").Trim() : "";
            bool? isCorrect;
            decimal marksAwarded;

            if (q.QuestionType == "mcq" || q.QuestionType == "true_false")
            {
                isCorrect = string.Equals(ansText, q.CorrectAnswer.Trim(), StringComparison.OrdinalIgnoreCase);
                marksAwarded = isCorrect.Value ? q.Marks : 0m;
                objScore += marksAwarded;
            }
            else
            {
                hasShortAnswer = true;
                isCorrect = null;
                marksAwarded = 0m;
            }

            var existingAns = attempt.Answers.FirstOrDefault(a => a.QuestionId == q.Id);
            if (existingAns is not null)
            {
                existingAns.AnswerText = ansText;
                existingAns.IsCorrect = isCorrect;
                existingAns.MarksAwarded = marksAwarded;
            }
            else
            {
                _db.ExamAnswers.Add(new ExamAnswer
                {
                    AttemptId = attempt.Id,
                    QuestionId = q.Id,
                    AnswerText = ansText,
                    IsCorrect = isCorrect,
                    MarksAwarded = marksAwarded
                });
            }
        }

        attempt.Status = hasShortAnswer ? "Submitted" : "Evaluated";
        attempt.SubmittedAt = DateTimeOffset.UtcNow;
        attempt.ObjectiveScore = Math.Round(objScore, 2);
        attempt.TotalScore = Math.Round(objScore, 2);

        await _db.SaveChangesAsync(ct);
        return new Dictionary<string, object?>
        {
            ["submitted"] = true,
            ["attempt_status"] = attempt.Status,
            ["attempt_id"] = attempt.Id
        };
    }

    public async Task<Dictionary<string, object?>> EvaluateAttemptAsync(int attemptId, EvaluateAttemptRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var attempt = await _db.ExamAttempts
            .Include(a => a.Examination).ThenInclude(e => e.Questions)
            .Include(a => a.Answers)
            .FirstOrDefaultAsync(a => a.Id == attemptId, ct)
            ?? throw new NotFoundException("Exam attempt not found.");

        if (currentUser.Role == "professor" && attempt.Examination.CreatedBy != currentUser.Id)
            throw new ForbiddenException("Cannot evaluate attempts for another professor's exam.");

        var qMap = attempt.Examination.Questions.ToDictionary(q => q.Id);

        foreach (var ev in request.Evaluations)
        {
            if (!qMap.TryGetValue(ev.QuestionId, out var q))
                continue;

            if (ev.MarksAwarded > q.Marks)
                throw new BadRequestException($"Awarded marks for question {ev.QuestionId} exceed max marks ({q.Marks}).");

            var ans = attempt.Answers.FirstOrDefault(a => a.QuestionId == ev.QuestionId);
            if (ans is not null)
            {
                ans.MarksAwarded = Math.Round(ev.MarksAwarded, 2);
                ans.Feedback = ev.Feedback.Trim();
            }
        }

        var subjScore = attempt.Answers
            .Where(a => qMap.TryGetValue(a.QuestionId, out var q) && q.QuestionType == "short_answer")
            .Sum(a => a.MarksAwarded ?? 0m);

        var objScore = attempt.Answers
            .Where(a => qMap.TryGetValue(a.QuestionId, out var q) && q.QuestionType != "short_answer")
            .Sum(a => a.MarksAwarded ?? 0m);

        attempt.ObjectiveScore = Math.Round(objScore, 2);
        attempt.SubjectiveScore = Math.Round(subjScore, 2);
        attempt.TotalScore = Math.Round(objScore + subjScore, 2);
        attempt.Status = "Evaluated";
        attempt.EvaluatedBy = currentUser.Id;
        attempt.EvaluatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(ct);
        return MapAttempt(attempt);
    }

    public async Task<Dictionary<string, object?>> PublishResultsAsync(int examId, AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var exam = await _db.Examinations.FirstOrDefaultAsync(e => e.Id == examId, ct)
            ?? throw new NotFoundException("Examination not found.");

        if (currentUser.Role == "professor" && exam.CreatedBy != currentUser.Id)
            throw new ForbiddenException("Cannot publish results for another professor's exam.");

        exam.ResultsPublished = true;
        exam.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);

        return new Dictionary<string, object?> { ["results_published"] = true, ["exam_id"] = examId };
    }

    private static Dictionary<string, object?> MapExamBase(Examination e) => new()
    {
        ["id"] = e.Id,
        ["course_id"] = e.CourseId,
        ["course_code"] = e.Course?.Code,
        ["course_name"] = e.Course?.Name,
        ["professor_name"] = e.Creator?.FullName,
        ["title"] = e.Title,
        ["description"] = e.Description,
        ["instructions"] = e.Instructions,
        ["duration_minutes"] = e.DurationMinutes,
        ["start_at"] = e.StartAt.ToString("O"),
        ["end_at"] = e.EndAt.ToString("O"),
        ["is_published"] = e.IsPublished,
        ["results_published"] = e.ResultsPublished,
        ["created_by"] = e.CreatedBy,
        ["created_at"] = e.CreatedAt.ToString("O"),
        ["updated_at"] = e.UpdatedAt.ToString("O")
    };

    private static Dictionary<string, object?> MapAttempt(ExamAttempt a) => new()
    {
        ["id"] = a.Id,
        ["exam_id"] = a.ExamId,
        ["student_id"] = a.StudentId,
        ["status"] = a.Status,
        ["started_at"] = a.StartedAt.ToString("O"),
        ["submitted_at"] = a.SubmittedAt?.ToString("O"),
        ["objective_score"] = a.ObjectiveScore,
        ["subjective_score"] = a.SubjectiveScore,
        ["total_score"] = a.TotalScore,
        ["max_score"] = a.MaxScore,
        ["evaluated_by"] = a.EvaluatedBy,
        ["evaluated_at"] = a.EvaluatedAt?.ToString("O")
    };

    private static Dictionary<string, object?> MapAnswer(ExamAnswer a) => new()
    {
        ["id"] = a.Id,
        ["attempt_id"] = a.AttemptId,
        ["question_id"] = a.QuestionId,
        ["answer_text"] = a.AnswerText,
        ["is_correct"] = a.IsCorrect,
        ["marks_awarded"] = a.MarksAwarded,
        ["feedback"] = a.Feedback
    };
}
