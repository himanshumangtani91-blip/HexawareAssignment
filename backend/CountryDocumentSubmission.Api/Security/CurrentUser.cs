using System.Security.Claims;
using CountryDocumentSubmission.Api.Enums;

namespace CountryDocumentSubmission.Api.Security;

public sealed record CountryRoleAssignment(string CountryCode, CountryRole Role);

public interface ICurrentUser
{
    bool IsAuthenticated { get; }
    int UserDbId { get; }
    string UserId { get; }
    string DisplayName { get; }
    string Email { get; }
    IReadOnlyList<CountryRoleAssignment> CountryRoles { get; }

    bool HasRole(string countryCode, CountryRole role);
    bool HasAnyAccessToCountry(string countryCode);
    IReadOnlySet<string> GetAccessibleCountries();
}

public sealed class HttpContextCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public const string UserDbIdClaimType = "user_db_id";
    public const string CountryRoleClaimType = "country_role";

    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public int UserDbId =>
        int.TryParse(Principal?.FindFirstValue(UserDbIdClaimType), out var dbId)
            ? dbId
            : throw new InvalidOperationException("No authenticated user database ID in the current request context.");

    public string UserId =>
        Principal?.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("No authenticated user in the current request context.");

    public string DisplayName =>
        Principal?.FindFirstValue(ClaimTypes.Name) ?? UserId;

    public string Email =>
        Principal?.FindFirstValue(ClaimTypes.Email) ?? string.Empty;

    public IReadOnlyList<CountryRoleAssignment> CountryRoles
    {
        get
        {
            if (Principal is null)
            {
                return [];
            }

            var roles = new List<CountryRoleAssignment>();
            foreach (var claim in Principal.FindAll(CountryRoleClaimType))
            {
                var parts = claim.Value.Split(':', 2, StringSplitOptions.TrimEntries);
                if (parts.Length == 2 && Enum.TryParse<CountryRole>(parts[1], ignoreCase: true, out var role))
                {
                    roles.Add(new CountryRoleAssignment(parts[0].ToUpperInvariant(), role));
                }
            }

            return roles;
        }
    }

    public bool HasRole(string countryCode, CountryRole role) =>
        CountryRoles.Any(r =>
            string.Equals(r.CountryCode, countryCode, StringComparison.OrdinalIgnoreCase) &&
            r.Role == role);

    public bool HasAnyAccessToCountry(string countryCode) =>
        CountryRoles.Any(r =>
            string.Equals(r.CountryCode, countryCode, StringComparison.OrdinalIgnoreCase));

    public IReadOnlySet<string> GetAccessibleCountries() =>
        CountryRoles.Select(r => r.CountryCode).ToHashSet(StringComparer.OrdinalIgnoreCase);
}
