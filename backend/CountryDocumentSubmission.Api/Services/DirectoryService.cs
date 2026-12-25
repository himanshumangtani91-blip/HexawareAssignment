using CountryDocumentSubmission.Api.Constants;
using CountryDocumentSubmission.Api.Dto;
using CountryDocumentSubmission.Api.Data.Scaffolded;
using CountryDocumentSubmission.Api.Enums;
using CountryDocumentSubmission.Api.Exceptions;
using CountryDocumentSubmission.Api.Security;
using Microsoft.EntityFrameworkCore;

namespace CountryDocumentSubmission.Api.Services;

public sealed class DirectoryService(
    AppDbContext dbContext,
    ICurrentUser currentUser) : IDirectoryService
{
    public UserProfileDto GetCurrentUserProfile() =>
        new(
            currentUser.UserId,
            currentUser.DisplayName,
            currentUser.Email,
            currentUser.CountryRoles
                .OrderBy(r => r.CountryCode)
                .ThenBy(r => r.Role)
                .Select(r => new UserRoleDto(r.CountryCode, r.Role))
                .ToList());

    public async Task<IReadOnlyList<UserProfileDto>> ListSeededUsersAsync(CancellationToken cancellationToken = default)
    {
        var users = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.IsActive)
            .Include(u => u.UserCountryRoles)
                .ThenInclude(r => r.Country)
            .Include(u => u.UserCountryRoles)
                .ThenInclude(r => r.Role)
            .OrderBy(u => u.UserKey)
            .ToListAsync(cancellationToken);

        return users
            .Select(u => new UserProfileDto(
                u.UserKey,
                u.DisplayName,
                u.Email,
                u.UserCountryRoles
                    .OrderBy(r => r.Country.Code)
                    .ThenBy(r => r.RoleId)
                    .Select(r => new UserRoleDto(r.Country.Code, (CountryRole)r.RoleId))
                    .ToList()))
            .ToList();
    }

    public async Task<IReadOnlyList<CountryDto>> ListAccessibleCountriesAsync(CancellationToken cancellationToken = default)
    {
        var accessible = currentUser.GetAccessibleCountries();
        if (accessible.Count == 0)
        {
            return [];
        }

        return await dbContext.Countries
            .AsNoTracking()
            .Where(c => accessible.Contains(c.Code))
            .OrderBy(c => c.Code)
            .Select(c => new CountryDto(c.Code, c.Name))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ReviewerDto>> ListEligibleReviewersAsync(
        string countryCode,
        CancellationToken cancellationToken = default)
    {
        var normalizedCode = countryCode.Trim().ToUpperInvariant();
        if (!currentUser.HasAnyAccessToCountry(normalizedCode))
        {
            throw new ForbiddenException(
                ErrorMessages.CountryReviewersAccessDenied(normalizedCode),
                ErrorCodes.CountryAccessDenied);
        }

        const int reviewerRoleId = (int)CountryRole.CountryReviewer;

        return await dbContext.UserCountryRoles
            .AsNoTracking()
            .Where(r => r.Country.Code == normalizedCode
                        && r.RoleId == reviewerRoleId
                        && r.User.IsActive
                        && r.UserId != currentUser.UserDbId)
            .OrderBy(r => r.User.DisplayName)
            .Select(r => new ReviewerDto(r.User.UserKey, r.User.DisplayName, r.User.Email, r.Country.Code))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RecipientDto>> ListRecipientsAsync(
        string countryCode,
        CancellationToken cancellationToken = default)
    {
        var normalizedCode = countryCode.Trim().ToUpperInvariant();
        if (!currentUser.HasAnyAccessToCountry(normalizedCode))
        {
            throw new ForbiddenException(
                ErrorMessages.CountryRecipientsAccessDenied(normalizedCode),
                ErrorCodes.CountryAccessDenied);
        }

        return await dbContext.DistributionRecipients
            .AsNoTracking()
            .Where(r => r.Country.Code == normalizedCode && r.IsActive)
            .OrderBy(r => r.Name)
            .Select(r => new RecipientDto(r.RecipientKey, r.Country.Code, r.Name, r.Department))
            .ToListAsync(cancellationToken);
    }
}
