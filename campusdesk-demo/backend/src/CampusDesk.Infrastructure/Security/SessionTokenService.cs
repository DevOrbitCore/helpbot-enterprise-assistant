using System.Security.Cryptography;
using System.Text;
using CampusDesk.Infrastructure.Data;
using CampusDesk.Models.Dtos;
using CampusDesk.Models.Entities;
using CampusDesk.Models.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CampusDesk.Infrastructure.Security;

public interface ISessionTokenService
{
    string HashToken(string rawToken);
    Task<string> CreateSessionAsync(int userId, CancellationToken ct = default);
    Task RevokeSessionAsync(string rawToken, CancellationToken ct = default);
    Task<AuthenticatedUserDto> ValidateSessionAsync(string rawToken, CancellationToken ct = default);
}

public sealed class SessionTokenService : ISessionTokenService
{
    private readonly CampusDeskDbContext _db;
    private readonly SecurityOptions _options;

    public SessionTokenService(CampusDeskDbContext db, IOptions<SecurityOptions> options)
    {
        _db = db;
        _options = options.Value;
    }

    public string HashToken(string rawToken)
    {
        var secret = string.IsNullOrWhiteSpace(_options.SecretKey)
            ? throw new InvalidOperationException("Security:SecretKey is not configured.")
            : _options.SecretKey;
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public async Task<string> CreateSessionAsync(int userId, CancellationToken ct = default)
    {
        var randomBytes = RandomNumberGenerator.GetBytes(36);
        var rawToken = Convert.ToBase64String(randomBytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        var tokenHash = HashToken(rawToken);
        var now = DateTimeOffset.UtcNow;
        var session = new UserSession
        {
            TokenHash = tokenHash,
            UserId = userId,
            ExpiresAt = now.AddHours(_options.TokenTtlHours > 0 ? _options.TokenTtlHours : 24),
            CreatedAt = now
        };

        _db.UserSessions.Add(session);
        await _db.SaveChangesAsync(ct);
        return rawToken;
    }

    public async Task RevokeSessionAsync(string rawToken, CancellationToken ct = default)
    {
        var tokenHash = HashToken(rawToken);
        var session = await _db.UserSessions.FirstOrDefaultAsync(s => s.TokenHash == tokenHash && s.RevokedAt == null, ct);
        if (session is not null)
        {
            session.RevokedAt = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task<AuthenticatedUserDto> ValidateSessionAsync(string rawToken, CancellationToken ct = default)
    {
        var tokenHash = HashToken(rawToken);
        var session = await _db.UserSessions
            .AsNoTracking()
            .Include(s => s.User)
                .ThenInclude(u => u.Department)
            .FirstOrDefaultAsync(s => s.TokenHash == tokenHash, ct);

        if (session is null || session.RevokedAt is not null)
            throw new UnauthorizedException("Invalid or expired session.");

        if (session.ExpiresAt < DateTimeOffset.UtcNow)
            throw new UnauthorizedException("Session has expired. Please sign in again.");

        if (!session.User.IsActive)
            throw new ForbiddenException("User account is deactivated.");

        return new AuthenticatedUserDto
        {
            Id = session.User.Id,
            Username = session.User.Username,
            Email = session.User.Email,
            Role = session.User.Role,
            FullName = session.User.FullName,
            DepartmentId = session.User.DepartmentId,
            DepartmentName = session.User.Department?.Name,
            DepartmentCode = session.User.Department?.Code,
            IsActive = session.User.IsActive
        };
    }
}
