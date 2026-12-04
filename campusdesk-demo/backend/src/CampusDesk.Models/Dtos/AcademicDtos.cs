using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace CampusDesk.Models.Dtos;

public sealed class CourseCreateRequest
{
    [Required, MinLength(2), MaxLength(32)]
    [JsonPropertyName("code")]
    public string Code { get; set; } = string.Empty;

    [Required, MinLength(3), MaxLength(160)]
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [MaxLength(2000)]
    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("department_id")]
    public int? DepartmentId { get; set; }

    [JsonPropertyName("professor_id")]
    public int? ProfessorId { get; set; }

    [MaxLength(40)]
    [JsonPropertyName("academic_year")]
    public string AcademicYear { get; set; } = "2026-2027";

    [MaxLength(60)]
    [JsonPropertyName("duration")]
    public string Duration { get; set; } = "16 Weeks";

    [MaxLength(4000)]
    [JsonPropertyName("learning_material")]
    public string LearningMaterial { get; set; } = string.Empty;

    [RegularExpression("^(Draft|Published|Archived)$")]
    [JsonPropertyName("status")]
    public string Status { get; set; } = "Published";
}

public sealed class CourseUpdateRequest
{
    [MinLength(3), MaxLength(160)]
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [MaxLength(2000)]
    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("department_id")]
    public int? DepartmentId { get; set; }

    [JsonPropertyName("professor_id")]
    public int? ProfessorId { get; set; }

    [MaxLength(40)]
    [JsonPropertyName("academic_year")]
    public string? AcademicYear { get; set; }

    [MaxLength(60)]
    [JsonPropertyName("duration")]
    public string? Duration { get; set; }

    [MaxLength(4000)]
    [JsonPropertyName("learning_material")]
    public string? LearningMaterial { get; set; }

    [RegularExpression("^(Draft|Published|Archived)$")]
    [JsonPropertyName("status")]
    public string? Status { get; set; }
}

public sealed class ActivityCreateRequest
{
    [Required, MinLength(3), MaxLength(160)]
    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [MaxLength(2000)]
    [JsonPropertyName("instructions")]
    public string Instructions { get; set; } = string.Empty;

    [Required, MinLength(1)]
    [JsonPropertyName("questions")]
    public List<string> Questions { get; set; } = new();

    [Range(0.01, 10000)]
    [JsonPropertyName("max_marks")]
    public decimal MaxMarks { get; set; } = 10.0m;

    [MaxLength(60)]
    [JsonPropertyName("deadline")]
    public string Deadline { get; set; } = string.Empty;

    [JsonPropertyName("is_published")]
    public bool IsPublished { get; set; } = true;
}

public sealed class ActivitySubmissionRequest
{
    [Required, MinLength(1)]
    [JsonPropertyName("answers")]
    public List<string> Answers { get; set; } = new();
}

public sealed class SubmissionGradeRequest
{
    [Range(0, 10000)]
    [JsonPropertyName("marks_awarded")]
    public decimal MarksAwarded { get; set; }

    [MaxLength(1000)]
    [JsonPropertyName("feedback")]
    public string Feedback { get; set; } = string.Empty;
}

public sealed class LibraryUpdateRequest
{
    [MinLength(2), MaxLength(200)]
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [MaxLength(2000)]
    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [MaxLength(120)]
    [JsonPropertyName("subject")]
    public string? Subject { get; set; }
}
