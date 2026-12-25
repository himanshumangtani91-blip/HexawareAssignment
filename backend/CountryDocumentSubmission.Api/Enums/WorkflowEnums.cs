namespace CountryDocumentSubmission.Api.Enums;

/// <summary>
/// Country-scoped RBAC roles stored as INTEGER in <c>UserCountryRoles.Role</c> and <c>AuditEntries.ActorRole</c>.
/// </summary>
public enum CountryRole
{
    CountryEditor = 1,
    CountryReviewer = 2
}

/// <summary>
/// Overall submission lifecycle status stored as INTEGER in <c>Submissions.Status</c>.
/// </summary>
public enum SubmissionStatus
{
    Draft = 1,
    InReview = 2,
    ReturnedForRevision = 3,
    Approved = 4,
    Completed = 5
}

/// <summary>
/// Fixed two-step workflow step types stored as INTEGER in <c>WorkflowSteps.StepType</c>.
/// </summary>
public enum WorkflowStepType
{
    CountryDecision = 1,
    CountryDistribution = 2
}

/// <summary>
/// Document snapshot lifecycle & review outcome stored as INT in <c>DocumentSnapshots.Outcome</c>.
/// </summary>
public enum DecisionOutcome
{
    Draft = 0,
    Pending = 1,
    Approved = 2,
    Returned = 3
}

/// <summary>
/// Workflow audit trail event types stored as INTEGER in <c>AuditEntries.EventType</c>.
/// </summary>
public enum AuditEventType
{
    SubmissionCreated = 1,
    DocumentUploaded = 2,
    DecisionSubmitted = 3,
    DecisionResubmitted = 4,
    DecisionApproved = 5,
    DecisionReturned = 6,
    DistributionCompleted = 7
}
