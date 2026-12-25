namespace CountryDocumentSubmission.Api.Constants;

/// <summary>
/// Centralized machine-readable error codes returned in RFC 7807 <c>ProblemDetails.Title</c>.
/// </summary>
public static class ErrorCodes
{
    // Default domain & infrastructure codes
    public const string NotFound = "not_found";
    public const string Forbidden = "forbidden";
    public const string InvalidState = "invalid_state";
    public const string ValidationFailed = "validation_failed";
    public const string ConcurrencyConflict = "concurrency_conflict";

    // Authorization
    public const string CountryAccessDenied = "country_access_denied";
    public const string InsufficientCountryRole = "insufficient_country_role";
    public const string NotAssignedReviewer = "not_assigned_reviewer";

    // Submission & workflow rules
    public const string InvalidCountry = "invalid_country";
    public const string InvalidWorkflowTransition = "invalid_workflow_transition";
    public const string DocumentRequired = "document_required";
    public const string DocumentLocked = "document_locked";
    public const string SelfReviewNotAllowed = "self_review_not_allowed";
    public const string IneligibleReviewer = "ineligible_reviewer";
    public const string IneligibleRecipient = "ineligible_recipient";
    public const string CommentsRequired = "comments_required";
    public const string SnapshotMissing = "snapshot_missing";
    public const string SnapshotAlreadyReviewed = "snapshot_already_reviewed";
    public const string NotApproved = "not_approved";
    public const string AlreadyCompleted = "already_completed";

    // File upload & storage
    public const string FileRequired = "file_required";
    public const string InvalidFileName = "invalid_file_name";
    public const string EmptyFile = "empty_file";
    public const string FileTooLarge = "file_too_large";
    public const string UnsupportedFileType = "unsupported_file_type";
    public const string DocumentMissing = "document_missing";
    public const string InvalidStorageKey = "invalid_storage_key";
}
