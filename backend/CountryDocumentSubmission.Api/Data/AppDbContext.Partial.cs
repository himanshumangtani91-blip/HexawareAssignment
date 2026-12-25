using CountryDocumentSubmission.Api.Data.Scaffolded.Entities;
using Microsoft.EntityFrameworkCore;

namespace CountryDocumentSubmission.Api.Data.Scaffolded;

/// <summary>
/// Hand-written partial extension to the Database-First scaffolded <see cref="AppDbContext"/>.
/// Preserved across re-scaffolding runs via <c>database/scaffold-ef.ps1</c>.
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
