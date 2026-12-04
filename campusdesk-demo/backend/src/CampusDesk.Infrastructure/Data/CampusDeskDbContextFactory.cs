using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CampusDesk.Infrastructure.Data;

/// <summary>
/// Design-time factory for `dotnet ef` CLI commands when run against CampusDesk.Infrastructure.
/// </summary>
public sealed class CampusDeskDbContextFactory : IDesignTimeDbContextFactory<CampusDeskDbContext>
{
    public CampusDeskDbContext CreateDbContext(string[] args)
    {
        var connStr = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Server=(localdb)\\MSSQLLocalDB;Database=CampusDeskDb;Trusted_Connection=True;MultipleActiveResultSets=True;TrustServerCertificate=True";

        var optionsBuilder = new DbContextOptionsBuilder<CampusDeskDbContext>();
        optionsBuilder.UseSqlServer(connStr);
        return new CampusDeskDbContext(optionsBuilder.Options);
    }
}
