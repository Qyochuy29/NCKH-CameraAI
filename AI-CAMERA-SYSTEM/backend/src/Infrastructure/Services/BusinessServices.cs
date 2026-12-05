using AiCameraSystem.Application.Common.Interfaces;
using AiCameraSystem.Application.DTOs.Cameras;
using AiCameraSystem.Application.DTOs.Common;
using AiCameraSystem.Application.DTOs.Alerts;
using AiCameraSystem.Application.DTOs.Dashboard;
using AiCameraSystem.Application.DTOs.Detections;
using AiCameraSystem.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace AiCameraSystem.Infrastructure.Services;

// =============================================================================
// CameraService
// =============================================================================

public class CameraService : ICameraService
{
    private readonly IUnitOfWork         _uow;
    private readonly IAuditLogService    _audit;
    private readonly ILogger<CameraService> _logger;

    public CameraService(IUnitOfWork uow, IAuditLogService audit, ILogger<CameraService> logger)
    {
        _uow    = uow;
        _audit  = audit;
        _logger = logger;
    }

    // ── GET /api/cameras ──────────────────────────────────────────────────────
    public async Task<PagedResult<CameraDto>> GetAllAsync(CameraFilterDto filter, CancellationToken ct = default)
    {
        var (items, total) = await _uow.Cameras.GetPagedAsync(
            filter.Search, filter.Status, filter.Page, filter.PageSize, ct, filter.IncludeExamRooms);

        return new PagedResult<CameraDto>(
            items.Select(c => c.ToDto()).ToList(),
            total, filter.Page, filter.PageSize);
    }

    // ── GET /api/cameras/{id} ─────────────────────────────────────────────────
    public async Task<CameraDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var camera = await _uow.Cameras.GetByIdAsync(id, ct)
            ?? throw new KeyNotFoundException($"Camera {id} not found");
        return camera.ToDto();
    }

    // ── POST /api/cameras ─────────────────────────────────────────────────────
    public async Task<CameraDto> CreateAsync(CreateCameraDto dto, Guid createdByUserId, CancellationToken ct = default)
    {
        if (await _uow.Cameras.ExistsByRtspUrlAsync(dto.RtspUrl, ct: ct))
            throw new InvalidOperationException($"A camera with RTSP URL '{dto.RtspUrl}' already exists");

        var camera = Camera.Create(dto.Name, dto.Location, dto.RtspUrl, dto.Fps);
        camera.Update(dto.Name, dto.Location, dto.RtspUrl, dto.Fps,
                      dto.Description, dto.ResolutionWidth, dto.ResolutionHeight);

        await _uow.Cameras.AddAsync(camera, ct);
        await _uow.SaveChangesAsync(ct);

        await _audit.LogAsync(createdByUserId, AuditAction.Create, "camera", camera.Id,
            newValues: new { camera.Name, camera.Location, camera.Status }, ct: ct);

        _logger.LogInformation("Camera {Name} created by user {UserId}", camera.Name, createdByUserId);
        return camera.ToDto();
    }

    // ── PUT /api/cameras/{id} ─────────────────────────────────────────────────
    public async Task<CameraDto> UpdateAsync(Guid id, UpdateCameraDto dto, Guid updatedByUserId, CancellationToken ct = default)
    {
        var camera = await _uow.Cameras.GetByIdAsync(id, ct)
            ?? throw new KeyNotFoundException($"Camera {id} not found");

        if (await _uow.Cameras.ExistsByRtspUrlAsync(dto.RtspUrl, id, ct))
            throw new InvalidOperationException($"RTSP URL '{dto.RtspUrl}' is already used by another camera");

        var oldValues = new { camera.Name, camera.Location, camera.RtspUrl, camera.Fps };
        camera.Update(dto.Name, dto.Location, dto.RtspUrl, dto.Fps,
                      dto.Description, dto.ResolutionWidth, dto.ResolutionHeight);

        _uow.Cameras.Update(camera);
        await _uow.SaveChangesAsync(ct);

        await _audit.LogAsync(updatedByUserId, AuditAction.Update, "camera", id,
            newValues: new { dto.Name, dto.Location }, oldValues: oldValues, ct: ct);

        return camera.ToDto();
    }

    // ── DELETE /api/cameras/{id} ──────────────────────────────────────────────
    public async Task DeleteAsync(Guid id, Guid deletedByUserId, CancellationToken ct = default)
    {
        var camera = await _uow.Cameras.GetByIdAsync(id, ct)
            ?? throw new KeyNotFoundException($"Camera {id} not found");

        _uow.Cameras.Remove(camera);
        await _uow.SaveChangesAsync(ct);

        await _audit.LogAsync(deletedByUserId, AuditAction.Delete, "camera", id,
            oldValues: new { camera.Name, camera.Location }, ct: ct);

        _logger.LogInformation("Camera {Name} ({Id}) deleted by user {UserId}", camera.Name, id, deletedByUserId);
    }
}

