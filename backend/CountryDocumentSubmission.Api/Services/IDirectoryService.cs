using CountryDocumentSubmission.Api.Dto;

namespace CountryDocumentSubmission.Api.Services;

public interface IDirectoryService
{
    UserProfileDto GetCurrentUserProfile();
    Task<IReadOnlyList<UserProfileDto>> ListSeededUsersAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CountryDto>> ListAccessibleCountriesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ReviewerDto>> ListEligibleReviewersAsync(string countryCode, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RecipientDto>> ListRecipientsAsync(string countryCode, CancellationToken cancellationToken = default);
}
