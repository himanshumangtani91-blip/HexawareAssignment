using System;
using System.Collections.Generic;

namespace CountryDocumentSubmission.Api.Data.Scaffolded.Entities;

public partial class Role
{
    public int RoleId { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public virtual ICollection<AuditEntry> AuditEntries { get; set; } = new List<AuditEntry>();

    public virtual ICollection<UserCountryRole> UserCountryRoles { get; set; } = new List<UserCountryRole>();
}
