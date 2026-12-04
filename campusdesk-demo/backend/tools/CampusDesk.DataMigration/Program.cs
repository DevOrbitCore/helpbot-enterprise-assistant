using System.Globalization;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;

namespace CampusDesk.DataMigration;

/// <summary>
/// CampusDesk SQLite-to-SQL Server Data Migration Utility.
///
/// Usage:
///   dotnet run --project tools/CampusDesk.DataMigration -- --dry-run
///   dotnet run --project tools/CampusDesk.DataMigration -- --execute
///   dotnet run --project tools/CampusDesk.DataMigration -- --verify-only
///   dotnet run --project tools/CampusDesk.DataMigration -- --execute --force-clean
///
/// Options:
///   --dry-run               Read SQLite and preview row counts + PDF file checks without writing to SQL Server.
///   --execute               Import all 18 domain tables into SQL Server in dependency order inside a transaction.
///   --verify-only           Compare SQLite vs SQL Server row counts, check FK orphans, and verify PDFs on disk.
///   --force-clean           With --execute, delete existing SQL Server rows in reverse dependency order before import.
///   --sqlite &lt;path&gt;         Path to source campusdesk_erp.db (default: data/campusdesk_erp.db).
///   --connection &lt;connStr&gt;  Target SQL Server connection string (default: ConnectionStrings:DefaultConnection).
///   --pdf-dir &lt;path&gt;        Directory containing library PDFs (default: data/library_pdfs).
/// </summary>
public static class Program
{
    private sealed record TableSpec(
        string Name,
        bool HasIdentityId,
        string[] Columns,
        HashSet<string> BoolColumns,
        HashSet<string> TimestampColumns,
        HashSet<string> DecimalColumns);

    private static readonly TableSpec[] OrderedTables =
    [
        new("departments", true,
            ["id", "code", "name", "created_at"],
            [], ["created_at"], []),

        new("users", true,
            ["id", "username", "email", "password_hash", "role", "full_name", "department_id", "is_active", "created_at", "updated_at"],
            ["is_active"], ["created_at", "updated_at"], []),

        new("user_sessions", false,
            ["token_hash", "user_id", "expires_at", "revoked_at", "created_at"],
            [], ["expires_at", "revoked_at", "created_at"], []),

        new("student_profiles", true,
            ["id", "user_id", "student_code", "photo_url", "phone", "address", "program", "academic_year", "guardian_contact", "bio", "status", "rejection_reason", "submitted_at", "reviewed_at", "reviewed_by", "created_at", "updated_at"],
            [], ["submitted_at", "reviewed_at", "created_at", "updated_at"], []),

        new("professor_profiles", true,
            ["id", "user_id", "professor_code", "photo_url", "phone", "office_location", "designation", "qualification", "specialization", "bio", "status", "rejection_reason", "submitted_at", "reviewed_at", "reviewed_by", "created_at", "updated_at"],
            [], ["submitted_at", "reviewed_at", "created_at", "updated_at"], []),

        new("profile_approval_history", true,
            ["id", "profile_type", "profile_id", "action", "actor_user_id", "reason", "created_at"],
            [], ["created_at"], []),

        new("courses", true,
            ["id", "code", "name", "description", "department_id", "professor_id", "academic_year", "duration", "learning_material", "status", "created_at", "updated_at"],
            [], ["created_at", "updated_at"], []),

        new("course_registrations", true,
            ["id", "course_id", "student_id", "status", "progress_percent", "registered_at", "completed_at"],
            [], ["registered_at", "completed_at"], []),

        new("course_activities", true,
            ["id", "course_id", "title", "instructions", "questions_json", "max_marks", "deadline", "is_published", "created_by", "created_at", "updated_at"],
            ["is_published"], ["created_at", "updated_at"], ["max_marks"]),

        new("activity_submissions", true,
            ["id", "activity_id", "student_id", "answers_json", "status", "marks_awarded", "feedback", "submitted_at", "graded_at", "graded_by"],
            [], ["submitted_at", "graded_at"], ["marks_awarded"]),

        new("library_books", true,
            ["id", "title", "description", "subject", "department_id", "file_name", "stored_path", "file_size_bytes", "mime_type", "uploaded_by", "created_at", "updated_at"],
            [], ["created_at", "updated_at"], []),

        new("fee_assignments", true,
            ["id", "student_id", "assigned_by", "title", "description", "amount", "paid_amount", "due_date", "status", "created_at", "updated_at"],
            [], ["created_at", "updated_at"], ["amount", "paid_amount"]),

        new("payment_transactions", true,
            ["id", "receipt_number", "fee_assignment_id", "student_id", "amount", "status", "payment_method_label", "is_simulated", "failure_reason", "created_at"],
            ["is_simulated"], ["created_at"], ["amount"]),

        new("examinations", true,
            ["id", "course_id", "title", "description", "instructions", "duration_minutes", "start_at", "end_at", "is_published", "results_published", "created_by", "created_at", "updated_at"],
            ["is_published", "results_published"], ["start_at", "end_at", "created_at", "updated_at"], []),

        new("exam_assignments", true,
            ["id", "exam_id", "student_id"],
            [], [], []),

        new("exam_questions", true,
            ["id", "exam_id", "order_index", "question_type", "prompt", "options_json", "correct_answer", "marks"],
            [], [], ["marks"]),

        new("exam_attempts", true,
            ["id", "exam_id", "student_id", "status", "started_at", "submitted_at", "objective_score", "subjective_score", "total_score", "max_score", "evaluated_by", "evaluated_at"],
            [], ["started_at", "submitted_at", "evaluated_at"], ["objective_score", "subjective_score", "total_score", "max_score"]),

        new("exam_answers", true,
            ["id", "attempt_id", "question_id", "answer_text", "is_correct", "marks_awarded", "feedback"],
            ["is_correct"], [], ["marks_awarded"])
    ];

