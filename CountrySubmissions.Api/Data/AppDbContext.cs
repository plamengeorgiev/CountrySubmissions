using CountrySubmissions.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CountrySubmissions.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Recipient> Recipients => Set<Recipient>();
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<DocumentSnapshot> Snapshots => Set<DocumentSnapshot>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    protected override void ConfigureConventions(ModelConfigurationBuilder config)
    {
        // Store enums as readable text; mark dates read from SQLite as UTC.
        config.Properties<UserRole>().HaveConversion<string>();
        config.Properties<DecisionStatus>().HaveConversion<string>();
        config.Properties<DistributionStatus>().HaveConversion<string>();
        config.Properties<AuditAction>().HaveConversion<string>();
        config.Properties<DateTime>().HaveConversion<UtcConverter>();
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Submission>(e =>
        {
            e.Property(s => s.Id).ValueGeneratedNever();
            e.Property(s => s.Version).IsConcurrencyToken();
            e.HasOne(s => s.Decision).WithOne().HasForeignKey<DecisionStep>(d => d.SubmissionId);
            e.HasOne(s => s.Distribution).WithOne().HasForeignKey<DistributionStep>(d => d.SubmissionId);
            e.HasOne(s => s.Draft).WithOne().HasForeignKey<DraftDocument>(d => d.SubmissionId);
            // History must outlive any attempt to delete its submission.
            e.HasMany(s => s.Snapshots).WithOne().HasForeignKey(x => x.SubmissionId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(s => s.AuditEvents).WithOne().HasForeignKey(x => x.SubmissionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(s => s.CreatedById).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<DecisionStep>(e =>
        {
            e.HasOne(d => d.CurrentSnapshot).WithMany().OnDelete(DeleteBehavior.Restrict);
            e.HasOne(d => d.ApprovedSnapshot).WithMany().OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(d => d.AssignedReviewerId).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<DistributionStep>(e =>
        {
            e.HasOne<Recipient>().WithMany().HasForeignKey(d => d.RecipientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(d => d.CompletedById).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<DocumentSnapshot>(e =>
        {
            e.HasIndex(x => new { x.SubmissionId, x.Number }).IsUnique();
            e.HasOne<User>().WithMany().HasForeignKey(x => x.ReviewerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.SubmittedById).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<AuditEvent>(e =>
        {
            e.HasOne(a => a.Snapshot).WithMany().OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(a => a.ActorId).OnDelete(DeleteBehavior.Restrict);
        });

        // Fictional data: AA = Atlantis, BB = Borduria
        model.Entity<User>().HasData(
            new User { Id = 1, Name = "Ana", Role = UserRole.Editor, CountryCode = "AA" },
            new User { Id = 2, Name = "Alex", Role = UserRole.Editor, CountryCode = "AA" },
            new User { Id = 3, Name = "Ben", Role = UserRole.Reviewer, CountryCode = "AA" },
            new User { Id = 4, Name = "Cara", Role = UserRole.Reviewer, CountryCode = "AA" },
            new User { Id = 5, Name = "Dina", Role = UserRole.Editor, CountryCode = "BB" },
            new User { Id = 6, Name = "Dan", Role = UserRole.Editor, CountryCode = "BB" },
            new User { Id = 7, Name = "Eli", Role = UserRole.Reviewer, CountryCode = "BB" },
            new User { Id = 8, Name = "Eva", Role = UserRole.Reviewer, CountryCode = "BB" });

        model.Entity<Recipient>().HasData(
            new Recipient { Id = 1, Name = "Atlantis Clinic Network", CountryCode = "AA" },
            new Recipient { Id = 2, Name = "Atlantis Schools Office", CountryCode = "AA" },
            new Recipient { Id = 3, Name = "Borduria Clinic Network", CountryCode = "BB" },
            new Recipient { Id = 4, Name = "Borduria Schools Office", CountryCode = "BB" });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ProtectHistory();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        ProtectHistory();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ProtectHistory()
    {
        foreach (var entry in ChangeTracker.Entries())
        {
            var isHistory = entry.Entity is DocumentSnapshot || entry.Entity is AuditEvent;
            var isChanged = entry.State == EntityState.Modified || entry.State == EntityState.Deleted;

            if (isHistory && isChanged)
                throw new InvalidOperationException("Snapshots and audit events cannot be changed.");
        }
    }

    private class UtcConverter() : ValueConverter<DateTime, DateTime>(
        v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
}