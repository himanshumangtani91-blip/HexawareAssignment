using CountryDocumentSubmission.Api.Enums;

namespace CountryDocumentSubmission.Api.Constants;

/// <summary>
/// Centralized human-readable exception and validation messages.
/// Fixed strings use <c>const</c>; parameterized messages use type-safe static helper methods.
/// </summary>
public static class ErrorMessages
{
    // Concurrency & upload validation
    public const string ConcurrencyConflict =
        "The submission was modified by another request. Reload the latest state and retry.";
    public const string FileRequired =
        "A document file must be provided in the 'file' form field.";
    public const string FileNameRequired =
        "Document file name is required.";
    public const string EmptyFile =
        "Uploaded document cannot be empty.";
    public const string InvalidStorageKey =
        "Invalid storage key.";
    public const string WorkingDocumentMissing =
        "Working document file could not be found in storage.";
    public const string RequestedDocumentMissing =
        "Requested document file could not be found in storage.";

    // Workflow & review rules
    public const string DocumentRequiredForDecision =
        "A document must be uploaded before submitting the Country Decision step.";
    public const string SelfReviewNotAllowed =
        "The submitting Country Editor cannot assign themselves as the Country Reviewer.";
    public const string OnlyAssignedReviewerMayApprove =
        "Only the assigned Country Reviewer may approve this submission.";
    public const string OnlyAssignedReviewerMayReturn =
        "Only the assigned Country Reviewer may return this submission.";
    public const string SnapshotMissing =
        "No active document snapshot found for review.";
    public const string SnapshotAlreadyReviewed =
        "The active snapshot has already been reviewed.";
    public const string CommentsRequired =
        "Revision comments are required when returning a submission.";
    public const string DistributionAlreadyCompleted =
        "Country Distribution has already been completed.";
    public const string DecisionNotApproved =
        "Country Distribution can only be completed after the Country Decision step has been approved.";
    public const string NoApprovedDocument =
        "Submission does not have an approved document yet.";

    // Parameterized messages
    public static string CountryNotFound(string countryCode) =>
        $"Country '{countryCode}' does not exist.";

    public static string SubmissionNotFound(int submissionId) =>
        $"Submission '{submissionId}' was not found.";

    public static string SnapshotNotFound(int submissionId, int versionNumber) =>
        $"Document snapshot version {versionNumber} was not found for submission '{submissionId}'.";

    public static string CountryAccessDenied(string countryCode) =>
        $"You are not authorized to access submissions for country '{countryCode}'.";

    public static string CountryListAccessDenied(string countryCode) =>
        $"You do not have access to submissions for country '{countryCode}'.";

    public static string CountryReviewersAccessDenied(string countryCode) =>
        $"You are not authorized to view reviewers for country '{countryCode}'.";

    public static string CountryRecipientsAccessDenied(string countryCode) =>
        $"You are not authorized to view distribution recipients for country '{countryCode}'.";

    public static string OnlyEditorsMayCreate(string countryCode) =>
        $"Only Country Editors authorized for '{countryCode}' may create submissions.";

    public static string OnlyEditorsMayUpload(string countryCode) =>
        $"Only Country Editors authorized for '{countryCode}' may upload documents.";

    public static string OnlyEditorsMaySubmitDecision(string countryCode) =>
        $"Only Country Editors authorized for '{countryCode}' may submit the Country Decision step.";

    public static string OnlyEditorsMayDistribute(string countryCode) =>
        $"Only Country Editors authorized for '{countryCode}' may complete Country Distribution.";

    public static string OnlyReviewersMayApprove(string countryCode) =>
        $"Only Country Reviewers authorized for '{countryCode}' may approve this submission.";

    public static string OnlyReviewersMayReturn(string countryCode) =>
        $"Only Country Reviewers authorized for '{countryCode}' may return this submission.";

    public static string DocumentLocked(SubmissionStatus currentStatus) =>
        $"Documents can only be uploaded when a submission is in Draft or ReturnedForRevision status (current status: {currentStatus}).";

    public static string CannotSubmitInStatus(SubmissionStatus currentStatus) =>
        $"Country Decision can only be submitted from Draft or ReturnedForRevision status (current status: {currentStatus}).";

    public static string CannotApproveInStatus(SubmissionStatus currentStatus) =>
        $"Country Decision cannot be approved in current status '{currentStatus}'.";

    public static string CannotReturnInStatus(SubmissionStatus currentStatus) =>
        $"Country Decision cannot be returned in current status '{currentStatus}'.";

    public static string IneligibleReviewer(string reviewerKey, string countryCode) =>
        $"User '{reviewerKey}' is not an eligible Country Reviewer for '{countryCode}'.";

    public static string IneligibleRecipient(string recipientKey, string countryCode) =>
        $"Recipient '{recipientKey}' is not an eligible distribution recipient for '{countryCode}'.";

    public static string FileTooLarge(long maxBytes) =>
        $"Document exceeds the maximum allowed size of {maxBytes} bytes.";

    public static string UnsupportedFileType(string extension, IEnumerable<string> allowedExtensions) =>
        $"Unsupported file type '{extension}'. Allowed extensions: {string.Join(", ", allowedExtensions)}.";
}
