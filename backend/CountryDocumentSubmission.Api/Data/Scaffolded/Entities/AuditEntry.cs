using System;
using System.Collections.Generic;

namespace CountryDocumentSubmission.Api.Data.Scaffolded.Entities;

public partial class AuditEntry
{
    public int AuditEntryId { get; set; }

    public int SubmissionId { get; set; }

    public int EventType { get; set; }

    public int ActorUserId { get; set; }

    public string ActorDisplayName { get; set; } = null!;

    public int ActorRoleId { get; set; }

    public int? StepType { get; set; }

    public int? SnapshotVersion { get; set; }

    public int? TargetUserId { get; set; }

    public int? RecipientId { get; set; }

    public string? Details { get; set; }

    public DateTimeOffset OccurredAtUtc { get; set; }

    public virtual Role ActorRole { get; set; } = null!;

    public virtual User ActorUser { get; set; } = null!;

    public virtual DistributionRecipient? Recipient { get; set; }

    public virtual Submission Submission { get; set; } = null!;

    public virtual User? TargetUser { get; set; }
}
