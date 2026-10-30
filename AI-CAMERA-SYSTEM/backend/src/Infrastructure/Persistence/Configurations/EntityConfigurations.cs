using AiCameraSystem.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiCameraSystem.Infrastructure.Persistence.Configurations;

// =============================================================================
// EF Core Entity Type Configurations
// =============================================================================

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.ToTable("users");
        b.HasKey(e => e.Id);

        b.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("uuid_generate_v4()");
        b.Property(e => e.Username).HasColumnName("username").HasMaxLength(100).IsRequired();
        b.Property(e => e.PasswordHash).HasColumnName("password_hash").IsRequired();
        b.Property(e => e.FullName).HasColumnName("full_name").HasMaxLength(255).IsRequired();
        b.Property(e => e.Role).HasColumnName("role")
            .HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(e => e.Status).HasColumnName("status")
            .HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(e => e.LastLoginAt).HasColumnName("last_login_at");
        b.Property(e => e.CreatedAt).HasColumnName("created_at");
        b.Property(e => e.UpdatedAt).HasColumnName("updated_at");

        b.HasIndex(e => e.Username).IsUnique().HasDatabaseName("idx_users_username_lower");
        b.HasIndex(e => e.Role).HasDatabaseName("idx_users_role");
        b.HasIndex(e => e.Status).HasDatabaseName("idx_users_status");

        // Navigation: alerts acknowledged
        b.HasMany(e => e.AcknowledgedAlerts)
            .WithOne(a => a.AcknowledgedByUser)
            .HasForeignKey("AcknowledgedBy")
            .OnDelete(DeleteBehavior.SetNull);

        // Navigation: alerts resolved
        b.HasMany(e => e.ResolvedAlerts)
            .WithOne(a => a.ResolvedByUser)
            .HasForeignKey("ResolvedBy")
            .OnDelete(DeleteBehavior.SetNull);

        b.HasMany(e => e.RefreshTokens)
            .WithOne(r => r.User)
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.ToTable("refresh_tokens");
        b.HasKey(e => e.Id);

        b.Property(e => e.Id).HasColumnName("id");
        b.Property(e => e.UserId).HasColumnName("user_id");
        b.Property(e => e.TokenHash).HasColumnName("token_hash").IsRequired();
        b.Property(e => e.ExpiresAt).HasColumnName("expires_at");
        b.Property(e => e.RevokedAt).HasColumnName("revoked_at");
        b.Property(e => e.CreatedByIp).HasColumnName("created_by_ip").HasMaxLength(50);
        b.Property(e => e.CreatedAt).HasColumnName("created_at");
        b.Property(e => e.UpdatedAt).HasColumnName("updated_at");

        b.HasIndex(e => e.TokenHash).IsUnique();
        b.HasIndex(e => e.UserId);
    }
}

