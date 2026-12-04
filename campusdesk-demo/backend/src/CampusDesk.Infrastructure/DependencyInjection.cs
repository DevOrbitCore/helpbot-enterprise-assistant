using CampusDesk.Infrastructure.Data;
using CampusDesk.Infrastructure.Security;
using CampusDesk.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CampusDesk.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddCampusDeskInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<SecurityOptions>(configuration.GetSection(SecurityOptions.SectionName));
        services.Configure<LibraryStorageOptions>(configuration.GetSection(LibraryStorageOptions.SectionName));

        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required.");

        services.AddDbContext<CampusDeskDbContext>(options =>
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsAssembly(typeof(CampusDeskDbContext).Assembly.FullName)));

        services.AddSingleton<IPasswordHasherService, PasswordHasherService>();
        services.AddScoped<ISessionTokenService, SessionTokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<ICourseService, CourseService>();
        services.AddScoped<ILibraryService, LibraryService>();
        services.AddScoped<IFeeService, FeeService>();
        services.AddScoped<IExamService, ExamService>();

        return services;
    }
}
