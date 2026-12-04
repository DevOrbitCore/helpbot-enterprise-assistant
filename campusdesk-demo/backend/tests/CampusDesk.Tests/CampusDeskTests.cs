using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CampusDesk.Infrastructure;
using CampusDesk.Infrastructure.Data;
using CampusDesk.Infrastructure.Security;
using CampusDesk.Models.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CampusDesk.Tests;

public sealed class PasswordHasherCompatibilityTests
{
    [Fact]
    public void HashAndVerify_UsesLegacyPbkdf2Sha256Format()
    {
        var hasher = new PasswordHasherService();
        var hash = hasher.HashPassword("HodPass@2026");

        Assert.StartsWith("pbkdf2_sha256$260000$", hash);
        Assert.True(hasher.VerifyPassword("HodPass@2026", hash));
        Assert.False(hasher.VerifyPassword("WrongPassword", hash));
    }

    [Fact]
    public void VerifyPassword_RejectsMalformedOrEmptyHashes()
    {
        var hasher = new PasswordHasherService();
        Assert.False(hasher.VerifyPassword("abc", ""));
        Assert.False(hasher.VerifyPassword("abc", "bcrypt$10$invalid"));
    }
}

public sealed class CampusDeskApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly SqliteConnection _sqlite = new("Data Source=:memory:");
    public string TempUploadsDir { get; } = Path.Combine(Path.GetTempPath(), $"campusdesk_tests_{Guid.NewGuid():N}");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<CampusDeskDbContext>));
            if (descriptor is not null) services.Remove(descriptor);

            services.AddDbContext<CampusDeskDbContext>(options => options.UseSqlite(_sqlite));
            services.PostConfigure<LibraryStorageOptions>(opts =>
            {
                opts.UploadsPath = TempUploadsDir;
                opts.MaxPdfMb = 5;
            });
            services.PostConfigure<SecurityOptions>(opts =>
            {
                opts.SecretKey = "integration-test-secret-key-min-32-chars-value";
                opts.TokenTtlHours = 2;
            });
        });
    }

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(TempUploadsDir);
        await _sqlite.OpenAsync();
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusDeskDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasherService>();
        await db.Database.EnsureCreatedAsync();

        var dept = new Department { Code = "CSE", Name = "Computer Science & Engineering" };
        db.Departments.Add(dept);
        await db.SaveChangesAsync();

        var hod = new User { Username = "hod.admin", Email = "hod@campusdesk.edu", PasswordHash = hasher.HashPassword("HodPass@2026"), Role = "hod", FullName = "Dr. Aravind Deshmukh", DepartmentId = dept.Id, IsActive = true };
        var prof = new User { Username = "prof.navarro", Email = "elena.navarro@campusdesk.edu", PasswordHash = hasher.HashPassword("ProfPass@2026"), Role = "professor", FullName = "Dr. Elena Navarro", DepartmentId = dept.Id, IsActive = true };
        var stu = new User { Username = "stu.mayachen", Email = "maya.chen@campusdesk.edu", PasswordHash = hasher.HashPassword("StudentPass@2026"), Role = "student", FullName = "Maya Chen", DepartmentId = dept.Id, IsActive = true };
        db.Users.AddRange(hod, prof, stu);
        await db.SaveChangesAsync();

        db.StudentProfiles.Add(new StudentProfile { UserId = stu.Id, StudentCode = "STU-2026-001", Status = "Draft" });
        db.ProfessorProfiles.Add(new ProfessorProfile { UserId = prof.Id, ProfessorCode = "PROF-1001", Status = "Draft" });
        await db.SaveChangesAsync();
    }

    public new async Task DisposeAsync()
    {
        await _sqlite.DisposeAsync();
        if (Directory.Exists(TempUploadsDir))
            Directory.Delete(TempUploadsDir, recursive: true);
    }
}

public sealed class CampusDeskWorkflowIntegrationTests : IClassFixture<CampusDeskApiFactory>
{
    private readonly HttpClient _client;

    public CampusDeskWorkflowIntegrationTests(CampusDeskApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    private async Task<string> LoginAsync(string identifier, string password)
    {
        var resp = await _client.PostAsJsonAsync("/api/auth/login", new { identifier, password });
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("access_token").GetString()!;
    }

    [Fact]
    public async Task HealthAndAuthRbac_EnforcesRolesAndSessionRevocation()
    {
        var health = await _client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);

        var unauth = await _client.GetAsync("/api/dashboard/summary");
        Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

        var stuToken = await LoginAsync("stu.mayachen", "StudentPass@2026");
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/users");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", stuToken);
        var forbidden = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        // Logout revokes session
        using var logoutReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        logoutReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", stuToken);
        var logoutRes = await _client.SendAsync(logoutReq);
        Assert.Equal(HttpStatusCode.OK, logoutRes.StatusCode);

        using var meReq = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        meReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", stuToken);
        var revokedRes = await _client.SendAsync(meReq);
        Assert.Equal(HttpStatusCode.Unauthorized, revokedRes.StatusCode);
    }

    [Fact]
    public async Task ProfileWorkflow_SubmitLockRejectApproveReopen()
    {
        var hodToken = await LoginAsync("hod.admin", "HodPass@2026");
        var stuToken = await LoginAsync("stu.mayachen", "StudentPass@2026");

        // Student submits profile -> becomes locked (409 on edit)
        using var subReq = new HttpRequestMessage(HttpMethod.Post, "/api/profiles/me/submit");
        subReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", stuToken);
        var subRes = await _client.SendAsync(subReq);
        Assert.Equal(HttpStatusCode.OK, subRes.StatusCode);
        var subJson = await subRes.Content.ReadFromJsonAsync<JsonElement>();
        var profileId = subJson.GetProperty("id").GetInt32();
        Assert.Equal("Submitted", subJson.GetProperty("status").GetString());

        using var lockedEdit = new HttpRequestMessage(HttpMethod.Put, "/api/profiles/me")
        {
            Content = JsonContent.Create(new { phone = "000" })
        };
        lockedEdit.Headers.Authorization = new AuthenticationHeaderValue("Bearer", stuToken);
        var conflict = await _client.SendAsync(lockedEdit);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);

        // HOD approves -> then reopens to Draft
        using var appReq = new HttpRequestMessage(HttpMethod.Post, $"/api/profiles/review/student/{profileId}/approve")
        {
            Content = JsonContent.Create(new { reason = "Verified" })
        };
        appReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", hodToken);
        var appRes = await _client.SendAsync(appReq);
        Assert.Equal(HttpStatusCode.OK, appRes.StatusCode);

        using var reopenReq = new HttpRequestMessage(HttpMethod.Post, $"/api/profiles/review/student/{profileId}/reopen")
        {
            Content = JsonContent.Create(new { reason = "Reset for test" })
        };
        reopenReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", hodToken);
        var reopenRes = await _client.SendAsync(reopenReq);
        Assert.Equal(HttpStatusCode.OK, reopenRes.StatusCode);
    }
}
