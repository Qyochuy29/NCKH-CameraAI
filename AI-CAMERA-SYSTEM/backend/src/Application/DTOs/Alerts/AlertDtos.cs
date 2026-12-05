using AiCameraSystem.Domain.Entities;

namespace AiCameraSystem.Application.DTOs.Alerts;

// =============================================================================
// Alert DTOs
// =============================================================================

/// <summary>Alert read model.</summary>
public record AlertDto(
    Guid       Id,
    Guid?      DetectionId,
    string     Severity,
    string     Message,
    string     Status,
    string?    AcknowledgedBy,
    DateTime?  AcknowledgedAt,
    string?    ResolvedBy,
    DateTime?  ResolvedAt,
    string?    ResolutionNote,
    DateTime   CreatedAt,
    DateTime   UpdatedAt,
    // Nested detection summary
    DetectionSummaryDto? Detection,
    string? ExamRoomName,
    IReadOnlyList<ExamAlertReviewDto> Reviews
);

public record ExamAlertReviewDto(Guid ReviewerId, string ReviewerName, string Verdict, string? Note, DateTime ReviewedAt);

/// <summary>Detection summary embedded in alert response.</summary>
public record DetectionSummaryDto(
    Guid     DetectionId,
    string   CameraName,
    string   CameraLocation,
    decimal  Confidence,
    string?  ImageUrl,
    DateTime Timestamp,
    Guid CameraId,
    string BoundingBox,
    DateTime? StartedAt,
    DateTime? LastSeenAt,
    DateTime? EndedAt
);

/// <summary>PUT /api/alerts/{id}/resolve — request body.</summary>
public record ResolveAlertDto(string? ResolutionNote = null);

/// <summary>GET /api/alerts — query filter parameters.</summary>
public record AlertFilterDto(
    string? Status   = null,
    string? Severity = null,
    Guid?   CameraId = null,
    int     Page     = 1,
    int     PageSize = 20
);

// ── Mapping Extension ─────────────────────────────────────────────────────────
public static class AlertMappingExtensions
{
    public static AlertDto ToDto(this Alert a) => new(
        a.Id,
        a.DetectionId,
        a.Severity.ToString(),
        a.Message,
        a.Status.ToString(),
        a.AcknowledgedByUser?.FullName,
        a.AcknowledgedAt,
        a.ResolvedByUser?.FullName,
        a.ResolvedAt,
        a.ResolutionNote,
        a.CreatedAt,
        a.UpdatedAt,
        a.Detection is null ? null : new DetectionSummaryDto(
            a.Detection.Id,
            a.Detection.Camera?.Name     ?? "Unknown",
            a.Detection.Camera?.Location ?? "Unknown",
            a.Detection.Confidence,
            a.Detection.ImageUrl,
            a.Detection.AiDetectedAt,
            a.Detection.CameraId,
            a.Detection.BoundingBox,
            a.Detection.StartedAt,
            a.Detection.LastSeenAt,
            a.Detection.EndedAt
        ),
        a.ExamRoomName,
        a.ExamReviews.OrderByDescending(review => review.ReviewedAt).Select(review => new ExamAlertReviewDto(
            review.ReviewerId, review.ReviewerName, review.Verdict, review.Note, review.ReviewedAt)).ToList()
    );
}
