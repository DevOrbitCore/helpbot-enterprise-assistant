using CampusDesk.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusDesk.Infrastructure.Data;

public class CampusDeskDbContext : DbContext
{
    public CampusDeskDbContext(DbContextOptions<CampusDeskDbContext> options) : base(options) { }

    public DbSet<Department> Departments => Set<Department>();
    public DbSet<User> Users => Set<User>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    public DbSet<StudentProfile> StudentProfiles => Set<StudentProfile>();
    public DbSet<ProfessorProfile> ProfessorProfiles => Set<ProfessorProfile>();
    public DbSet<ProfileApprovalHistory> ProfileApprovalHistories => Set<ProfileApprovalHistory>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<CourseRegistration> CourseRegistrations => Set<CourseRegistration>();
    public DbSet<CourseActivity> CourseActivities => Set<CourseActivity>();
    public DbSet<ActivitySubmission> ActivitySubmissions => Set<ActivitySubmission>();
    public DbSet<LibraryBook> LibraryBooks => Set<LibraryBook>();
    public DbSet<FeeAssignment> FeeAssignments => Set<FeeAssignment>();
    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();
    public DbSet<Examination> Examinations => Set<Examination>();
    public DbSet<ExamAssignment> ExamAssignments => Set<ExamAssignment>();
    public DbSet<ExamQuestion> ExamQuestions => Set<ExamQuestion>();
    public DbSet<ExamAttempt> ExamAttempts => Set<ExamAttempt>();
    public DbSet<ExamAnswer> ExamAnswers => Set<ExamAnswer>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Department>(e =>
        {
            e.ToTable("departments");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.Name).IsUnique();
        });

        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("users", t => t.HasCheckConstraint("CK_users_role", "[role] IN ('hod', 'professor', 'student')"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Username).HasColumnName("username").HasMaxLength(64).IsRequired();
            e.Property(x => x.Email).HasColumnName("email").HasMaxLength(160).IsRequired();
            e.Property(x => x.PasswordHash).HasColumnName("password_hash").HasMaxLength(512).IsRequired();
            e.Property(x => x.Role).HasColumnName("role").HasMaxLength(20).IsRequired();
            e.Property(x => x.FullName).HasColumnName("full_name").HasMaxLength(120).IsRequired();
            e.Property(x => x.DepartmentId).HasColumnName("department_id");
            e.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true).IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").IsRequired();

            e.HasIndex(x => x.Username).IsUnique();
            e.HasIndex(x => x.Email).IsUnique();
            e.HasIndex(x => x.Role).HasDatabaseName("idx_users_role");

            e.HasOne(x => x.Department)
                .WithMany(d => d.Users)
                .HasForeignKey(x => x.DepartmentId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<UserSession>(e =>
        {
            e.ToTable("user_sessions");
            e.HasKey(x => x.TokenHash);
            e.Property(x => x.TokenHash).HasColumnName("token_hash").HasMaxLength(128).IsRequired();
            e.Property(x => x.UserId).HasColumnName("user_id").IsRequired();
            e.Property(x => x.ExpiresAt).HasColumnName("expires_at").IsRequired();
            e.Property(x => x.RevokedAt).HasColumnName("revoked_at");
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();

            e.HasOne(x => x.User)
                .WithMany(u => u.Sessions)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StudentProfile>(e =>
        {
            e.ToTable("student_profiles", t =>
                t.HasCheckConstraint("CK_student_profiles_status", "[status] IN ('Draft', 'Submitted', 'Approved', 'Rejected')"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.UserId).HasColumnName("user_id").IsRequired();
            e.Property(x => x.StudentCode).HasColumnName("student_code").HasMaxLength(64).IsRequired();
            e.Property(x => x.PhotoUrl).HasColumnName("photo_url").HasMaxLength(500).HasDefaultValue("");
            e.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(40).HasDefaultValue("");
            e.Property(x => x.Address).HasColumnName("address").HasMaxLength(300).HasDefaultValue("");
            e.Property(x => x.Program).HasColumnName("program").HasMaxLength(140).HasDefaultValue("");
            e.Property(x => x.AcademicYear).HasColumnName("academic_year").HasMaxLength(40).HasDefaultValue("");
            e.Property(x => x.GuardianContact).HasColumnName("guardian_contact").HasMaxLength(120).HasDefaultValue("");
            e.Property(x => x.Bio).HasColumnName("bio").HasMaxLength(1000).HasDefaultValue("");
            e.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).HasDefaultValue("Draft").IsRequired();
            e.Property(x => x.RejectionReason).HasColumnName("rejection_reason").HasMaxLength(500).HasDefaultValue("");
            e.Property(x => x.SubmittedAt).HasColumnName("submitted_at");
            e.Property(x => x.ReviewedAt).HasColumnName("reviewed_at");
            e.Property(x => x.ReviewedBy).HasColumnName("reviewed_by");
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").IsRequired();

            e.HasIndex(x => x.UserId).IsUnique();
            e.HasIndex(x => x.StudentCode).IsUnique();

            e.HasOne(x => x.User)
                .WithOne(u => u.StudentProfile)
                .HasForeignKey<StudentProfile>(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.Reviewer)
                .WithMany()
                .HasForeignKey(x => x.ReviewedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProfessorProfile>(e =>
        {
            e.ToTable("professor_profiles", t =>
                t.HasCheckConstraint("CK_professor_profiles_status", "[status] IN ('Draft', 'Submitted', 'Approved', 'Rejected')"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.UserId).HasColumnName("user_id").IsRequired();
            e.Property(x => x.ProfessorCode).HasColumnName("professor_code").HasMaxLength(64).IsRequired();
            e.Property(x => x.PhotoUrl).HasColumnName("photo_url").HasMaxLength(500).HasDefaultValue("");
            e.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(40).HasDefaultValue("");
            e.Property(x => x.OfficeLocation).HasColumnName("office_location").HasMaxLength(140).HasDefaultValue("");
            e.Property(x => x.Designation).HasColumnName("designation").HasMaxLength(120).HasDefaultValue("");
            e.Property(x => x.Qualification).HasColumnName("qualification").HasMaxLength(160).HasDefaultValue("");
            e.Property(x => x.Specialization).HasColumnName("specialization").HasMaxLength(200).HasDefaultValue("");
            e.Property(x => x.Bio).HasColumnName("bio").HasMaxLength(1000).HasDefaultValue("");
            e.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).HasDefaultValue("Draft").IsRequired();
            e.Property(x => x.RejectionReason).HasColumnName("rejection_reason").HasMaxLength(500).HasDefaultValue("");
            e.Property(x => x.SubmittedAt).HasColumnName("submitted_at");
            e.Property(x => x.ReviewedAt).HasColumnName("reviewed_at");
            e.Property(x => x.ReviewedBy).HasColumnName("reviewed_by");
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").IsRequired();

            e.HasIndex(x => x.UserId).IsUnique();
            e.HasIndex(x => x.ProfessorCode).IsUnique();

            e.HasOne(x => x.User)
                .WithOne(u => u.ProfessorProfile)
                .HasForeignKey<ProfessorProfile>(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.Reviewer)
                .WithMany()
                .HasForeignKey(x => x.ReviewedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProfileApprovalHistory>(e =>
        {
            e.ToTable("profile_approval_history", t =>
            {
                t.HasCheckConstraint("CK_profile_approval_history_type", "[profile_type] IN ('student', 'professor')");
                t.HasCheckConstraint("CK_profile_approval_history_action", "[action] IN ('Submitted', 'Approved', 'Rejected', 'Reopened')");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.ProfileType).HasColumnName("profile_type").HasMaxLength(20).IsRequired();
            e.Property(x => x.ProfileId).HasColumnName("profile_id").IsRequired();
            e.Property(x => x.Action).HasColumnName("action").HasMaxLength(20).IsRequired();
            e.Property(x => x.ActorUserId).HasColumnName("actor_user_id");
            e.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(500).HasDefaultValue("");
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();

            e.HasOne(x => x.Actor)
                .WithMany()
                .HasForeignKey(x => x.ActorUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Course>(e =>
        {
            e.ToTable("courses", t =>
                t.HasCheckConstraint("CK_courses_status", "[status] IN ('Draft', 'Published', 'Archived')"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
            e.Property(x => x.Description).HasColumnName("description").HasMaxLength(2000).HasDefaultValue("");
            e.Property(x => x.DepartmentId).HasColumnName("department_id");
            e.Property(x => x.ProfessorId).HasColumnName("professor_id").IsRequired();
            e.Property(x => x.AcademicYear).HasColumnName("academic_year").HasMaxLength(40).HasDefaultValue("2026-2027").IsRequired();
            e.Property(x => x.Duration).HasColumnName("duration").HasMaxLength(60).HasDefaultValue("16 Weeks").IsRequired();
            e.Property(x => x.LearningMaterial).HasColumnName("learning_material").HasMaxLength(4000).HasDefaultValue("");
            e.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).HasDefaultValue("Published").IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").IsRequired();

            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.ProfessorId).HasDatabaseName("idx_courses_professor");

            e.HasOne(x => x.Department)
                .WithMany(d => d.Courses)
                .HasForeignKey(x => x.DepartmentId)
                .OnDelete(DeleteBehavior.SetNull);

            e.HasOne(x => x.Professor)
                .WithMany()
                .HasForeignKey(x => x.ProfessorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CourseRegistration>(e =>
        {
            e.ToTable("course_registrations", t =>
                t.HasCheckConstraint("CK_course_registrations_status", "[status] IN ('Registered', 'Completed')"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.CourseId).HasColumnName("course_id").IsRequired();
            e.Property(x => x.StudentId).HasColumnName("student_id").IsRequired();
            e.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).HasDefaultValue("Registered").IsRequired();
            e.Property(x => x.ProgressPercent).HasColumnName("progress_percent").HasDefaultValue(0).IsRequired();
            e.Property(x => x.RegisteredAt).HasColumnName("registered_at").IsRequired();
            e.Property(x => x.CompletedAt).HasColumnName("completed_at");

            e.HasIndex(x => new { x.CourseId, x.StudentId }).IsUnique();
            e.HasIndex(x => x.StudentId).HasDatabaseName("idx_course_reg_student");

            e.HasOne(x => x.Course)
                .WithMany(c => c.Registrations)
                .HasForeignKey(x => x.CourseId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.Student)
                .WithMany()
                .HasForeignKey(x => x.StudentId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CourseActivity>(e =>
        {
            e.ToTable("course_activities");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.CourseId).HasColumnName("course_id").IsRequired();
            e.Property(x => x.Title).HasColumnName("title").HasMaxLength(160).IsRequired();
            e.Property(x => x.Instructions).HasColumnName("instructions").HasMaxLength(2000).HasDefaultValue("");
            e.Property(x => x.QuestionsJson).HasColumnName("questions_json").HasDefaultValue("[]").IsRequired();
            e.Property(x => x.MaxMarks).HasColumnName("max_marks").HasPrecision(10, 2).HasDefaultValue(10.0m).IsRequired();
            e.Property(x => x.Deadline).HasColumnName("deadline").HasMaxLength(60).HasDefaultValue("");
            e.Property(x => x.IsPublished).HasColumnName("is_published").HasDefaultValue(true).IsRequired();
            e.Property(x => x.CreatedBy).HasColumnName("created_by").IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").IsRequired();

            e.HasOne(x => x.Course)
                .WithMany(c => c.Activities)
                .HasForeignKey(x => x.CourseId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.Creator)
                .WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ActivitySubmission>(e =>
        {
            e.ToTable("activity_submissions", t =>
                t.HasCheckConstraint("CK_activity_submissions_status", "[status] IN ('Submitted', 'Graded')"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.ActivityId).HasColumnName("activity_id").IsRequired();
            e.Property(x => x.StudentId).HasColumnName("student_id").IsRequired();
            e.Property(x => x.AnswersJson).HasColumnName("answers_json").HasDefaultValue("[]").IsRequired();
            e.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).HasDefaultValue("Submitted").IsRequired();
            e.Property(x => x.MarksAwarded).HasColumnName("marks_awarded").HasPrecision(10, 2);
            e.Property(x => x.Feedback).HasColumnName("feedback").HasMaxLength(1000).HasDefaultValue("");
            e.Property(x => x.SubmittedAt).HasColumnName("submitted_at").IsRequired();
            e.Property(x => x.GradedAt).HasColumnName("graded_at");
            e.Property(x => x.GradedBy).HasColumnName("graded_by");

            e.HasIndex(x => new { x.ActivityId, x.StudentId }).IsUnique();

            e.HasOne(x => x.Activity)
                .WithMany(a => a.Submissions)
                .HasForeignKey(x => x.ActivityId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.Student)
                .WithMany()
                .HasForeignKey(x => x.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Grader)
                .WithMany()
                .HasForeignKey(x => x.GradedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<LibraryBook>(e =>
        {
            e.ToTable("library_books");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Title).HasColumnName("title").HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasColumnName("description").HasMaxLength(2000).HasDefaultValue("");
            e.Property(x => x.Subject).HasColumnName("subject").HasMaxLength(120).HasDefaultValue("General").IsRequired();
            e.Property(x => x.DepartmentId).HasColumnName("department_id");
            e.Property(x => x.FileName).HasColumnName("file_name").HasMaxLength(260).IsRequired();
            e.Property(x => x.StoredPath).HasColumnName("stored_path").HasMaxLength(260).IsRequired();
            e.Property(x => x.FileSizeBytes).HasColumnName("file_size_bytes").HasDefaultValue(0L).IsRequired();
            e.Property(x => x.MimeType).HasColumnName("mime_type").HasMaxLength(100).HasDefaultValue("application/pdf").IsRequired();
            e.Property(x => x.UploadedBy).HasColumnName("uploaded_by").IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").IsRequired();

            e.HasOne(x => x.Department)
                .WithMany(d => d.LibraryBooks)
                .HasForeignKey(x => x.DepartmentId)
                .OnDelete(DeleteBehavior.SetNull);

            e.HasOne(x => x.Uploader)
                .WithMany()
                .HasForeignKey(x => x.UploadedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FeeAssignment>(e =>
        {
            e.ToTable("fee_assignments", t =>
            {
                t.HasCheckConstraint("CK_fee_assignments_amount", "[amount] > 0");
                t.HasCheckConstraint("CK_fee_assignments_paid", "[paid_amount] >= 0");
                t.HasCheckConstraint("CK_fee_assignments_status", "[status] IN ('Pending', 'Partial', 'Paid')");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.StudentId).HasColumnName("student_id").IsRequired();
            e.Property(x => x.AssignedBy).HasColumnName("assigned_by").IsRequired();
            e.Property(x => x.Title).HasColumnName("title").HasMaxLength(160).IsRequired();
            e.Property(x => x.Description).HasColumnName("description").HasMaxLength(1000).HasDefaultValue("");
            e.Property(x => x.Amount).HasColumnName("amount").HasPrecision(18, 2).IsRequired();
            e.Property(x => x.PaidAmount).HasColumnName("paid_amount").HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();
            e.Property(x => x.DueDate).HasColumnName("due_date").HasMaxLength(40).IsRequired();
            e.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).HasDefaultValue("Pending").IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").IsRequired();

            e.HasIndex(x => x.StudentId).HasDatabaseName("idx_fees_student");

            e.HasOne(x => x.Student)
                .WithMany()
                .HasForeignKey(x => x.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Assigner)
                .WithMany()
                .HasForeignKey(x => x.AssignedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PaymentTransaction>(e =>
        {
            e.ToTable("payment_transactions", t =>
            {
                t.HasCheckConstraint("CK_payment_transactions_amount", "[amount] > 0");
                t.HasCheckConstraint("CK_payment_transactions_status", "[status] IN ('Success', 'Failed')");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.ReceiptNumber).HasColumnName("receipt_number").HasMaxLength(80).IsRequired();
            e.Property(x => x.FeeAssignmentId).HasColumnName("fee_assignment_id").IsRequired();
            e.Property(x => x.StudentId).HasColumnName("student_id").IsRequired();
            e.Property(x => x.Amount).HasColumnName("amount").HasPrecision(18, 2).IsRequired();
            e.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).IsRequired();
            e.Property(x => x.PaymentMethodLabel).HasColumnName("payment_method_label").HasMaxLength(120).HasDefaultValue("Simulated Demo Gateway").IsRequired();
            e.Property(x => x.IsSimulated).HasColumnName("is_simulated").HasDefaultValue(true).IsRequired();
            e.Property(x => x.FailureReason).HasColumnName("failure_reason").HasMaxLength(500).HasDefaultValue("");
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();

            e.HasIndex(x => x.ReceiptNumber).IsUnique();
            e.HasIndex(x => x.StudentId).HasDatabaseName("idx_payments_student");

            e.HasOne(x => x.FeeAssignment)
                .WithMany(f => f.Transactions)
                .HasForeignKey(x => x.FeeAssignmentId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Student)
                .WithMany()
                .HasForeignKey(x => x.StudentId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Examination>(e =>
        {
            e.ToTable("examinations", t =>
                t.HasCheckConstraint("CK_examinations_duration", "[duration_minutes] > 0"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.CourseId).HasColumnName("course_id").IsRequired();
            e.Property(x => x.Title).HasColumnName("title").HasMaxLength(160).IsRequired();
            e.Property(x => x.Description).HasColumnName("description").HasMaxLength(2000).HasDefaultValue("");
            e.Property(x => x.Instructions).HasColumnName("instructions").HasMaxLength(2000).HasDefaultValue("");
            e.Property(x => x.DurationMinutes).HasColumnName("duration_minutes").HasDefaultValue(30).IsRequired();
            e.Property(x => x.StartAt).HasColumnName("start_at").IsRequired();
            e.Property(x => x.EndAt).HasColumnName("end_at").IsRequired();
            e.Property(x => x.IsPublished).HasColumnName("is_published").HasDefaultValue(false).IsRequired();
            e.Property(x => x.ResultsPublished).HasColumnName("results_published").HasDefaultValue(false).IsRequired();
            e.Property(x => x.CreatedBy).HasColumnName("created_by").IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").IsRequired();

            e.HasOne(x => x.Course)
                .WithMany(c => c.Examinations)
                .HasForeignKey(x => x.CourseId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.Creator)
                .WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamAssignment>(e =>
        {
            e.ToTable("exam_assignments");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.ExamId).HasColumnName("exam_id").IsRequired();
            e.Property(x => x.StudentId).HasColumnName("student_id").IsRequired();

            e.HasIndex(x => new { x.ExamId, x.StudentId }).IsUnique();

            e.HasOne(x => x.Examination)
                .WithMany(ex => ex.Assignments)
                .HasForeignKey(x => x.ExamId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.Student)
                .WithMany()
                .HasForeignKey(x => x.StudentId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamQuestion>(e =>
        {
            e.ToTable("exam_questions", t =>
            {
                t.HasCheckConstraint("CK_exam_questions_type", "[question_type] IN ('mcq', 'true_false', 'short_answer')");
                t.HasCheckConstraint("CK_exam_questions_marks", "[marks] > 0");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.ExamId).HasColumnName("exam_id").IsRequired();
            e.Property(x => x.OrderIndex).HasColumnName("order_index").HasDefaultValue(0).IsRequired();
            e.Property(x => x.QuestionType).HasColumnName("question_type").HasMaxLength(20).IsRequired();
            e.Property(x => x.Prompt).HasColumnName("prompt").HasMaxLength(2000).IsRequired();
            e.Property(x => x.OptionsJson).HasColumnName("options_json").HasDefaultValue("[]").IsRequired();
            e.Property(x => x.CorrectAnswer).HasColumnName("correct_answer").HasMaxLength(500).HasDefaultValue("");
            e.Property(x => x.Marks).HasColumnName("marks").HasPrecision(10, 2).HasDefaultValue(1.0m).IsRequired();

            e.HasOne(x => x.Examination)
                .WithMany(ex => ex.Questions)
                .HasForeignKey(x => x.ExamId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ExamAttempt>(e =>
        {
            e.ToTable("exam_attempts", t =>
                t.HasCheckConstraint("CK_exam_attempts_status", "[status] IN ('InProgress', 'Submitted', 'Evaluated')"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.ExamId).HasColumnName("exam_id").IsRequired();
            e.Property(x => x.StudentId).HasColumnName("student_id").IsRequired();
            e.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).HasDefaultValue("InProgress").IsRequired();
            e.Property(x => x.StartedAt).HasColumnName("started_at").IsRequired();
            e.Property(x => x.SubmittedAt).HasColumnName("submitted_at");
            e.Property(x => x.ObjectiveScore).HasColumnName("objective_score").HasPrecision(10, 2).HasDefaultValue(0m).IsRequired();
            e.Property(x => x.SubjectiveScore).HasColumnName("subjective_score").HasPrecision(10, 2).HasDefaultValue(0m).IsRequired();
            e.Property(x => x.TotalScore).HasColumnName("total_score").HasPrecision(10, 2).HasDefaultValue(0m).IsRequired();
            e.Property(x => x.MaxScore).HasColumnName("max_score").HasPrecision(10, 2).HasDefaultValue(0m).IsRequired();
            e.Property(x => x.EvaluatedBy).HasColumnName("evaluated_by");
            e.Property(x => x.EvaluatedAt).HasColumnName("evaluated_at");

            e.HasIndex(x => new { x.ExamId, x.StudentId }).IsUnique();
            e.HasIndex(x => x.StudentId).HasDatabaseName("idx_exam_attempts_student");

            e.HasOne(x => x.Examination)
                .WithMany(ex => ex.Attempts)
                .HasForeignKey(x => x.ExamId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Student)
                .WithMany()
                .HasForeignKey(x => x.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Evaluator)
                .WithMany()
                .HasForeignKey(x => x.EvaluatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamAnswer>(e =>
        {
            e.ToTable("exam_answers");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.AttemptId).HasColumnName("attempt_id").IsRequired();
            e.Property(x => x.QuestionId).HasColumnName("question_id").IsRequired();
            e.Property(x => x.AnswerText).HasColumnName("answer_text").HasMaxLength(4000).HasDefaultValue("").IsRequired();
            e.Property(x => x.IsCorrect).HasColumnName("is_correct");
            e.Property(x => x.MarksAwarded).HasColumnName("marks_awarded").HasPrecision(10, 2).HasDefaultValue(0m);
            e.Property(x => x.Feedback).HasColumnName("feedback").HasMaxLength(500).HasDefaultValue("");

            e.HasIndex(x => new { x.AttemptId, x.QuestionId }).IsUnique();

            e.HasOne(x => x.Attempt)
                .WithMany(a => a.Answers)
                .HasForeignKey(x => x.AttemptId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.Question)
                .WithMany(q => q.Answers)
                .HasForeignKey(x => x.QuestionId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
