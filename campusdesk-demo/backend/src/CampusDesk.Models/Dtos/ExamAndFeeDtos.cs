using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace CampusDesk.Models.Dtos;

public sealed class FeeCreateRequest
{
    [Required]
    [JsonPropertyName("student_id")]
    public int StudentId { get; set; }

    [Required, MinLength(3), MaxLength(160)]
    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [MaxLength(1000)]
    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [Range(0.01, 10000000)]
    [JsonPropertyName("amount")]
    public decimal Amount { get; set; }

    [Required, MinLength(4), MaxLength(40)]
    [JsonPropertyName("due_date")]
    public string DueDate { get; set; } = string.Empty;
}

public sealed class FeeUpdateRequest
{
    [MinLength(3), MaxLength(160)]
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [MaxLength(1000)]
    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [Range(0.01, 10000000)]
    [JsonPropertyName("amount")]
    public decimal? Amount { get; set; }

    [MinLength(4), MaxLength(40)]
    [JsonPropertyName("due_date")]
    public string? DueDate { get; set; }
}

public sealed class SimulatedPaymentRequest
{
    [Range(0.01, 10000000)]
    [JsonPropertyName("amount")]
    public decimal Amount { get; set; }

    [RegularExpression("^(success|failure)$")]
    [JsonPropertyName("outcome")]
    public string Outcome { get; set; } = "success";
}

public sealed class ExamQuestionInput
{
    [Required, RegularExpression("^(mcq|true_false|short_answer)$")]
    [JsonPropertyName("question_type")]
    public string QuestionType { get; set; } = "mcq";

    [Required, MinLength(3), MaxLength(2000)]
    [JsonPropertyName("prompt")]
    public string Prompt { get; set; } = string.Empty;

    [JsonPropertyName("options")]
    public List<string> Options { get; set; } = new();

    [MaxLength(500)]
    [JsonPropertyName("correct_answer")]
    public string CorrectAnswer { get; set; } = string.Empty;

    [Range(0.01, 1000)]
    [JsonPropertyName("marks")]
    public decimal Marks { get; set; } = 1.0m;
}

public sealed class ExamCreateRequest
{
    [Required]
    [JsonPropertyName("course_id")]
    public int CourseId { get; set; }

    [Required, MinLength(3), MaxLength(160)]
    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [MaxLength(2000)]
    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [MaxLength(2000)]
    [JsonPropertyName("instructions")]
    public string Instructions { get; set; } = string.Empty;

    [Range(1, 300)]
    [JsonPropertyName("duration_minutes")]
    public int DurationMinutes { get; set; } = 30;

    [Required, MinLength(4), MaxLength(60)]
    [JsonPropertyName("start_at")]
    public string StartAt { get; set; } = string.Empty;

    [Required, MinLength(4), MaxLength(60)]
    [JsonPropertyName("end_at")]
    public string EndAt { get; set; } = string.Empty;

    [JsonPropertyName("is_published")]
    public bool IsPublished { get; set; }

    [JsonPropertyName("assigned_student_ids")]
    public List<int> AssignedStudentIds { get; set; } = new();

    [Required, MinLength(1)]
    [JsonPropertyName("questions")]
    public List<ExamQuestionInput> Questions { get; set; } = new();
}

public sealed class ExamUpdateRequest
{
    [MinLength(3), MaxLength(160)]
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [MaxLength(2000)]
    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [MaxLength(2000)]
    [JsonPropertyName("instructions")]
    public string? Instructions { get; set; }

    [Range(1, 300)]
    [JsonPropertyName("duration_minutes")]
    public int? DurationMinutes { get; set; }

    [JsonPropertyName("start_at")]
    public string? StartAt { get; set; }

    [JsonPropertyName("end_at")]
    public string? EndAt { get; set; }

    [JsonPropertyName("is_published")]
    public bool? IsPublished { get; set; }

    [JsonPropertyName("assigned_student_ids")]
    public List<int>? AssignedStudentIds { get; set; }

    [JsonPropertyName("questions")]
    public List<ExamQuestionInput>? Questions { get; set; }
}

public sealed class SaveAnswersRequest
{
    [JsonPropertyName("answers")]
    public Dictionary<string, string> Answers { get; set; } = new();
}

public sealed class EvaluateAnswerItem
{
    [Required]
    [JsonPropertyName("question_id")]
    public int QuestionId { get; set; }

    [Range(0, 1000)]
    [JsonPropertyName("marks_awarded")]
    public decimal MarksAwarded { get; set; }

    [MaxLength(500)]
    [JsonPropertyName("feedback")]
    public string Feedback { get; set; } = string.Empty;
}

public sealed class EvaluateAttemptRequest
{
    [Required]
    [JsonPropertyName("evaluations")]
    public List<EvaluateAnswerItem> Evaluations { get; set; } = new();
}
