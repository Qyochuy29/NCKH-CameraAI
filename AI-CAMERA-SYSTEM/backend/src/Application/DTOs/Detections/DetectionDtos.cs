using AiCameraSystem.Domain.Entities;

namespace AiCameraSystem.Application.DTOs.Detections;

// =============================================================================
// Detection DTOs
// =============================================================================

/// <summary>Detection read model.</summary>
public record DetectionDto(
    Guid      Id,
    Guid      EventId,
    Guid      CameraId,
    string    CameraName,
    string    CameraLocation,
    string    ObjectType,
    decimal   Confidence,
    string    BoundingBox,    // JSON string: {"x":int,"y":int,"width":int,"height":int}
    string?   ImageUrl,
    DateTime  AiDetectedAt,
    DateTime  RabbitPublishedAt,
    DateTime  BackendReceivedAt,
    DateTime  DbSavedAt,
    DateTime  SignalRSentAt,
    long?     FrameNumber,
    int?      TrackId
);

/// <summary>GET /api/detections — query filter parameters.</summary>
public record DetectionFilterDto(
    Guid?    CameraId   = null,
    string?  ObjectType = null,
    decimal? MinConf    = null,
    DateTime? From      = null,
    DateTime? To        = null,
    int      Page       = 1,
    int      PageSize   = 20
);

// ── Mapping Extension ─────────────────────────────────────────────────────────
public static class DetectionMappingExtensions
{
    public static DetectionDto ToDto(this Detection d) => new(
        d.Id, d.EventId, d.CameraId,
        d.Camera?.Name ?? "Unknown",
        d.Camera?.Location ?? "Unknown",
        d.ObjectType.ToString(),
        d.Confidence,
        d.BoundingBox,
        d.ImageUrl,
        d.AiDetectedAt,
        DateTime.UtcNow, // RabbitPublishedAt placeholder if not provided
        d.ReceivedAt,
        d.SavedAt,
        DateTime.UtcNow, // SignalRSentAt placeholder
        d.FrameNumber,
        d.TrackId
    );
}
