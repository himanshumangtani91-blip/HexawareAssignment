using CountryDocumentSubmission.Api.Data.Scaffolded.Entities;
using Microsoft.EntityFrameworkCore;

namespace CountryDocumentSubmission.Api.Data.Scaffolded;

/// <summary>
/// Hand-written partial extension to the Database-First scaffolded <see cref="AppDbContext"/>.
/// Preserved across EF Core re-scaffolding runs.
/// </summary>
public partial class AppDbContext
{
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Submission>(entity =>
        {
            entity.Property(e => e.ConcurrencyStamp).IsConcurrencyToken();
        });
    }
}