// =============================================================================
// DetectionService
// =============================================================================

public class DetectionService : IDetectionService
{
    private readonly IUnitOfWork _uow;

    public DetectionService(IUnitOfWork uow) => _uow = uow;

    public async Task<PagedResult<DetectionDto>> GetAllAsync(DetectionFilterDto filter, CancellationToken ct = default)
    {
        var (items, total) = await _uow.Detections.GetPagedAsync(
            filter.CameraId, filter.ObjectType, filter.MinConf,
            filter.From, filter.To, filter.Page, filter.PageSize, ct);

        return new PagedResult<DetectionDto>(
            items.Select(d => d.ToDto()).ToList(),
            total, filter.Page, filter.PageSize);
    }

    public async Task<DetectionDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var detection = await _uow.Detections.GetByIdWithCameraAsync(id, ct)
            ?? throw new KeyNotFoundException($"Detection {id} not found");
        return detection.ToDto();
    }
}

// =============================================================================
// AlertService
// =============================================================================

public class AlertService : IAlertService
{
    public async Task<AlertDto> DismissAsync(Guid id, Guid userId, CancellationToken ct = default)
    {
        var alert = await _uow.Alerts.GetByIdWithDetailsAsync(id, ct)
            ?? throw new KeyNotFoundException($"Alert {id} not found");
        alert.Dismiss(userId);
        _uow.Alerts.Update(alert);
        await _uow.SaveChangesAsync(ct);
        await _audit.LogAsync(userId, AuditAction.ResolveAlert, "alert", id,
            newValues: new { Status = "Dismissed", Note = "Nhận diện nhầm" }, ct: ct);
        return alert.ToDto();
    }

    private readonly IUnitOfWork          _uow;
    private readonly IAuditLogService     _audit;
    private readonly ILogger<AlertService> _logger;

    public AlertService(IUnitOfWork uow, IAuditLogService audit, ILogger<AlertService> logger)
    {
        _uow    = uow;
        _audit  = audit;
        _logger = logger;
    }

    public async Task<PagedResult<AlertDto>> GetAllAsync(AlertFilterDto filter, CancellationToken ct = default)
    {
        var (items, total) = await _uow.Alerts.GetPagedAsync(
            filter.Status, filter.Severity, filter.CameraId,
            filter.Page, filter.PageSize, ct);

        return new PagedResult<AlertDto>(
            items.Select(a => a.ToDto()).ToList(),
            total, filter.Page, filter.PageSize);
    }

