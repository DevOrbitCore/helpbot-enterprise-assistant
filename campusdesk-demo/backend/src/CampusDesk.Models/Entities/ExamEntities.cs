namespace CampusDesk.Models.Entities;

public class Examination
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Instructions { get; set; } = string.Empty;
    public int DurationMinutes { get; set; } = 30;
    public DateTimeOffset StartAt { get; set; }
    public DateTimeOffset EndAt { get; set; }
    public bool IsPublished { get; set; }
    public bool ResultsPublished { get; set; }
    public int CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Course Course { get; set; } = null!;
    public User Creator { get; set; } = null!;
    public ICollection<ExamAssignment> Assignments { get; set; } = new List<ExamAssignment>();
    public ICollection<ExamQuestion> Questions { get; set; } = new List<ExamQuestion>();
    public ICollection<ExamAttempt> Attempts { get; set; } = new List<ExamAttempt>();
}

public class ExamAssignment
{
    public int Id { get; set; }
    public int ExamId { get; set; }
    public int StudentId { get; set; }

    public Examination Examination { get; set; } = null!;
    public User Student { get; set; } = null!;
}

public class ExamQuestion
{
    public int Id { get; set; }
    public int ExamId { get; set; }
    public int OrderIndex { get; set; }
    public string QuestionType { get; set; } = "mcq"; // mcq | true_false | short_answer
    public string Prompt { get; set; } = string.Empty;
    public string OptionsJson { get; set; } = "[]";
    public string CorrectAnswer { get; set; } = string.Empty;
    public decimal Marks { get; set; } = 1.0m;

    public Examination Examination { get; set; } = null!;
    public ICollection<ExamAnswer> Answers { get; set; } = new List<ExamAnswer>();
}

public class ExamAttempt
{
    public int Id { get; set; }
    public int ExamId { get; set; }
    public int StudentId { get; set; }
    public string Status { get; set; } = "InProgress"; // InProgress | Submitted | Evaluated
    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? SubmittedAt { get; set; }
    public decimal ObjectiveScore { get; set; }
    public decimal SubjectiveScore { get; set; }
    public decimal TotalScore { get; set; }
    public decimal MaxScore { get; set; }
    public int? EvaluatedBy { get; set; }
    public DateTimeOffset? EvaluatedAt { get; set; }

    public Examination Examination { get; set; } = null!;
    public User Student { get; set; } = null!;
    public User? Evaluator { get; set; }
    public ICollection<ExamAnswer> Answers { get; set; } = new List<ExamAnswer>();
}

public class ExamAnswer
{
    public int Id { get; set; }
    public int AttemptId { get; set; }
    public int QuestionId { get; set; }
    public string AnswerText { get; set; } = string.Empty;
    public bool? IsCorrect { get; set; }
    public decimal? MarksAwarded { get; set; } = 0m;
    public string Feedback { get; set; } = string.Empty;

    public ExamAttempt Attempt { get; set; } = null!;
    public ExamQuestion Question { get; set; } = null!;
}
