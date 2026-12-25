using System;
using System.Collections.Generic;

namespace CountryDocumentSubmission.Api.Data.Scaffolded.Entities;

public partial class Country
{
    public int CountryId { get; set; }

    public string Code { get; set; } = null!;

    public string Name { get; set; } = null!;

    public virtual ICollection<DistributionRecipient> DistributionRecipients { get; set; } = new List<DistributionRecipient>();

    public virtual ICollection<Submission> Submissions { get; set; } = new List<Submission>();

    public virtual ICollection<UserCountryRole> UserCountryRoles { get; set; } = new List<UserCountryRole>();
}
