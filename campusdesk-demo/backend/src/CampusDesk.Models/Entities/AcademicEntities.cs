namespace CampusDesk.Models.Entities;

public class Course
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int? DepartmentId { get; set; }
    public int ProfessorId { get; set; }
    public string AcademicYear { get; set; } = "2026-2027";
    public string Duration { get; set; } = "16 Weeks";
    public string LearningMaterial { get; set; } = string.Empty;
    public string Status { get; set; } = "Published"; // Draft | Published | Archived
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Department? Department { get; set; }
    public User Professor { get; set; } = null!;
    public ICollection<CourseRegistration> Registrations { get; set; } = new List<CourseRegistration>();
    public ICollection<CourseActivity> Activities { get; set; } = new List<CourseActivity>();
    public ICollection<Examination> Examinations { get; set; } = new List<Examination>();
}

public class CourseRegistration
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public int StudentId { get; set; }
    public string Status { get; set; } = "Registered"; // Registered | Completed
    public int ProgressPercent { get; set; }
    public DateTimeOffset RegisteredAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAt { get; set; }

    public Course Course { get; set; } = null!;
    public User Student { get; set; } = null!;
}

public class CourseActivity
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Instructions { get; set; } = string.Empty;
    public string QuestionsJson { get; set; } = "[]";
    public decimal MaxMarks { get; set; } = 10.0m;
    public string Deadline { get; set; } = string.Empty;
    public bool IsPublished { get; set; } = true;
    public int CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Course Course { get; set; } = null!;
    public User Creator { get; set; } = null!;
    public ICollection<ActivitySubmission> Submissions { get; set; } = new List<ActivitySubmission>();
}

public class ActivitySubmission
{
    public int Id { get; set; }
    public int ActivityId { get; set; }
    public int StudentId { get; set; }
    public string AnswersJson { get; set; } = "[]";
    public string Status { get; set; } = "Submitted"; // Submitted | Graded
    public decimal? MarksAwarded { get; set; }
    public string Feedback { get; set; } = string.Empty;
    public DateTimeOffset SubmittedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? GradedAt { get; set; }
    public int? GradedBy { get; set; }

    public CourseActivity Activity { get; set; } = null!;
    public User Student { get; set; } = null!;
    public User? Grader { get; set; }
}

public class LibraryBook
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Subject { get; set; } = "General";
    public int? DepartmentId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string StoredPath { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string MimeType { get; set; } = "application/pdf";
    public int UploadedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Department? Department { get; set; }
    public User Uploader { get; set; } = null!;
}

public class FeeAssignment
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public int AssignedBy { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal PaidAmount { get; set; }
    public string DueDate { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending"; // Pending | Partial | Paid
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public User Student { get; set; } = null!;
    public User Assigner { get; set; } = null!;
    public ICollection<PaymentTransaction> Transactions { get; set; } = new List<PaymentTransaction>();
}

public class PaymentTransaction
{
    public int Id { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;
    public int FeeAssignmentId { get; set; }
    public int StudentId { get; set; }
    public decimal Amount { get; set; }
    public string Status { get; set; } = "Success"; // Success | Failed
    public string PaymentMethodLabel { get; set; } = "Simulated Demo Gateway";
    public bool IsSimulated { get; set; } = true;
    public string FailureReason { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public FeeAssignment FeeAssignment { get; set; } = null!;
    public User Student { get; set; } = null!;
}
