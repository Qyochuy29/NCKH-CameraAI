using AiCameraSystem.Application.Common.Interfaces;
using AiCameraSystem.Application.DTOs.Alerts;
using AiCameraSystem.Application.DTOs.Common;
using AiCameraSystem.Application.DTOs.Dashboard;
using AiCameraSystem.Application.DTOs.Detections;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.ComponentModel.DataAnnotations;
using AiCameraSystem.API.Services;
using AiCameraSystem.Domain.Entities;
using AiCameraSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AiCameraSystem.API.Controllers;

// =============================================================================
// DetectionsController — Query detection history
// =============================================================================

/// <summary>Detection events — query phone detection history from YOLO inference.</summary>
[ApiController]
[Route("api/detections")]
[Authorize]
[Produces("application/json")]
public class DetectionsController : ControllerBase
{
    private readonly IDetectionService _detections;

    public DetectionsController(IDetectionService detections) => _detections = detections;

    /// <summary>
    /// List detections with optional filtering by camera, confidence, object type, and time range.
    /// </summary>
    /// <param name="cameraId">Filter by camera UUID</param>
    /// <param name="objectType">Filter by object type: CellPhone | Person | Unknown</param>
    /// <param name="minConf">Minimum confidence threshold (0.0–1.0)</param>
    /// <param name="from">Start of time range (UTC ISO 8601)</param>
    /// <param name="to">End of time range (UTC ISO 8601)</param>
    /// <param name="page">Page number (default: 1)</param>
    /// <param name="pageSize">Items per page (default: 20, max: 100)</param>
    [HttpGet]
    [Authorize(Roles = "Admin,Manager,Viewer")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<DetectionDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] Guid?     cameraId   = null,
        [FromQuery] string?   objectType = null,
        [FromQuery] decimal?  minConf    = null,
        [FromQuery] DateTime? from       = null,
        [FromQuery] DateTime? to         = null,
        [FromQuery] int       page       = 1,
        [FromQuery] int       pageSize   = 20,
        CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);
        var filter = new DetectionFilterDto(cameraId, objectType, minConf, from, to, page, pageSize);
        var result = await _detections.GetAllAsync(filter, ct);
        return Ok(ApiResponse<PagedResult<DetectionDto>>.Ok(result));
    }

    /// <summary>Get a single detection event by ID.</summary>
    /// <param name="id">Detection UUID</param>
    [HttpGet("{id:guid}")]
    [Authorize(Roles = "Admin,Manager,Viewer")]
    [ProducesResponseType(typeof(ApiResponse<DetectionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var detection = await _detections.GetByIdAsync(id, ct);
        return Ok(ApiResponse<DetectionDto>.Ok(detection));
    }
}

// =============================================================================
// AlertsController — Alert management and resolution
// =============================================================================

/// <summary>Alerts — list, acknowledge, and resolve phone detection alerts.</summary>
[ApiController]
[Route("api/alerts")]
[Authorize]
[Produces("application/json")]
public class AlertsController(IAlertService alerts, ApplicationDbContext db, ExamAlertAccess access) : ControllerBase
{
    [HttpPut("{id:guid}/dismiss")]
    [Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> Dismiss(Guid id, CancellationToken ct)
    {
        return await ApplyDecision(id, userId => alerts.DismissAsync(id, userId, ct), ct);
    }

    /// <summary>
    /// List alerts with optional filtering by status, severity, and camera.
    /// </summary>
    /// <param name="status">Filter by status: Open | Acknowledged | Resolved | Dismissed</param>
    /// <param name="severity">Filter by severity: Low | Medium | High | Critical</param>
    /// <param name="cameraId">Filter by camera UUID</param>
    /// <param name="page">Page number</param>
    /// <param name="pageSize">Items per page (max: 100)</param>
    [HttpGet]
    [Authorize(Roles = "Admin,Manager,Viewer,Invigilator")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<AlertDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? status   = null,
        [FromQuery] string? severity = null,
        [FromQuery] Guid?   cameraId = null,
        [FromQuery] int     page     = 1,
        [FromQuery] int     pageSize = 20,
        CancellationToken ct = default)
    {
        pageSize = Math.Clamp(pageSize, 1, 100);
        page = Math.Clamp(page, 1, int.MaxValue / pageSize);
        var userId = GetCurrentUserId();
        var query = access.VisibleAlerts(userId);
        if (Enum.TryParse<AlertStatus>(status, true, out var alertStatus)) query = query.Where(a => a.Status == alertStatus);
        if (Enum.TryParse<AlertSeverity>(severity, true, out var alertSeverity)) query = query.Where(a => a.Severity == alertSeverity);
        if (cameraId.HasValue) query = query.Where(a => a.Detection != null && a.Detection.CameraId == cameraId);
        var total = await query.CountAsync(ct);
        var items = await WithDetails(query).OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(ApiResponse<PagedResult<AlertDto>>.Ok(new(items.Select(a => a.ToDto()).ToList(), total, page, pageSize)));
    }

    /// <summary>Get a single alert by ID with full detection details.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Roles = "Admin,Manager,Viewer,Invigilator")]
    [ProducesResponseType(typeof(ApiResponse<AlertDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var alert = await WithDetails(access.VisibleAlerts(GetCurrentUserId())).SingleOrDefaultAsync(a => a.Id == id, ct);
        return alert is null ? NotFound() : Ok(ApiResponse<AlertDto>.Ok(alert.ToDto()));
    }

    /// <summary>Acknowledge an open alert. Requires Manager or Admin role.</summary>
    /// <param name="id">Alert UUID</param>
    [HttpPut("{id:guid}/acknowledge")]
    [Authorize(Roles = "Admin,Manager")]
    [ProducesResponseType(typeof(ApiResponse<AlertDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Acknowledge(Guid id, CancellationToken ct)
    {
        return await ApplyDecision(id, userId => alerts.AcknowledgeAsync(id, userId, ct), ct);
    }

    /// <summary>Resolve an alert with an optional resolution note. Requires Manager or Admin role.</summary>
    /// <param name="id">Alert UUID</param>
    [HttpPut("{id:guid}/resolve")]
    [Authorize(Roles = "Admin,Manager")]
    [ProducesResponseType(typeof(ApiResponse<AlertDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Resolve(
        Guid id,
        [FromBody] ResolveAlertDto dto,
        CancellationToken ct)
    {
        return await ApplyDecision(id, userId => alerts.ResolveAsync(id, dto, userId, ct), ct);
    }

    public record ReviewRequest([Required] string Verdict, [StringLength(1000)] string? Note);

    [HttpPut("{id:guid}/review"), Authorize(Roles = "Invigilator")]
    public async Task<IActionResult> SubmitReview(Guid id, ReviewRequest request, CancellationToken ct)
    {
        if (request.Verdict is not ("Violation" or "FalseAlarm"))
            return BadRequest(ApiResponse.Fail("Kết quả xác minh không hợp lệ."));
        var userId = GetCurrentUserId();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await LockAlert(id, ct);
        var alert = await WithDetails(access.VisibleAlerts(userId)).SingleOrDefaultAsync(a => a.Id == id, ct);
        if (alert is null) return NotFound();
        if (alert.Status is AlertStatus.Resolved or AlertStatus.Dismissed)
            return Conflict(ApiResponse.Fail("Admin đã kết luận cảnh báo này."));
        var reviewerName = await db.Users.Where(x => x.Id == userId).Select(x => x.FullName).SingleAsync(ct);
        var review = await db.ExamAlertReviews.FindAsync([id, userId], ct);
        if (review is null)
        {
            review = new ExamAlertReview { AlertId = id, ReviewerId = userId };
            db.ExamAlertReviews.Add(review);
        }
        review.ReviewerName = reviewerName;
        review.Verdict = request.Verdict;
        review.Note = request.Note?.Trim();
        review.ReviewedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        var dto = alert.ToDto() with { Reviews = [new(userId, reviewerName, review.Verdict, review.Note, review.ReviewedAt)] };
        await access.PublishAsync(dto, updated: true);
        return Ok(ApiResponse<AlertDto>.Ok(dto));
    }

    private IQueryable<Alert> WithDetails(IQueryable<Alert> query)
    {
        var userId = GetCurrentUserId();
        var admin = User.IsInRole("Admin");
        return query.AsNoTracking().Include(a => a.Detection).ThenInclude(d => d!.Camera)
            .Include(a => a.AcknowledgedByUser).Include(a => a.ResolvedByUser)
            .Include(a => a.ExamReviews.Where(review => admin || review.ReviewerId == userId));
    }

    private Task LockAlert(Guid id, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM alerts WHERE id = {id} FOR UPDATE", ct);

    private async Task<IActionResult> ApplyDecision(Guid id, Func<Guid, Task<AlertDto>> decide, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await LockAlert(id, ct);
        if (!await access.VisibleAlerts(userId).AnyAsync(a => a.Id == id, ct)) return NotFound();
        var alert = await decide(userId);
        await transaction.CommitAsync(ct);
        await access.PublishAsync(alert, updated: true);
        return Ok(ApiResponse<AlertDto>.Ok(alert));
    }

    private Guid GetCurrentUserId()
    {
        var idClaim = User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub")
            ?? throw new UnauthorizedAccessException();
        return Guid.Parse(idClaim);
    }
}
