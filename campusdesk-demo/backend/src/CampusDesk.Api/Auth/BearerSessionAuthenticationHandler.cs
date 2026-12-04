using System.Security.Claims;
using System.Text.Encodings.Web;
using CampusDesk.Infrastructure.Security;
using CampusDesk.Models.Dtos;
using CampusDesk.Models.Exceptions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace CampusDesk.Api.Auth;

public sealed class BearerSessionAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "BearerSession";
    public const string UserItemKey = "CampusDesk.CurrentUser";
    public const string RawTokenItemKey = "CampusDesk.RawToken";

    private readonly ISessionTokenService _sessions;

    public BearerSessionAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        ISessionTokenService sessions)
        : base(options, logger, encoder)
    {
        _sessions = sessions;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var rawToken = ExtractToken(Request);
        if (string.IsNullOrWhiteSpace(rawToken))
            return AuthenticateResult.NoResult();

        try
        {
            var user = await _sessions.ValidateSessionAsync(rawToken, Context.RequestAborted);
            Context.Items[UserItemKey] = user;
            Context.Items[RawTokenItemKey] = rawToken;

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new(ClaimTypes.Name, user.Username),
                new(ClaimTypes.Email, user.Email),
                new(ClaimTypes.Role, user.Role)
            };

            var identity = new ClaimsIdentity(claims, SchemeName);
            var principal = new ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(principal, SchemeName);
            return AuthenticateResult.Success(ticket);
        }
        catch (AppException ex)
        {
            Context.Items["CampusDesk.AuthErrorStatus"] = ex.StatusCode;
            Context.Items["CampusDesk.AuthErrorDetail"] = ex.Message;
            return AuthenticateResult.Fail(ex.Message);
        }
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var status = Context.Items.TryGetValue("CampusDesk.AuthErrorStatus", out var s) && s is int code ? code : 401;
        var detail = Context.Items.TryGetValue("CampusDesk.AuthErrorDetail", out var d) && d is string msg
            ? msg
            : "Authentication required.";

        Response.StatusCode = status;
        Response.ContentType = "application/json";
        await Response.WriteAsJsonAsync(new { detail });
    }

    protected override async Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = 403;
        Response.ContentType = "application/json";
        await Response.WriteAsJsonAsync(new { detail = "Access denied for your role." });
    }

    private static string? ExtractToken(HttpRequest request)
    {
        var header = request.Headers.Authorization.ToString();
        if (!string.IsNullOrEmpty(header) && header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return header[7..].Trim();

        if (request.Query.TryGetValue("token", out var qToken) && !string.IsNullOrWhiteSpace(qToken))
            return qToken.ToString().Trim();

        return null;
    }
}

public static class HttpContextUserExtensions
{
    public static AuthenticatedUserDto GetCurrentUser(this HttpContext context)
        => context.Items[BearerSessionAuthenticationHandler.UserItemKey] as AuthenticatedUserDto
           ?? throw new UnauthorizedException("Authentication required.");

    public static string GetRawToken(this HttpContext context)
        => context.Items[BearerSessionAuthenticationHandler.RawTokenItemKey] as string ?? string.Empty;
}
