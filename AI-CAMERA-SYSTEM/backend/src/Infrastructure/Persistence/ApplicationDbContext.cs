using AiCameraSystem.Domain.Entities;
using AiCameraSystem.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace AiCameraSystem.Infrastructure.Persistence;

// =============================================================================
// ApplicationDbContext — EF Core DbContext (updated)
// =============================================================================

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<User>         Users         => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Camera>       Cameras       => Set<Camera>();
    public DbSet<Detection>    Detections    => Set<Detection>();
    public DbSet<Alert>        Alerts        => Set<Alert>();
    public DbSet<AuditLog>     AuditLogs     => Set<AuditLog>();
    public DbSet<ExamRoom> ExamRooms => Set<ExamRoom>();
    public DbSet<ExamSession> ExamSessions => Set<ExamSession>();
    public DbSet<ExamAssignment> ExamAssignments => Set<ExamAssignment>();
    public DbSet<ExamCameraAssignment> ExamCameraAssignments => Set<ExamCameraAssignment>();
    public DbSet<ExamAlertReview> ExamAlertReviews => Set<ExamAlertReview>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new UserConfiguration());
        modelBuilder.ApplyConfiguration(new RefreshTokenConfiguration());
        modelBuilder.ApplyConfiguration(new CameraConfiguration());
        modelBuilder.ApplyConfiguration(new DetectionConfiguration());
        modelBuilder.ApplyConfiguration(new AlertConfiguration());
        modelBuilder.ApplyConfiguration(new AuditLogConfiguration());

        modelBuilder.Entity<ExamRoom>(room =>
        {
            room.ToTable("exam_rooms");
            room.Property(x => x.Name).HasMaxLength(100);
            room.HasIndex(x => x.Name).IsUnique();
            room.HasMany(x => x.Cameras).WithOne().HasForeignKey(x => x.ExamRoomId).OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity<Camera>().Property(x => x.ExamRoomId).HasColumnName("exam_room_id");
        modelBuilder.Entity<ExamSession>(session =>
        {
            session.ToTable("exam_sessions", table =>
                table.HasCheckConstraint("ck_exam_session_times", "\"StartsAt\" < \"EndsAt\""));
            session.Property(x => x.Subject).HasMaxLength(160);
            session.HasOne(x => x.Room).WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);
            session.HasMany(x => x.Assignments).WithOne().HasForeignKey(x => x.SessionId);
        });
        modelBuilder.Entity<ExamAssignment>(assignment =>
        {
            assignment.ToTable("exam_assignments");
            assignment.HasKey(x => new { x.SessionId, x.UserId });
            assignment.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId);
        });
        modelBuilder.Entity<ExamCameraAssignment>(assignment =>
        {
            assignment.ToTable("exam_camera_assignments");
            assignment.HasOne<Camera>().WithMany().HasForeignKey(x => x.CameraId);
            assignment.HasOne(x => x.Room).WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);
            assignment.HasIndex(x => new { x.CameraId, x.LinkedAt });
            assignment.HasIndex(x => x.CameraId).IsUnique().HasFilter("\"UnlinkedAt\" IS NULL");
        });
        modelBuilder.Entity<Alert>(alert =>
        {
            alert.Property(x => x.ExamSessionId).HasColumnName("exam_session_id");
            alert.Property(x => x.ExamRoomId).HasColumnName("exam_room_id");
            alert.Property(x => x.ExamRoomName).HasColumnName("exam_room_name").HasMaxLength(100);
            alert.HasIndex(x => x.ExamSessionId);
            alert.HasMany(x => x.ExamReviews).WithOne().HasForeignKey(x => x.AlertId);
        });
        modelBuilder.Entity<ExamAlertReview>(review =>
        {
            review.ToTable("exam_alert_reviews");
            review.HasKey(x => new { x.AlertId, x.ReviewerId });
            review.Property(x => x.Verdict).HasMaxLength(20);
            review.Property(x => x.Note).HasMaxLength(1000);
        });

        base.OnModelCreating(modelBuilder);
    }

    public override Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        foreach (var entry in ChangeTracker.Entries<Domain.Common.BaseEntity>()
            .Where(e => e.State == EntityState.Modified))
        {
            entry.Property(nameof(Domain.Common.BaseEntity.UpdatedAt)).CurrentValue = DateTime.UtcNow;
        }
        return base.SaveChangesAsync(ct);
    }
}
