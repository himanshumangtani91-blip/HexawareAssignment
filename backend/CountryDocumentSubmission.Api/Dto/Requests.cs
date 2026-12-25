using System.ComponentModel.DataAnnotations;

namespace CountryDocumentSubmission.Api.Dto;

public sealed record CreateSubmissionRequest
{
    [Required]
    [StringLength(10, MinimumLength = 2)]
    public required string CountryCode { get; init; }

    [Required]
    [StringLength(200, MinimumLength = 3)]
    public required string Title { get; init; }

    [StringLength(2000)]
    public string? Description { get; init; }
}

public sealed record SubmitDecisionRequest
{
    [Required]
    [StringLength(64, MinimumLength = 1)]
    public required string ReviewerId { get; init; }

    [StringLength(2000)]
    public string? Notes { get; init; }
}

public sealed record ApproveDecisionRequest
{
    [StringLength(2000)]
    public string? Comments { get; init; }
}

public sealed record ReturnDecisionRequest
{
    [Required]
    [StringLength(2000, MinimumLength = 3)]
    public required string Comments { get; init; }
}

public sealed record CompleteDistributionRequest
{
    [Required]
    [StringLength(64, MinimumLength = 1)]
    public required string RecipientId { get; init; }

    [StringLength(2000)]
    public string? Notes { get; init; }
}
