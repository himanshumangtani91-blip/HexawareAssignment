using System;
using System.Collections.Generic;

namespace CountryDocumentSubmission.Api.Data.Scaffolded.Entities;

public partial class DistributionRecipient
{
    public int RecipientId { get; set; }

    public string RecipientKey { get; set; } = null!;

    public int CountryId { get; set; }

    public string Name { get; set; } = null!;

    public string Department { get; set; } = null!;

    public bool IsActive { get; set; }

    public virtual ICollection<AuditEntry> AuditEntries { get; set; } = new List<AuditEntry>();

    public virtual Country Country { get; set; } = null!;

    public virtual ICollection<WorkflowStep> WorkflowSteps { get; set; } = new List<WorkflowStep>();
}
