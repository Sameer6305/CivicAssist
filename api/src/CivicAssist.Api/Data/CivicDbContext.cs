using CivicAssist.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CivicAssist.Api.Data;

public class CivicDbContext(DbContextOptions<CivicDbContext> options) : DbContext(options)
{
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<User> Users => Set<User>();
    public DbSet<ServiceRequest> ServiceRequests => Set<ServiceRequest>();
    public DbSet<RequestHistory> RequestHistory => Set<RequestHistory>();
    public DbSet<TriageResult> TriageResults => Set<TriageResult>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // Store every enum as its name (e.g. 'InProgress') rather than an int.
        builder.Properties<UserRole>().HaveConversion<string>().HaveMaxLength(20);
        builder.Properties<RequestStatus>().HaveConversion<string>().HaveMaxLength(20);
        builder.Properties<Priority>().HaveConversion<string>().HaveMaxLength(20);
        builder.Properties<TriageStatus>().HaveConversion<string>().HaveMaxLength(20);
        // All timestamps are stored in UTC; mark them as UTC on read so JSON gets a trailing 'Z'.
        builder.Properties<DateTime>().HaveColumnType("datetime2(3)").HaveConversion<UtcDateTimeConverter>();
    }

    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Department>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100);
            e.HasIndex(x => x.Name).IsUnique();
        });

        b.Entity<Category>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100);
            e.HasIndex(x => x.Name).IsUnique();
            e.HasOne(x => x.DefaultDepartment).WithMany().HasForeignKey(x => x.DefaultDepartmentId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<User>(e =>
        {
            e.Property(x => x.Email).HasMaxLength(256);
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.FullName).HasMaxLength(150);
            e.Property(x => x.PasswordHash).HasMaxLength(500);
            e.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId)
                .OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CK_Users_Role", "[Role] IN ('Citizen','Staff')"));
        });

        b.Entity<ServiceRequest>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.Description).HasMaxLength(4000);
            e.Property(x => x.Location).HasMaxLength(300);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            e.Property(x => x.UpdatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

            e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Citizen).WithMany().HasForeignKey(x => x.CitizenId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.AssignedTo).WithMany().HasForeignKey(x => x.AssignedToUserId).OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => new { x.Status, x.CreatedAt }).IsDescending(false, true);
            e.HasIndex(x => new { x.DepartmentId, x.Status });
            e.HasIndex(x => x.AssignedToUserId);
            e.HasIndex(x => x.CitizenId);
            e.HasIndex(x => x.TriageStatus);

            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_ServiceRequests_Status",
                    "[Status] IN ('Open','Assigned','InProgress','Resolved','Closed')");
                t.HasCheckConstraint("CK_ServiceRequests_Priority",
                    "[Priority] IS NULL OR [Priority] IN ('Low','Medium','High','Critical')");
                t.HasCheckConstraint("CK_ServiceRequests_TriageStatus",
                    "[TriageStatus] IN ('Pending','Completed','Failed','Manual')");
            });
        });

        b.Entity<RequestHistory>(e =>
        {
            e.Property(x => x.Action).HasMaxLength(50);
            e.Property(x => x.OldValue).HasMaxLength(200);
            e.Property(x => x.NewValue).HasMaxLength(200);
            e.Property(x => x.Note).HasMaxLength(1000);
            e.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            e.HasOne(x => x.Request).WithMany(r => r.History).HasForeignKey(x => x.RequestId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.ChangedBy).WithMany().HasForeignKey(x => x.ChangedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.RequestId, x.CreatedAt });
        });

        b.Entity<TriageResult>(e =>
        {
            e.Property(x => x.SuggestedPriority).HasMaxLength(20);
            e.Property(x => x.Reasoning).HasMaxLength(2000);
            e.Property(x => x.Model).HasMaxLength(100);
            e.Property(x => x.OverrideReason).HasMaxLength(1000);
            e.Property(x => x.Error).HasMaxLength(1000);
            e.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            e.HasOne(x => x.Request).WithMany(r => r.TriageResults).HasForeignKey(x => x.RequestId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.RequestId, x.CreatedAt });
            e.ToTable(t => t.HasCheckConstraint("CK_TriageResults_Confidence",
                "[Confidence] IS NULL OR ([Confidence] >= 0 AND [Confidence] <= 1)"));
        });
    }
}