public class CameraConfiguration : IEntityTypeConfiguration<Camera>
{
    public void Configure(EntityTypeBuilder<Camera> b)
    {
        b.ToTable("cameras");
        b.HasKey(e => e.Id);

        b.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("uuid_generate_v4()");
        b.Property(e => e.Name).HasColumnName("name").HasMaxLength(255).IsRequired();
        b.Property(e => e.Location).HasColumnName("location").HasMaxLength(500).IsRequired();
        b.Property(e => e.RtspUrl).HasColumnName("rtsp_url");
        b.Property(e => e.SourceType).HasColumnName("source_type").HasMaxLength(20).HasDefaultValue("Rtsp");
        b.Property(e => e.OwnerUserId).HasColumnName("owner_user_id");
        b.Property(e => e.SourceKey).HasColumnName("source_key");
        b.HasIndex(e => new { e.OwnerUserId, e.SourceKey }).IsUnique();
        b.HasOne<User>().WithMany().HasForeignKey(e => e.OwnerUserId).OnDelete(DeleteBehavior.SetNull);
        b.Property(e => e.Status).HasColumnName("status")
            .HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(e => e.Fps).HasColumnName("fps").IsRequired();
        b.Property(e => e.ResolutionWidth).HasColumnName("resolution_width");
        b.Property(e => e.ResolutionHeight).HasColumnName("resolution_height");
        b.Property(e => e.Description).HasColumnName("description");
        b.Property(e => e.LastSeenAt).HasColumnName("last_seen_at");
        b.Property(e => e.CreatedAt).HasColumnName("created_at");
        b.Property(e => e.UpdatedAt).HasColumnName("updated_at");

        b.HasIndex(e => e.RtspUrl).IsUnique().HasDatabaseName("uq_cameras_rtsp_url");
        b.HasIndex(e => e.Status).HasDatabaseName("idx_cameras_status");

        b.HasMany(e => e.Detections)
            .WithOne(d => d.Camera)
            .HasForeignKey(d => d.CameraId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class DetectionConfiguration : IEntityTypeConfiguration<Detection>
{
    public void Configure(EntityTypeBuilder<Detection> b)
    {
        b.ToTable("detections");
        b.HasKey(e => e.Id);

        b.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("uuid_generate_v4()");
        b.Property(e => e.EventId).HasColumnName("event_id").IsRequired();
        b.Property(e => e.CameraId).HasColumnName("camera_id").IsRequired();
        b.Property(e => e.ObjectType).HasColumnName("object_type")
            .HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(e => e.Confidence).HasColumnName("confidence")
            .HasPrecision(5, 4).IsRequired();
        b.Property(e => e.BoundingBox).HasColumnName("bounding_box")
            .HasColumnType("jsonb").IsRequired();
        b.Property(e => e.ImageUrl).HasColumnName("image_url");
        b.Property(e => e.AiDetectedAt).HasColumnName("ai_detected_at").IsRequired();
        b.Property(e => e.ReceivedAt).HasColumnName("received_at").IsRequired();
        b.Property(e => e.SavedAt).HasColumnName("saved_at").IsRequired();
        b.Property(e => e.FrameNumber).HasColumnName("frame_number");
        b.Property(e => e.TrackId).HasColumnName("track_id");
        b.Property(e => e.RawFrameUrl).HasColumnName("raw_frame_url");
        b.Property(e => e.StartedAt).HasColumnName("started_at");
        b.Property(e => e.LastSeenAt).HasColumnName("last_seen_at");
        b.Property(e => e.EndedAt).HasColumnName("ended_at");
        b.HasIndex(e => e.EventId).IsUnique();
        b.Property(e => e.CreatedAt).HasColumnName("created_at");
        b.Property(e => e.UpdatedAt).HasColumnName("updated_at");

        b.HasIndex(e => e.CameraId).HasDatabaseName("idx_detections_camera_id");
        b.HasIndex(e => e.AiDetectedAt).IsDescending().HasDatabaseName("idx_detections_timestamp");
        b.HasIndex(e => new { e.CameraId, e.AiDetectedAt }).IsDescending(false, true)
            .HasDatabaseName("idx_detections_camera_timestamp");

        b.HasOne(e => e.Camera)
            .WithMany(c => c.Detections)
            .HasForeignKey(e => e.CameraId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class AlertConfiguration : IEntityTypeConfiguration<Alert>
{
    public void Configure(EntityTypeBuilder<Alert> b)
    {
        b.ToTable("alerts");
        b.HasKey(e => e.Id);

        b.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("uuid_generate_v4()");
        b.Property(e => e.DetectionId).HasColumnName("detection_id");
        b.Property(e => e.Severity).HasColumnName("severity")
            .HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(e => e.Message).HasColumnName("message").IsRequired();
        b.Property(e => e.Status).HasColumnName("status")
            .HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(e => e.AcknowledgedBy).HasColumnName("acknowledged_by");
        b.Property(e => e.AcknowledgedAt).HasColumnName("acknowledged_at");
        b.Property(e => e.ResolvedBy).HasColumnName("resolved_by");
        b.Property(e => e.ResolvedAt).HasColumnName("resolved_at");
        b.Property(e => e.ResolutionNote).HasColumnName("resolution_note");
        b.Property(e => e.CreatedAt).HasColumnName("created_at");
        b.Property(e => e.UpdatedAt).HasColumnName("updated_at");

        b.HasIndex(e => e.Status).HasDatabaseName("idx_alerts_status");
        b.HasIndex(e => e.Severity).HasDatabaseName("idx_alerts_severity");
        b.HasIndex(e => e.CreatedAt).IsDescending().HasDatabaseName("idx_alerts_created_at");

        b.HasOne(e => e.Detection)
            .WithOne(d => d.Alert)
            .HasForeignKey<Alert>(a => a.DetectionId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.ToTable("audit_logs");
        b.HasKey(e => e.Id);
        b.Property(e => e.Id).HasColumnName("id").UseIdentityColumn();

        b.Property(e => e.UserId).HasColumnName("user_id");
        b.Property(e => e.Action).HasColumnName("action")
            .HasConversion<string>().HasMaxLength(50).IsRequired();
        b.Property(e => e.ResourceType).HasColumnName("resource_type").HasMaxLength(100);
        b.Property(e => e.ResourceId).HasColumnName("resource_id");
        b.Property(e => e.OldValues).HasColumnName("old_values").HasColumnType("jsonb");
        b.Property(e => e.NewValues).HasColumnName("new_values").HasColumnType("jsonb");
        b.Property(e => e.IpAddress).HasColumnName("ip_address").HasMaxLength(50);
        b.Property(e => e.UserAgent).HasColumnName("user_agent");
        b.Property(e => e.Timestamp).HasColumnName("timestamp").IsRequired();

        b.HasIndex(e => e.UserId).HasDatabaseName("idx_audit_logs_user_id");
        b.HasIndex(e => e.Timestamp).IsDescending().HasDatabaseName("idx_audit_logs_timestamp");

        b.HasOne(e => e.User)
            .WithMany(u => u.AuditLogs)
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
