namespace CountryDocumentSubmission.Api.Constants;

/// <summary>
/// Display status names derived for individual workflow steps from <c>SubmissionStatus</c>.
/// </summary>
public static class StepStatusNames
{
    public const string NotStarted = "NotStarted";
    public const string InReview = "InReview";
    public const string Returned = "Returned";
    public const string Approved = "Approved";
    public const string Completed = "Completed";
}
