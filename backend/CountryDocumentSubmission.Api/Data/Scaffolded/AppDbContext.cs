using System;
using System.Collections.Generic;
using CountryDocumentSubmission.Api.Data.Scaffolded.Entities;
using Microsoft.EntityFrameworkCore;

namespace CountryDocumentSubmission.Api.Data.Scaffolded;

public partial class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<AuditEntry> AuditEntries { get; set; }

    public virtual DbSet<Country> Countries { get; set; }

    public virtual DbSet<DistributionRecipient> DistributionRecipients { get; set; }

    public virtual DbSet<DocumentSnapshot> DocumentSnapshots { get; set; }

    public virtual DbSet<Role> Roles { get; set; }

    public virtual DbSet<Submission> Submissions { get; set; }

    public virtual DbSet<User> Users { get; set; }

    public virtual DbSet<UserCountryRole> UserCountryRoles { get; set; }

    public virtual DbSet<WorkflowStep> WorkflowSteps { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuditEntry>(entity =>
        {
            entity.HasIndex(e => new { e.SubmissionId, e.OccurredAtUtc }, "IX_AuditEntries_Submission_OccurredAt");

            entity.Property(e => e.ActorDisplayName).HasMaxLength(150);
            entity.Property(e => e.Details).HasMaxLength(2000);

            entity.HasOne(d => d.ActorRole).WithMany(p => p.AuditEntries)
                .HasForeignKey(d => d.ActorRoleId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_AuditEntries_ActorRole");

            entity.HasOne(d => d.ActorUser).WithMany(p => p.AuditEntryActorUsers)
                .HasForeignKey(d => d.ActorUserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_AuditEntries_ActorUser");

            entity.HasOne(d => d.Recipient).WithMany(p => p.AuditEntries)
                .HasForeignKey(d => d.RecipientId)
                .HasConstraintName("FK_AuditEntries_Recipient");

            entity.HasOne(d => d.Submission).WithMany(p => p.AuditEntries)
                .HasForeignKey(d => d.SubmissionId)
                .HasConstraintName("FK_AuditEntries_Submissions");

            entity.HasOne(d => d.TargetUser).WithMany(p => p.AuditEntryTargetUsers)
                .HasForeignKey(d => d.TargetUserId)
                .HasConstraintName("FK_AuditEntries_TargetUser");
        });

        modelBuilder.Entity<Country>(entity =>
        {
            entity.HasIndex(e => e.Code, "UQ_Countries_Code").IsUnique();

            entity.Property(e => e.Code).HasMaxLength(10);
            entity.Property(e => e.Name).HasMaxLength(100);
        });

        modelBuilder.Entity<DistributionRecipient>(entity =>
        {
            entity.HasKey(e => e.RecipientId);

            entity.HasIndex(e => e.CountryId, "IX_DistributionRecipients_CountryId");

            entity.HasIndex(e => e.RecipientKey, "UQ_DistributionRecipients_RecipientKey").IsUnique();

            entity.Property(e => e.Department).HasMaxLength(150);
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_DistributionRecipients_IsActive");
            entity.Property(e => e.Name).HasMaxLength(150);
            entity.Property(e => e.RecipientKey).HasMaxLength(64);

            entity.HasOne(d => d.Country).WithMany(p => p.DistributionRecipients)
                .HasForeignKey(d => d.CountryId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_DistributionRecipients_Countries");
        });

        modelBuilder.Entity<DocumentSnapshot>(entity =>
        {
            entity.HasIndex(e => new { e.SubmissionId, e.Outcome }, "UX_DocumentSnapshots_SingleDraft")
                .IsUnique()
                .HasFilter("([Outcome]=(0))");

            entity.HasIndex(e => new { e.SubmissionId, e.VersionNumber }, "UX_DocumentSnapshots_Submission_Version")
                .IsUnique()
                .HasFilter("([VersionNumber] IS NOT NULL)");

            entity.Property(e => e.ContentType).HasMaxLength(150);
            entity.Property(e => e.FileName).HasMaxLength(255);
            entity.Property(e => e.ReviewComments).HasMaxLength(2000);
            entity.Property(e => e.Sha256Hash).HasMaxLength(64);
            entity.Property(e => e.StorageKey).HasMaxLength(500);
            entity.Property(e => e.SubmissionNotes).HasMaxLength(2000);

            entity.HasOne(d => d.AssignedReviewer).WithMany(p => p.DocumentSnapshotAssignedReviewers)
                .HasForeignKey(d => d.AssignedReviewerId)
                .HasConstraintName("FK_DocumentSnapshots_AssignedReviewer");

            entity.HasOne(d => d.ReviewedByUser).WithMany(p => p.DocumentSnapshotReviewedByUsers)
                .HasForeignKey(d => d.ReviewedByUserId)
                .HasConstraintName("FK_DocumentSnapshots_ReviewedByUser");

            entity.HasOne(d => d.Submission).WithMany(p => p.DocumentSnapshots)
                .HasForeignKey(d => d.SubmissionId)
                .HasConstraintName("FK_DocumentSnapshots_Submissions");

            entity.HasOne(d => d.SubmittedByUser).WithMany(p => p.DocumentSnapshotSubmittedByUsers)
                .HasForeignKey(d => d.SubmittedByUserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_DocumentSnapshots_SubmittedByUser");
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasIndex(e => e.Name, "UQ_Roles_Name").IsUnique();

            entity.Property(e => e.Description).HasMaxLength(500);
            entity.Property(e => e.Name).HasMaxLength(64);
        });

        modelBuilder.Entity<Submission>(entity =>
        {
            entity.HasIndex(e => new { e.CountryId, e.Status }, "IX_Submissions_CountryId_Status");

            entity.Property(e => e.ConcurrencyStamp).HasDefaultValue(1, "DF_Submissions_ConcurrencyStamp");
            entity.Property(e => e.Description).HasMaxLength(2000);
            entity.Property(e => e.Status).HasDefaultValue(1, "DF_Submissions_Status");
            entity.Property(e => e.Title).HasMaxLength(200);

            entity.HasOne(d => d.Country).WithMany(p => p.Submissions)
                .HasForeignKey(d => d.CountryId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Submissions_Countries");

            entity.HasOne(d => d.CreatedByUser).WithMany(p => p.Submissions)
                .HasForeignKey(d => d.CreatedByUserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Submissions_CreatedByUser");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasIndex(e => e.Email, "UQ_Users_Email").IsUnique();

            entity.HasIndex(e => e.UserKey, "UQ_Users_UserKey").IsUnique();

            entity.Property(e => e.DisplayName).HasMaxLength(150);
            entity.Property(e => e.Email).HasMaxLength(200);
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_Users_IsActive");
            entity.Property(e => e.UserKey).HasMaxLength(64);
        });

        modelBuilder.Entity<UserCountryRole>(entity =>
        {
            entity.HasIndex(e => e.CountryId, "IX_UserCountryRoles_CountryId");

            entity.HasIndex(e => e.RoleId, "IX_UserCountryRoles_RoleId");

            entity.HasIndex(e => new { e.UserId, e.CountryId, e.RoleId }, "UX_UserCountryRoles_User_Country_Role").IsUnique();

            entity.HasOne(d => d.Country).WithMany(p => p.UserCountryRoles)
                .HasForeignKey(d => d.CountryId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_UserCountryRoles_Countries");

            entity.HasOne(d => d.Role).WithMany(p => p.UserCountryRoles)
                .HasForeignKey(d => d.RoleId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_UserCountryRoles_Roles");

            entity.HasOne(d => d.User).WithMany(p => p.UserCountryRoles)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("FK_UserCountryRoles_Users");
        });

        modelBuilder.Entity<WorkflowStep>(entity =>
        {
            entity.HasIndex(e => new { e.SubmissionId, e.StepOrder }, "UX_WorkflowSteps_Submission_Order").IsUnique();

            entity.HasIndex(e => new { e.SubmissionId, e.StepType }, "UX_WorkflowSteps_Submission_Type").IsUnique();

            entity.Property(e => e.Notes).HasMaxLength(2000);

            entity.HasOne(d => d.ApprovedSnapshot).WithMany(p => p.WorkflowStepApprovedSnapshots)
                .HasForeignKey(d => d.ApprovedSnapshotId)
                .HasConstraintName("FK_WorkflowSteps_ApprovedSnapshot");

            entity.HasOne(d => d.AssignedReviewer).WithMany(p => p.WorkflowStepAssignedReviewers)
                .HasForeignKey(d => d.AssignedReviewerId)
                .HasConstraintName("FK_WorkflowSteps_AssignedReviewer");

            entity.HasOne(d => d.CompletedByUser).WithMany(p => p.WorkflowStepCompletedByUsers)
                .HasForeignKey(d => d.CompletedByUserId)
                .HasConstraintName("FK_WorkflowSteps_CompletedByUser");

            entity.HasOne(d => d.CurrentSnapshot).WithMany(p => p.WorkflowStepCurrentSnapshots)
                .HasForeignKey(d => d.CurrentSnapshotId)
                .HasConstraintName("FK_WorkflowSteps_CurrentSnapshot");

            entity.HasOne(d => d.Recipient).WithMany(p => p.WorkflowSteps)
                .HasForeignKey(d => d.RecipientId)
                .HasConstraintName("FK_WorkflowSteps_Recipient");

            entity.HasOne(d => d.Submission).WithMany(p => p.WorkflowSteps)
                .HasForeignKey(d => d.SubmissionId)
                .HasConstraintName("FK_WorkflowSteps_Submissions");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
