using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusDesk.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCampusDeskSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "departments",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    code = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    name = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_departments", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    username = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    email = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    password_hash = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    role = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    full_name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    department_id = table.Column<int>(type: "int", nullable: true),
                    is_active = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_users", x => x.id);
                    table.CheckConstraint("CK_users_role", "[role] IN ('hod', 'professor', 'student')");
                    table.ForeignKey(
                        name: "FK_users_departments_department_id",
                        column: x => x.department_id,
                        principalTable: "departments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "user_sessions",
                columns: table => new
                {
                    token_hash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    revoked_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_sessions", x => x.token_hash);
                    table.ForeignKey(
                        name: "FK_user_sessions_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "student_profiles",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    student_code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    photo_url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: ""),
                    phone = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false, defaultValue: ""),
                    address = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false, defaultValue: ""),
                    program = table.Column<string>(type: "nvarchar(140)", maxLength: 140, nullable: false, defaultValue: ""),
                    academic_year = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false, defaultValue: ""),
                    guardian_contact = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false, defaultValue: ""),
                    bio = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false, defaultValue: ""),
                    status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Draft"),
                    rejection_reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: ""),
                    submitted_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    reviewed_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    reviewed_by = table.Column<int>(type: "int", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_student_profiles", x => x.id);
                    table.CheckConstraint("CK_student_profiles_status", "[status] IN ('Draft', 'Submitted', 'Approved', 'Rejected')");
                    table.ForeignKey(
                        name: "FK_student_profiles_users_reviewed_by",
                        column: x => x.reviewed_by,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_student_profiles_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "professor_profiles",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    professor_code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    photo_url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: ""),
                    phone = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false, defaultValue: ""),
                    office_location = table.Column<string>(type: "nvarchar(140)", maxLength: 140, nullable: false, defaultValue: ""),
                    designation = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false, defaultValue: ""),
                    qualification = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false, defaultValue: ""),
                    specialization = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, defaultValue: ""),
                    bio = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false, defaultValue: ""),
                    status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Draft"),
                    rejection_reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: ""),
                    submitted_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    reviewed_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    reviewed_by = table.Column<int>(type: "int", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_professor_profiles", x => x.id);
                    table.CheckConstraint("CK_professor_profiles_status", "[status] IN ('Draft', 'Submitted', 'Approved', 'Rejected')");
                    table.ForeignKey(
                        name: "FK_professor_profiles_users_reviewed_by",
                        column: x => x.reviewed_by,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_professor_profiles_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "profile_approval_history",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    profile_type = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    profile_id = table.Column<int>(type: "int", nullable: false),
                    action = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    actor_user_id = table.Column<int>(type: "int", nullable: true),
                    reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: ""),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_profile_approval_history", x => x.id);
                    table.CheckConstraint("CK_profile_approval_history_action", "[action] IN ('Submitted', 'Approved', 'Rejected', 'Reopened')");
                    table.CheckConstraint("CK_profile_approval_history_type", "[profile_type] IN ('student', 'professor')");
                    table.ForeignKey(
                        name: "FK_profile_approval_history_users_actor_user_id",
                        column: x => x.actor_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "courses",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    code = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    name = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false, defaultValue: ""),
                    department_id = table.Column<int>(type: "int", nullable: true),
                    professor_id = table.Column<int>(type: "int", nullable: false),
                    academic_year = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false, defaultValue: "2026-2027"),
                    duration = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false, defaultValue: "16 Weeks"),
                    learning_material = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false, defaultValue: ""),
                    status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Published"),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_courses", x => x.id);
                    table.CheckConstraint("CK_courses_status", "[status] IN ('Draft', 'Published', 'Archived')");
                    table.ForeignKey(
                        name: "FK_courses_departments_department_id",
                        column: x => x.department_id,
                        principalTable: "departments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_courses_users_professor_id",
                        column: x => x.professor_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "library_books",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false, defaultValue: ""),
                    subject = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false, defaultValue: "General"),
                    department_id = table.Column<int>(type: "int", nullable: true),
                    file_name = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    stored_path = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    file_size_bytes = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    mime_type = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: "application/pdf"),
                    uploaded_by = table.Column<int>(type: "int", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_library_books", x => x.id);
                    table.ForeignKey(
                        name: "FK_library_books_departments_department_id",
                        column: x => x.department_id,
                        principalTable: "departments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_library_books_users_uploaded_by",
                        column: x => x.uploaded_by,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "fee_assignments",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    student_id = table.Column<int>(type: "int", nullable: false),
                    assigned_by = table.Column<int>(type: "int", nullable: false),
                    title = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false, defaultValue: ""),
                    amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    paid_amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    due_date = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Pending"),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_fee_assignments", x => x.id);
                    table.CheckConstraint("CK_fee_assignments_amount", "[amount] > 0");
                    table.CheckConstraint("CK_fee_assignments_paid", "[paid_amount] >= 0");
                    table.CheckConstraint("CK_fee_assignments_status", "[status] IN ('Pending', 'Partial', 'Paid')");
                    table.ForeignKey(
                        name: "FK_fee_assignments_users_assigned_by",
                        column: x => x.assigned_by,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_fee_assignments_users_student_id",
                        column: x => x.student_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "course_registrations",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    course_id = table.Column<int>(type: "int", nullable: false),
                    student_id = table.Column<int>(type: "int", nullable: false),
                    status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Registered"),
                    progress_percent = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    registered_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_course_registrations", x => x.id);
                    table.CheckConstraint("CK_course_registrations_status", "[status] IN ('Registered', 'Completed')");
                    table.ForeignKey(
                        name: "FK_course_registrations_courses_course_id",
                        column: x => x.course_id,
                        principalTable: "courses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_course_registrations_users_student_id",
                        column: x => x.student_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "course_activities",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    course_id = table.Column<int>(type: "int", nullable: false),
                    title = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    instructions = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false, defaultValue: ""),
                    questions_json = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "[]"),
                    max_marks = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false, defaultValue: 10.0m),
                    deadline = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false, defaultValue: ""),
                    is_published = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    created_by = table.Column<int>(type: "int", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_course_activities", x => x.id);
                    table.ForeignKey(
                        name: "FK_course_activities_courses_course_id",
                        column: x => x.course_id,
                        principalTable: "courses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_course_activities_users_created_by",
                        column: x => x.created_by,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "examinations",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    course_id = table.Column<int>(type: "int", nullable: false),
                    title = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false, defaultValue: ""),
                    instructions = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false, defaultValue: ""),
                    duration_minutes = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    start_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    end_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    is_published = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    results_published = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    created_by = table.Column<int>(type: "int", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_examinations", x => x.id);
                    table.CheckConstraint("CK_examinations_duration", "[duration_minutes] > 0");
                    table.ForeignKey(
                        name: "FK_examinations_courses_course_id",
                        column: x => x.course_id,
                        principalTable: "courses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_examinations_users_created_by",
                        column: x => x.created_by,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "payment_transactions",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    receipt_number = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    fee_assignment_id = table.Column<int>(type: "int", nullable: false),
                    student_id = table.Column<int>(type: "int", nullable: false),
                    amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    payment_method_label = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false, defaultValue: "Simulated Demo Gateway"),
                    is_simulated = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    failure_reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: ""),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payment_transactions", x => x.id);
                    table.CheckConstraint("CK_payment_transactions_amount", "[amount] > 0");
                    table.CheckConstraint("CK_payment_transactions_status", "[status] IN ('Success', 'Failed')");
                    table.ForeignKey(
                        name: "FK_payment_transactions_fee_assignments_fee_assignment_id",
                        column: x => x.fee_assignment_id,
                        principalTable: "fee_assignments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_payment_transactions_users_student_id",
                        column: x => x.student_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "activity_submissions",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    activity_id = table.Column<int>(type: "int", nullable: false),
                    student_id = table.Column<int>(type: "int", nullable: false),
                    answers_json = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "[]"),
                    status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Submitted"),
                    marks_awarded = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: true),
                    feedback = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false, defaultValue: ""),
                    submitted_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    graded_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    graded_by = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_activity_submissions", x => x.id);
                    table.CheckConstraint("CK_activity_submissions_status", "[status] IN ('Submitted', 'Graded')");
                    table.ForeignKey(
                        name: "FK_activity_submissions_course_activities_activity_id",
                        column: x => x.activity_id,
                        principalTable: "course_activities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_activity_submissions_users_graded_by",
                        column: x => x.graded_by,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_activity_submissions_users_student_id",
                        column: x => x.student_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "exam_assignments",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    exam_id = table.Column<int>(type: "int", nullable: false),
                    student_id = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_assignments", x => x.id);
                    table.ForeignKey(
                        name: "FK_exam_assignments_examinations_exam_id",
                        column: x => x.exam_id,
                        principalTable: "examinations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_exam_assignments_users_student_id",
                        column: x => x.student_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "exam_questions",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    exam_id = table.Column<int>(type: "int", nullable: false),
                    order_index = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    question_type = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    prompt = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    options_json = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "[]"),
                    correct_answer = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: ""),
                    marks = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false, defaultValue: 1.0m)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_questions", x => x.id);
                    table.CheckConstraint("CK_exam_questions_marks", "[marks] > 0");
                    table.CheckConstraint("CK_exam_questions_type", "[question_type] IN ('mcq', 'true_false', 'short_answer')");
                    table.ForeignKey(
                        name: "FK_exam_questions_examinations_exam_id",
                        column: x => x.exam_id,
                        principalTable: "examinations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "exam_attempts",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    exam_id = table.Column<int>(type: "int", nullable: false),
                    student_id = table.Column<int>(type: "int", nullable: false),
                    status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "InProgress"),
                    started_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    submitted_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    objective_score = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false, defaultValue: 0m),
                    subjective_score = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false, defaultValue: 0m),
                    total_score = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false, defaultValue: 0m),
                    max_score = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false, defaultValue: 0m),
                    evaluated_by = table.Column<int>(type: "int", nullable: true),
                    evaluated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_attempts", x => x.id);
                    table.CheckConstraint("CK_exam_attempts_status", "[status] IN ('InProgress', 'Submitted', 'Evaluated')");
                    table.ForeignKey(
                        name: "FK_exam_attempts_examinations_exam_id",
                        column: x => x.exam_id,
                        principalTable: "examinations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_attempts_users_evaluated_by",
                        column: x => x.evaluated_by,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_attempts_users_student_id",
                        column: x => x.student_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "exam_answers",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    attempt_id = table.Column<int>(type: "int", nullable: false),
                    question_id = table.Column<int>(type: "int", nullable: false),
                    answer_text = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false, defaultValue: ""),
                    is_correct = table.Column<bool>(type: "bit", nullable: true),
                    marks_awarded = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: true, defaultValue: 0m),
                    feedback = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_answers", x => x.id);
                    table.ForeignKey(
                        name: "FK_exam_answers_exam_attempts_attempt_id",
                        column: x => x.attempt_id,
                        principalTable: "exam_attempts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_exam_answers_exam_questions_question_id",
                        column: x => x.question_id,
                        principalTable: "exam_questions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            // Unique & performance indexes matching legacy schema
            migrationBuilder.CreateIndex("IX_departments_code", "departments", "code", unique: true);
            migrationBuilder.CreateIndex("IX_departments_name", "departments", "name", unique: true);
            migrationBuilder.CreateIndex("IX_users_username", "users", "username", unique: true);
            migrationBuilder.CreateIndex("IX_users_email", "users", "email", unique: true);
            migrationBuilder.CreateIndex("idx_users_role", "users", "role");
            migrationBuilder.CreateIndex("IX_users_department_id", "users", "department_id");
            migrationBuilder.CreateIndex("IX_user_sessions_user_id", "user_sessions", "user_id");
            migrationBuilder.CreateIndex("IX_student_profiles_user_id", "student_profiles", "user_id", unique: true);
            migrationBuilder.CreateIndex("IX_student_profiles_student_code", "student_profiles", "student_code", unique: true);
            migrationBuilder.CreateIndex("IX_professor_profiles_user_id", "professor_profiles", "user_id", unique: true);
            migrationBuilder.CreateIndex("IX_professor_profiles_professor_code", "professor_profiles", "professor_code", unique: true);
            migrationBuilder.CreateIndex("IX_courses_code", "courses", "code", unique: true);
            migrationBuilder.CreateIndex("idx_courses_professor", "courses", "professor_id");
            migrationBuilder.CreateIndex("IX_course_registrations_course_id_student_id", "course_registrations", new[] { "course_id", "student_id" }, unique: true);
            migrationBuilder.CreateIndex("idx_course_reg_student", "course_registrations", "student_id");
            migrationBuilder.CreateIndex("IX_activity_submissions_activity_id_student_id", "activity_submissions", new[] { "activity_id", "student_id" }, unique: true);
            migrationBuilder.CreateIndex("idx_fees_student", "fee_assignments", "student_id");
            migrationBuilder.CreateIndex("IX_payment_transactions_receipt_number", "payment_transactions", "receipt_number", unique: true);
            migrationBuilder.CreateIndex("idx_payments_student", "payment_transactions", "student_id");
            migrationBuilder.CreateIndex("IX_exam_assignments_exam_id_student_id", "exam_assignments", new[] { "exam_id", "student_id" }, unique: true);
            migrationBuilder.CreateIndex("IX_exam_attempts_exam_id_student_id", "exam_attempts", new[] { "exam_id", "student_id" }, unique: true);
            migrationBuilder.CreateIndex("idx_exam_attempts_student", "exam_attempts", "student_id");
            migrationBuilder.CreateIndex("IX_exam_answers_attempt_id_question_id", "exam_answers", new[] { "attempt_id", "question_id" }, unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable("exam_answers");
            migrationBuilder.DropTable("exam_attempts");
            migrationBuilder.DropTable("exam_questions");
            migrationBuilder.DropTable("exam_assignments");
            migrationBuilder.DropTable("examinations");
            migrationBuilder.DropTable("payment_transactions");
            migrationBuilder.DropTable("fee_assignments");
            migrationBuilder.DropTable("library_books");
            migrationBuilder.DropTable("activity_submissions");
            migrationBuilder.DropTable("course_activities");
            migrationBuilder.DropTable("course_registrations");
            migrationBuilder.DropTable("courses");
            migrationBuilder.DropTable("profile_approval_history");
            migrationBuilder.DropTable("professor_profiles");
            migrationBuilder.DropTable("student_profiles");
            migrationBuilder.DropTable("user_sessions");
            migrationBuilder.DropTable("users");
            migrationBuilder.DropTable("departments");
        }
    }
}
