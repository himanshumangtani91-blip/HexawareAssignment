using System;
using System.Collections.Generic;

namespace CountryDocumentSubmission.Api.Data.Scaffolded.Entities;

public partial class UserCountryRole
{
    public int UserCountryRoleId { get; set; }

    public int UserId { get; set; }

    public int CountryId { get; set; }

    public int RoleId { get; set; }

    public virtual Country Country { get; set; } = null!;

    public virtual Role Role { get; set; } = null!;

    public virtual User User { get; set; } = null!;
}
