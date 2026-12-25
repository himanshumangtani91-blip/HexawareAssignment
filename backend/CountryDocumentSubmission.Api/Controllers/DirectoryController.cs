using CountryDocumentSubmission.Api.Dto;
using CountryDocumentSubmission.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CountryDocumentSubmission.Api.Controllers;

[ApiController]
[Route("api")]
public sealed class DirectoryController(IDirectoryService directoryService) : ControllerBase
{
    /// <summary>
    /// Local development helper returning seeded fictional user IDs and their country-scoped roles
    /// so reviewers can easily test different personas via the X-User-Id header.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("directory/users")]
    [ProducesResponseType(typeof(IReadOnlyList<UserProfileDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UserProfileDto>>> ListSeededUsers(CancellationToken cancellationToken)
    {
        var users = await directoryService.ListSeededUsersAsync(cancellationToken);
        return Ok(users);
    }

    /// <summary>Returns the currently authenticated user's profile and country-scoped roles.</summary>
    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    public ActionResult<UserProfileDto> GetCurrentUser()
    {
        return Ok(directoryService.GetCurrentUserProfile());
    }

    /// <summary>Lists countries the currently authenticated user has access to.</summary>
    [Authorize]
    [HttpGet("countries")]
    [ProducesResponseType(typeof(IReadOnlyList<CountryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CountryDto>>> ListCountries(CancellationToken cancellationToken)
    {
        var countries = await directoryService.ListAccessibleCountriesAsync(cancellationToken);
        return Ok(countries);
    }

    /// <summary>Lists eligible Country Reviewers for a given country (excluding the caller).</summary>
    [Authorize]
    [HttpGet("countries/{countryCode}/reviewers")]
    [ProducesResponseType(typeof(IReadOnlyList<ReviewerDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<ReviewerDto>>> ListReviewers(
        string countryCode,
        CancellationToken cancellationToken)
    {
        var reviewers = await directoryService.ListEligibleReviewersAsync(countryCode, cancellationToken);
        return Ok(reviewers);
    }

    /// <summary>Lists eligible distribution recipients for a given country.</summary>
    [Authorize]
    [HttpGet("countries/{countryCode}/recipients")]
    [ProducesResponseType(typeof(IReadOnlyList<RecipientDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<RecipientDto>>> ListRecipients(
        string countryCode,
        CancellationToken cancellationToken)
    {
        var recipients = await directoryService.ListRecipientsAsync(countryCode, cancellationToken);
        return Ok(recipients);
    }
}
