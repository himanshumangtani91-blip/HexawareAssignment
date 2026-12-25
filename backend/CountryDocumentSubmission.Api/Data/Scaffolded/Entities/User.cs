using System;
using System.Collections.Generic;

namespace CountryDocumentSubmission.Api.Data.Scaffolded.Entities;

public partial class User
{
    public int UserId { get; set; }

    public string UserKey { get; set; } = null!;

    public string DisplayName { get; set; } = null!;

    public string Email { get; set; } = null!;

    public bool IsActive { get; set; }

    public virtual ICollection<AuditEntry> AuditEntryActorUsers { get; set; } = new List<AuditEntry>();

    public virtual ICollection<AuditEntry> AuditEntryTargetUsers { get; set; } = new List<AuditEntry>();

    public virtual ICollection<DocumentSnapshot> DocumentSnapshotAssignedReviewers { get; set; } = new List<DocumentSnapshot>();

    public virtual ICollection<DocumentSnapshot> DocumentSnapshotReviewedByUsers { get; set; } = new List<DocumentSnapshot>();

    public virtual ICollection<DocumentSnapshot> DocumentSnapshotSubmittedByUsers { get; set; } = new List<DocumentSnapshot>();

    public virtual ICollection<Submission> Submissions { get; set; } = new List<Submission>();

    public virtual ICollection<UserCountryRole> UserCountryRoles { get; set; } = new List<UserCountryRole>();

    public virtual ICollection<WorkflowStep> WorkflowStepAssignedReviewers { get; set; } = new List<WorkflowStep>();

    public virtual ICollection<WorkflowStep> WorkflowStepCompletedByUsers { get; set; } = new List<WorkflowStep>();
}
