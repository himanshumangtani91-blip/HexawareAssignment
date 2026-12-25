using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using CountryDocumentSubmission.Api.Data.Scaffolded;
using CountryDocumentSubmission.Api.Enums;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CountryDocumentSubmission.Api.Security;

public sealed class DevHeaderAuthenticationOptions : AuthenticationSchemeOptions
{
    public const string SectionName = "Authentication";
    public string UserIdHeaderName { get; set; } = DevHeaderAuthenticationHandler.UserIdHeaderName;
}

/// <summary>
/// Simplified local-development authentication handler.
/// Authenticates requests via the configured user header (default <c>X-User-Id</c>, matching <c>Users.UserKey</c>)
/// and loads the user's integer primary key (<c>Users.UserId</c>) and country-scoped role claims from <c>UserCountryRoles</c> + <c>Roles</c>.
/// </summary>
public sealed class DevHeaderAuthenticationHandler(
    IOptionsMonitor<DevHeaderAuthenticationOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    AppDbContext dbContext)
    : AuthenticationHandler<DevHeaderAuthenticationOptions>(options, logger, encoder)
{
    public const string SchemeName = "DevHeader";
    public const string UserIdHeaderName = "X-User-Id";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var headerName = string.IsNullOrWhiteSpace(Options.UserIdHeaderName)
            ? UserIdHeaderName
            : Options.UserIdHeaderName;

        if (!Request.Headers.TryGetValue(headerName, out var headerValues))
        {
            return AuthenticateResult.NoResult();
        }

        var userKey = headerValues.FirstOrDefault()?.Trim();
        if (string.IsNullOrWhiteSpace(userKey))
        {
            return AuthenticateResult.Fail($"Header '{headerName}' cannot be empty.");
        }

        var user = await dbContext.Users
            .AsNoTracking()
            .Include(u => u.UserCountryRoles)
                .ThenInclude(r => r.Country)
            .Include(u => u.UserCountryRoles)
                .ThenInclude(r => r.Role)
            .FirstOrDefaultAsync(u => u.UserKey == userKey && u.IsActive, Context.RequestAborted);

        if (user is null)
        {
            return AuthenticateResult.Fail($"Unknown or inactive user '{userKey}'.");
        }

        var claims = new List<Claim>
        {
            new(HttpContextCurrentUser.UserDbIdClaimType, user.UserId.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.NameIdentifier, user.UserKey),
            new(ClaimTypes.Name, user.DisplayName),
            new(ClaimTypes.Email, user.Email)
        };

        foreach (var assignment in user.UserCountryRoles)
        {
            var role = (CountryRole)assignment.RoleId;
            claims.Add(new Claim(
                HttpContextCurrentUser.CountryRoleClaimType,
                $"{assignment.Country.Code.ToUpperInvariant()}:{role}"));
        }

        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);

        return AuthenticateResult.Success(ticket);
    }
}
