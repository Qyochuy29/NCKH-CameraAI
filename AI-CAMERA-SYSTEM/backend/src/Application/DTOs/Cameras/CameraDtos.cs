using AiCameraSystem.Domain.Entities;

namespace AiCameraSystem.Application.DTOs.Cameras;

// =============================================================================
// Camera DTOs
// =============================================================================

/// <summary>Camera read model returned from GET endpoints.</summary>
public record CameraDto(
    Guid        Id,
    string      Name,
    string      Location,
    string?     RtspUrl,
    string      Status,
    int         Fps,
    int?        ResolutionWidth,
    int?        ResolutionHeight,
    string?     Description,
    DateTime?   LastSeenAt,
    DateTime    CreatedAt,
    DateTime    UpdatedAt,
    string      SourceType
);

/// <summary>POST /api/cameras — request body.</summary>
public record CreateCameraDto(
    string  Name,
    string  Location,
    string  RtspUrl,
    int     Fps              = 25,
    string? Description      = null,
    int?    ResolutionWidth  = null,
    int?    ResolutionHeight = null
);

/// <summary>PUT /api/cameras/{id} — request body.</summary>
public record UpdateCameraDto(
    string  Name,
    string  Location,
    string  RtspUrl,
    int     Fps,
    string? Description      = null,
    int?    ResolutionWidth  = null,
    int?    ResolutionHeight = null
);

/// <summary>GET /api/cameras — query filter parameters.</summary>
public record CameraFilterDto(
    string? Status   = null,
    string? Search   = null,
    int     Page     = 1,
    int     PageSize = 20,
    bool    IncludeExamRooms = true
);

// ── Mapping Extension ─────────────────────────────────────────────────────────
public static class CameraMappingExtensions
{
    public static CameraDto ToDto(this Camera c) => new(
        c.Id, c.Name, c.Location, c.RtspUrl,
        c.Status.ToString(), c.Fps,
        c.ResolutionWidth, c.ResolutionHeight,
        c.Description, c.LastSeenAt,
        c.CreatedAt, c.UpdatedAt, c.SourceType
    );
}
