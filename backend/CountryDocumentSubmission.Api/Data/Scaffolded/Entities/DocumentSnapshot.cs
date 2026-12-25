using System;
using System.Collections.Generic;

namespace CountryDocumentSubmission.Api.Data.Scaffolded.Entities;

public partial class DocumentSnapshot
{
    public int DocumentSnapshotId { get; set; }

    public int SubmissionId { get; set; }

    public int? VersionNumber { get; set; }

    public string FileName { get; set; } = null!;

    public string ContentType { get; set; } = null!;

    public int SizeBytes { get; set; }

    public string Sha256Hash { get; set; } = null!;

    public string StorageKey { get; set; } = null!;

    public int SubmittedByUserId { get; set; }

    public DateTimeOffset SubmittedAtUtc { get; set; }

    public string? SubmissionNotes { get; set; }

    public int? AssignedReviewerId { get; set; }

    public int Outcome { get; set; }

    public int? ReviewedByUserId { get; set; }

    public DateTimeOffset? ReviewedAtUtc { get; set; }

    public string? ReviewComments { get; set; }

    public virtual User? AssignedReviewer { get; set; }

    public virtual User? ReviewedByUser { get; set; }

    public virtual Submission Submission { get; set; } = null!;

    public virtual User SubmittedByUser { get; set; } = null!;

    public virtual ICollection<WorkflowStep> WorkflowStepApprovedSnapshots { get; set; } = new List<WorkflowStep>();

    public virtual ICollection<WorkflowStep> WorkflowStepCurrentSnapshots { get; set; } = new List<WorkflowStep>();
}