    public async Task<AlertDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var alert = await _uow.Alerts.GetByIdWithDetailsAsync(id, ct)
            ?? throw new KeyNotFoundException($"Alert {id} not found");
        return alert.ToDto();
    }

    // ── PUT /api/alerts/{id}/resolve ──────────────────────────────────────────
    public async Task<AlertDto> ResolveAsync(Guid id, ResolveAlertDto dto, Guid resolvedByUserId, CancellationToken ct = default)
    {
        var alert = await _uow.Alerts.GetByIdWithDetailsAsync(id, ct)
            ?? throw new KeyNotFoundException($"Alert {id} not found");

        alert.Resolve(resolvedByUserId, dto.ResolutionNote);
        _uow.Alerts.Update(alert);
        await _uow.SaveChangesAsync(ct);

        await _audit.LogAsync(resolvedByUserId, AuditAction.ResolveAlert, "alert", id,
            newValues: new { Status = "Resolved", dto.ResolutionNote }, ct: ct);

        _logger.LogInformation("Alert {Id} resolved by {UserId}", id, resolvedByUserId);
        return alert.ToDto();
    }

    // ── PUT /api/alerts/{id}/acknowledge ──────────────────────────────────────
    public async Task<AlertDto> AcknowledgeAsync(Guid id, Guid acknowledgedByUserId, CancellationToken ct = default)
    {
        var alert = await _uow.Alerts.GetByIdWithDetailsAsync(id, ct)
            ?? throw new KeyNotFoundException($"Alert {id} not found");

        alert.Acknowledge(acknowledgedByUserId);
        _uow.Alerts.Update(alert);
        await _uow.SaveChangesAsync(ct);

        await _audit.LogAsync(acknowledgedByUserId, AuditAction.AcknowledgeAlert, "alert", id, ct: ct);
        return alert.ToDto();
    }
}

// =============================================================================
// DashboardService
// =============================================================================

public class DashboardService : IDashboardService
{
    private readonly IUnitOfWork _uow;

    public DashboardService(IUnitOfWork uow) => _uow = uow;

    public async Task<DashboardStatisticsDto> GetStatisticsAsync(CancellationToken ct = default)
    {
        // Execute queries sequentially to prevent EF Core DbContext concurrent access exceptions
        var totalCameras      = await _uow.Cameras.CountTotalAsync(ct);
        var onlineCameras     = await _uow.Cameras.CountByStatusAsync(CameraStatus.Online, ct);
        var offlineCameras    = await _uow.Cameras.CountByStatusAsync(CameraStatus.Offline, ct);
        var errorCameras      = await _uow.Cameras.CountByStatusAsync(CameraStatus.Error, ct);
        var todayDetections   = await _uow.Detections.CountTodayAsync(ct);
        var totalDetections   = await _uow.Detections.CountTotalAsync(ct);
        var avgConfidence     = await _uow.Detections.GetAverageConfidenceAsync(ct);
        var activeAlerts      = await _uow.Alerts.CountActiveAsync(ct);
        var criticalAlerts    = await _uow.Alerts.CountBySeverityAsync(AlertSeverity.Critical, ct);
        var highAlerts        = await _uow.Alerts.CountBySeverityAsync(AlertSeverity.High, ct);
        var resolvedToday     = await _uow.Alerts.CountResolvedTodayAsync(ct);
        var recentDetections  = await _uow.Detections.GetRecentAsync(5, ct);
        var recentAlerts      = await _uow.Alerts.GetRecentAsync(5, ct);
        var trend             = await _uow.Detections.GetDailyTrendAsync(7, ct);

        var highConf = await _uow.Detections.GetPagedAsync(null, null, 0.80m, null, null, 1, int.MaxValue, ct);

        return new DashboardStatisticsDto(
            TotalCameras:             totalCameras,
            OnlineCameras:            onlineCameras,
            OfflineCameras:           offlineCameras,
            ErrorCameras:             errorCameras,
            TodayDetections:          todayDetections,
            TotalDetections:          totalDetections,
            HighConfidenceDetections: highConf.Total,
            AverageConfidence:        Math.Round(avgConfidence, 4),
            ActiveAlerts:             activeAlerts,
            CriticalAlerts:           criticalAlerts,
            HighAlerts:               highAlerts,
            ResolvedTodayAlerts:      resolvedToday,
            RecentDetections:         recentDetections
                .Select(d => new RecentDetectionDto(d.Id, d.Camera?.Name ?? "?", d.Camera?.Location ?? "?",
                    d.Confidence, d.ImageUrl, d.AiDetectedAt)).ToList(),
            RecentAlerts: recentAlerts
                .Select(a => new RecentAlertDto(a.Id, a.Severity.ToString(), a.Message,
                    a.Status.ToString(), a.CreatedAt)).ToList(),
            DetectionTrend: trend
                .Select(t => new DailyDetectionTrendDto(t.Date, t.Count, Math.Round(t.AvgConf, 4))).ToList()
        );
    }
}