    public static async Task<int> Main(string[] args)
    {
        var dryRun = args.Contains("--dry-run", StringComparer.OrdinalIgnoreCase);
        var execute = args.Contains("--execute", StringComparer.OrdinalIgnoreCase);
        var verifyOnly = args.Contains("--verify-only", StringComparer.OrdinalIgnoreCase);
        var forceClean = args.Contains("--force-clean", StringComparer.OrdinalIgnoreCase);

        if (!dryRun && !execute && !verifyOnly)
            dryRun = true;

        var config = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("src/CampusDesk.Api/appsettings.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var sqlitePath = GetArgValue(args, "--sqlite")
            ?? Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "data", "campusdesk_erp.db"));
        var pdfDir = GetArgValue(args, "--pdf-dir")
            ?? Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "data", "library_pdfs"));
        var sqlConnectionString = GetArgValue(args, "--connection")
            ?? config.GetConnectionString("DefaultConnection")
            ?? "Server=(localdb)\\MSSQLLocalDB;Database=CampusDeskDb;Trusted_Connection=True;MultipleActiveResultSets=True;TrustServerCertificate=True";

        Console.WriteLine("============================================================");
        Console.WriteLine("CampusDesk SQLite -> SQL Server Data Migration Utility");
        Console.WriteLine($"Mode      : {(verifyOnly ? "VERIFY-ONLY" : execute ? "EXECUTE" : "DRY-RUN")}");
        Console.WriteLine($"Source DB : {sqlitePath} (read-only)");
        Console.WriteLine($"PDF Dir   : {pdfDir}");
        Console.WriteLine("============================================================");

        if (!File.Exists(sqlitePath))
        {
            Console.Error.WriteLine($"ERROR: Source SQLite database not found at '{sqlitePath}'.");
            return 1;
        }

        await using var sqliteConn = new SqliteConnection($"Data Source={sqlitePath};Mode=ReadOnly");
        await sqliteConn.OpenAsync();

        var sourceCounts = new Dictionary<string, long>();
        foreach (var t in OrderedTables)
        {
            await using var cmd = sqliteConn.CreateCommand();
            cmd.CommandText = $"SELECT COUNT(*) FROM [{t.Name}]";
            sourceCounts[t.Name] = Convert.ToInt64(await cmd.ExecuteScalarAsync());
        }

        var missingPdfs = await VerifyLibraryPdfFilesAsync(sqliteConn, pdfDir);

        if (dryRun && !execute && !verifyOnly)
        {
            Console.WriteLine("\nSource SQLite Row Counts (Dry-Run Preview):");
            foreach (var t in OrderedTables)
                Console.WriteLine($"  {t.Name,-28} : {sourceCounts[t.Name],6} rows");

            Console.WriteLine($"\nLibrary PDF check: {(missingPdfs.Count == 0 ? "ALL FILES PRESENT" : $"{missingPdfs.Count} MISSING")}");
            foreach (var m in missingPdfs)
                Console.WriteLine($"  MISSING: {m}");

            Console.WriteLine("\nDry-run complete. No changes were made to SQL Server or SQLite.");
            return missingPdfs.Count == 0 ? 0 : 2;
        }

        await using var sqlConn = new SqlConnection(sqlConnectionString);
        await sqlConn.OpenAsync();

        if (execute)
        {
            var existingUsers = await CountSqlRowsAsync(sqlConn, "users", null);
            if (existingUsers > 0 && !forceClean)
            {
                Console.Error.WriteLine($"ERROR: Target SQL Server already contains {existingUsers} user(s).");
                Console.Error.WriteLine("Stopping to prevent accidental duplicate import. Pass --force-clean to replace existing target data.");
                return 3;
            }

            await using var tx = (SqlTransaction)await sqlConn.BeginTransactionAsync();
            try
            {
                if (forceClean)
                {
                    Console.WriteLine("\nCleaning target SQL Server tables in reverse dependency order...");
                    foreach (var t in OrderedTables.Reverse())
                    {
                        await using var delCmd = new SqlCommand($"DELETE FROM [{t.Name}]", sqlConn, tx);
                        await delCmd.ExecuteNonQueryAsync();
                    }
                }

                Console.WriteLine("\nImporting tables in topological dependency order...");
                foreach (var t in OrderedTables)
                {
                    var rows = await ReadSqliteTableAsync(sqliteConn, t);
                    if (rows.Count == 0)
                    {
                        Console.WriteLine($"  {t.Name,-28} : 0 rows (skipped)");
                        continue;
                    }

                    if (t.HasIdentityId)
                    {
                        await using var onCmd = new SqlCommand($"SET IDENTITY_INSERT [{t.Name}] ON", sqlConn, tx);
                        await onCmd.ExecuteNonQueryAsync();
                    }

                    try
                    {
                        var colList = string.Join(", ", t.Columns.Select(c => $"[{c}]"));
                        var paramList = string.Join(", ", t.Columns.Select((_, i) => $"@p{i}"));
                        var insertSql = $"INSERT INTO [{t.Name}] ({colList}) VALUES ({paramList})";

                        foreach (var row in rows)
                        {
                            await using var insCmd = new SqlCommand(insertSql, sqlConn, tx);
                            for (var i = 0; i < t.Columns.Length; i++)
                                insCmd.Parameters.AddWithValue($"@p{i}", row[i] ?? DBNull.Value);
                            await insCmd.ExecuteNonQueryAsync();
                        }
                    }
                    finally
                    {
                        if (t.HasIdentityId)
                        {
                            await using var offCmd = new SqlCommand($"SET IDENTITY_INSERT [{t.Name}] OFF", sqlConn, tx);
                            await offCmd.ExecuteNonQueryAsync();
                        }
                    }

                    Console.WriteLine($"  {t.Name,-28} : {rows.Count,6} rows imported");
                }

                await tx.CommitAsync();
                Console.WriteLine("\nTransaction committed successfully.");
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                Console.Error.WriteLine($"\nERROR during import (transaction rolled back): {ex.Message}");
                return 4;
            }
        }

        // Verification (runs after --execute or on --verify-only)
        Console.WriteLine("\nVerification Report (SQLite Source vs. SQL Server Target):");
        Console.WriteLine($"  {"Table",-28} | {"SQLite",8} | {"SQL Server",10} | Status");
        Console.WriteLine("  " + new string('-', 62));

        var allMatch = true;
        foreach (var t in OrderedTables)
        {
            var src = sourceCounts[t.Name];
            var dst = await CountSqlRowsAsync(sqlConn, t.Name, null);
            var ok = src == dst;
            if (!ok) allMatch = false;
            Console.WriteLine($"  {t.Name,-28} | {src,8} | {dst,10} | {(ok ? "OK" : "MISMATCH")}");
        }

        var orphanIssues = await CheckOrphansAsync(sqlConn);
        Console.WriteLine($"\nForeign-Key / Orphan Check: {(orphanIssues.Count == 0 ? "PASS (0 orphans)" : $"FAIL ({orphanIssues.Count} issues)")}");
        foreach (var issue in orphanIssues)
            Console.WriteLine($"  ORPHAN: {issue}");

        Console.WriteLine($"Library PDF Check         : {(missingPdfs.Count == 0 ? "PASS" : $"FAIL ({missingPdfs.Count} missing)")}");
        foreach (var m in missingPdfs)
            Console.WriteLine($"  MISSING PDF: {m}");

        return allMatch && orphanIssues.Count == 0 && missingPdfs.Count == 0 ? 0 : 5;
    }

    private static async Task<List<object?[]>> ReadSqliteTableAsync(SqliteConnection conn, TableSpec spec)
    {
        var results = new List<object?[]>();
        var cols = string.Join(", ", spec.Columns.Select(c => $"[{c}]"));
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT {cols} FROM [{spec.Name}]";

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var values = new object?[spec.Columns.Length];
            for (var i = 0; i < spec.Columns.Length; i++)
            {
                var col = spec.Columns[i];
                if (reader.IsDBNull(i))
                {
                    values[i] = null;
                    continue;
                }

                var raw = reader.GetValue(i);
                if (spec.BoolColumns.Contains(col))
                    values[i] = Convert.ToInt64(raw) != 0;
                else if (spec.TimestampColumns.Contains(col))
                    values[i] = ParseSqliteTimestamp(Convert.ToString(raw, CultureInfo.InvariantCulture));
                else if (spec.DecimalColumns.Contains(col))
                    values[i] = Convert.ToDecimal(raw, CultureInfo.InvariantCulture);
                else
                    values[i] = raw;
            }
            results.Add(values);
        }
        return results;
    }

    private static DateTimeOffset ParseSqliteTimestamp(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return DateTimeOffset.UtcNow;

        var normalized = raw.Trim();
        if (DateTimeOffset.TryParse(normalized, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var dto))
            return dto;

        throw new FormatException($"Unable to parse SQLite timestamp '{raw}'.");
    }

    private static async Task<long> CountSqlRowsAsync(SqlConnection conn, string table, SqlTransaction? tx)
    {
        await using var cmd = new SqlCommand($"SELECT COUNT(*) FROM [{table}]", conn, tx);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync());
    }

    private static async Task<List<string>> VerifyLibraryPdfFilesAsync(SqliteConnection conn, string pdfDir)
    {
        var missing = new List<string>();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, title, stored_path FROM library_books";
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var stored = Path.GetFileName(reader.GetString(2));
            var full = Path.Combine(pdfDir, stored);
            if (!File.Exists(full))
                missing.Add($"Book #{reader.GetInt64(0)} ({reader.GetString(1)}): {full}");
        }
        return missing;
    }

    private static async Task<List<string>> CheckOrphansAsync(SqlConnection conn)
    {
        var checks = new (string Label, string Sql)[]
        {
            ("courses -> professor", "SELECT COUNT(*) FROM courses c LEFT JOIN users u ON u.id = c.professor_id WHERE u.id IS NULL"),
            ("course_registrations -> course/student", "SELECT COUNT(*) FROM course_registrations r LEFT JOIN courses c ON c.id = r.course_id LEFT JOIN users u ON u.id = r.student_id WHERE c.id IS NULL OR u.id IS NULL"),
            ("fee_assignments -> student", "SELECT COUNT(*) FROM fee_assignments f LEFT JOIN users u ON u.id = f.student_id WHERE u.id IS NULL"),
            ("payment_transactions -> fee_assignment", "SELECT COUNT(*) FROM payment_transactions t LEFT JOIN fee_assignments f ON f.id = t.fee_assignment_id WHERE f.id IS NULL"),
            ("exam_questions -> examination", "SELECT COUNT(*) FROM exam_questions q LEFT JOIN examinations e ON e.id = q.exam_id WHERE e.id IS NULL"),
            ("exam_attempts -> examination/student", "SELECT COUNT(*) FROM exam_attempts a LEFT JOIN examinations e ON e.id = a.exam_id LEFT JOIN users u ON u.id = a.student_id WHERE e.id IS NULL OR u.id IS NULL")
        };

        var issues = new List<string>();
        foreach (var (label, sql) in checks)
        {
            await using var cmd = new SqlCommand(sql, conn);
            var cnt = Convert.ToInt64(await cmd.ExecuteScalarAsync());
            if (cnt > 0) issues.Add($"{label}: {cnt} orphan row(s)");
        }
        return issues;
    }

    private static string? GetArgValue(string[] args, string flag)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        }
        return null;
    }
}
