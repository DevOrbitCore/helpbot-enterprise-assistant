using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace CampusDesk.Models.Dtos;

public sealed class LoginRequest
{
    [Required, MinLength(1), MaxLength(160)]
    [JsonPropertyName("identifier")]
    public string Identifier { get; set; } = string.Empty;

    [Required, MinLength(1), MaxLength(200)]
    [JsonPropertyName("password")]
    public string Password { get; set; } = string.Empty;
}

public sealed class AuthenticatedUserDto
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("username")]
    public string Username { get; set; } = string.Empty;

    [JsonPropertyName("email")]
    public string Email { get; set; } = string.Empty;

    [JsonPropertyName("role")]
    public string Role { get; set; } = string.Empty;

    [JsonPropertyName("full_name")]
    public string FullName { get; set; } = string.Empty;

    [JsonPropertyName("department_id")]
    public int? DepartmentId { get; set; }

    [JsonPropertyName("department_name")]
    public string? DepartmentName { get; set; }

    [JsonPropertyName("department_code")]
    public string? DepartmentCode { get; set; }

    [JsonPropertyName("is_active")]
    public bool IsActive { get; set; }
}

public sealed class LoginResponse
{
    [JsonPropertyName("access_token")]
    public string AccessToken { get; set; } = string.Empty;

    [JsonPropertyName("token_type")]
    public string TokenType { get; set; } = "bearer";

    [JsonPropertyName("user")]
    public AuthenticatedUserDto User { get; set; } = null!;
}

public sealed class DepartmentDto
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("code")]
    public string Code { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
}

public sealed class NotificationDto
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("severity")]
    public string Severity { get; set; } = "info";

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("detail")]
    public string Detail { get; set; } = string.Empty;

    [JsonPropertyName("route")]
    public string Route { get; set; } = "/dashboard";
}

public sealed class UserCreateRequest
{
    [Required, MinLength(3), MaxLength(64)]
    [JsonPropertyName("username")]
    public string Username { get; set; } = string.Empty;

    [Required, MinLength(5), MaxLength(160)]
    [JsonPropertyName("email")]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(8), MaxLength(128)]
    [JsonPropertyName("password")]
    public string Password { get; set; } = string.Empty;

    [Required, RegularExpression("^(hod|professor|student)$")]
    [JsonPropertyName("role")]
    public string Role { get; set; } = "student";

    [Required, MinLength(2), MaxLength(120)]
    [JsonPropertyName("full_name")]
    public string FullName { get; set; } = string.Empty;

    [JsonPropertyName("department_id")]
    public int? DepartmentId { get; set; }

    [JsonPropertyName("is_active")]
    public bool IsActive { get; set; } = true;

    [JsonPropertyName("program")]
    public string Program { get; set; } = string.Empty;

    [JsonPropertyName("academic_year")]
    public string AcademicYear { get; set; } = "Year 1";

    [JsonPropertyName("designation")]
    public string Designation { get; set; } = "Assistant Professor";
}

public sealed class UserUpdateRequest
{
    [MinLength(5), MaxLength(160)]
    [JsonPropertyName("email")]
    public string? Email { get; set; }

    [MinLength(2), MaxLength(120)]
    [JsonPropertyName("full_name")]
    public string? FullName { get; set; }

    [RegularExpression("^(hod|professor|student)$")]
    [JsonPropertyName("role")]
    public string? Role { get; set; }

    [JsonPropertyName("department_id")]
    public int? DepartmentId { get; set; }

    [JsonPropertyName("is_active")]
    public bool? IsActive { get; set; }
}

public sealed class PasswordResetRequest
{
    [Required, MinLength(8), MaxLength(128)]
    [JsonPropertyName("new_password")]
    public string NewPassword { get; set; } = string.Empty;
}

public sealed class ProfileUpdateRequest
{
    [MinLength(2), MaxLength(120)]
    [JsonPropertyName("full_name")]
    public string? FullName { get; set; }

    [MaxLength(500)]
    [JsonPropertyName("photo_url")]
    public string? PhotoUrl { get; set; }

    [MaxLength(40)]
    [JsonPropertyName("phone")]
    public string? Phone { get; set; }

    [MaxLength(300)]
    [JsonPropertyName("address")]
    public string? Address { get; set; }

    [MaxLength(140)]
    [JsonPropertyName("program")]
    public string? Program { get; set; }

    [MaxLength(40)]
    [JsonPropertyName("academic_year")]
    public string? AcademicYear { get; set; }

    [MaxLength(120)]
    [JsonPropertyName("guardian_contact")]
    public string? GuardianContact { get; set; }

    [MaxLength(140)]
    [JsonPropertyName("office_location")]
    public string? OfficeLocation { get; set; }

    [MaxLength(120)]
    [JsonPropertyName("designation")]
    public string? Designation { get; set; }

    [MaxLength(160)]
    [JsonPropertyName("qualification")]
    public string? Qualification { get; set; }

    [MaxLength(200)]
    [JsonPropertyName("specialization")]
    public string? Specialization { get; set; }

    [MaxLength(1000)]
    [JsonPropertyName("bio")]
    public string? Bio { get; set; }
}

public sealed class ProfileDecisionRequest
{
    [MaxLength(500)]
    [JsonPropertyName("reason")]
    public string Reason { get; set; } = string.Empty;
}
