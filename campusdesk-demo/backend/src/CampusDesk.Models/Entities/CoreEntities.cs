namespace CampusDesk.Models.Entities;

public class Department
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<User> Users { get; set; } = new List<User>();
    public ICollection<Course> Courses { get; set; } = new List<Course>();
    public ICollection<LibraryBook> LibraryBooks { get; set; } = new List<LibraryBook>();
}

public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Role { get; set; } = "student"; // hod | professor | student
    public string FullName { get; set; } = string.Empty;
    public int? DepartmentId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Department? Department { get; set; }
    public StudentProfile? StudentProfile { get; set; }
    public ProfessorProfile? ProfessorProfile { get; set; }
    public ICollection<UserSession> Sessions { get; set; } = new List<UserSession>();
}

public class UserSession
{
    public string TokenHash { get; set; } = string.Empty;
    public int UserId { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public User User { get; set; } = null!;
}

public class StudentProfile
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string StudentCode { get; set; } = string.Empty;
    public string PhotoUrl { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string Program { get; set; } = string.Empty;
    public string AcademicYear { get; set; } = string.Empty;
    public string GuardianContact { get; set; } = string.Empty;
    public string Bio { get; set; } = string.Empty;
    public string Status { get; set; } = "Draft"; // Draft | Submitted | Approved | Rejected
    public string RejectionReason { get; set; } = string.Empty;
    public DateTimeOffset? SubmittedAt { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public int? ReviewedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public User User { get; set; } = null!;
    public User? Reviewer { get; set; }
}

public class ProfessorProfile
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string ProfessorCode { get; set; } = string.Empty;
    public string PhotoUrl { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string OfficeLocation { get; set; } = string.Empty;
    public string Designation { get; set; } = string.Empty;
    public string Qualification { get; set; } = string.Empty;
    public string Specialization { get; set; } = string.Empty;
    public string Bio { get; set; } = string.Empty;
    public string Status { get; set; } = "Draft"; // Draft | Submitted | Approved | Rejected
    public string RejectionReason { get; set; } = string.Empty;
    public DateTimeOffset? SubmittedAt { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public int? ReviewedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public User User { get; set; } = null!;
    public User? Reviewer { get; set; }
}

public class ProfileApprovalHistory
{
    public int Id { get; set; }
    public string ProfileType { get; set; } = string.Empty; // student | professor
    public int ProfileId { get; set; }
    public string Action { get; set; } = string.Empty; // Submitted | Approved | Rejected | Reopened
    public int? ActorUserId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public User? Actor { get; set; }
}
