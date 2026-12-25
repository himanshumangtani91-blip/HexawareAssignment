using System;
using System.Collections.Generic;

namespace CountryDocumentSubmission.Api.Data.Scaffolded.Entities;

public partial class Submission
{
    public int SubmissionId { get; set; }

    public int CountryId { get; set; }

    public string Title { get; set; } = null!;

    public string? Description { get; set; }

    public int Status { get; set; }

    public int CreatedByUserId { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }

    public int ConcurrencyStamp { get; set; }

    public virtual ICollection<AuditEntry> AuditEntries { get; set; } = new List<AuditEntry>();

    public virtual Country Country { get; set; } = null!;

    public virtual User CreatedByUser { get; set; } = null!;

    public virtual ICollection<DocumentSnapshot> DocumentSnapshots { get; set; } = new List<DocumentSnapshot>();

    public virtual ICollection<WorkflowStep> WorkflowSteps { get; set; } = new List<WorkflowStep>();
}
