using System;
using System.Collections.Generic;

namespace CountryDocumentSubmission.Api.Data.Scaffolded.Entities;

public partial class WorkflowStep
{
    public int WorkflowStepId { get; set; }

    public int SubmissionId { get; set; }

    public int StepOrder { get; set; }

    public int StepType { get; set; }

    public int? AssignedReviewerId { get; set; }

    public int? CurrentSnapshotId { get; set; }

    public int? ApprovedSnapshotId { get; set; }

    public int? RecipientId { get; set; }

    public int? CompletedByUserId { get; set; }

    public DateTimeOffset? CompletedAtUtc { get; set; }

    public string? Notes { get; set; }

    public virtual DocumentSnapshot? ApprovedSnapshot { get; set; }

    public virtual User? AssignedReviewer { get; set; }

    public virtual User? CompletedByUser { get; set; }

    public virtual DocumentSnapshot? CurrentSnapshot { get; set; }

    public virtual DistributionRecipient? Recipient { get; set; }

    public virtual Submission Submission { get; set; } = null!;
}
