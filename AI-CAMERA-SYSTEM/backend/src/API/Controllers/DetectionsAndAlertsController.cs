using AiCameraSystem.Application.Common.Interfaces;
using AiCameraSystem.Application.DTOs.Alerts;
using AiCameraSystem.Application.DTOs.Common;
using AiCameraSystem.Application.DTOs.Dashboard;
using AiCameraSystem.Application.DTOs.Detections;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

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
public class AlertsController : ControllerBase
{
    private readonly IAlertService _alerts;
    private readonly Microsoft.AspNetCore.SignalR.IHubContext<AiCameraSystem.API.Hubs.AlertHub, AiCameraSystem.API.Hubs.IAlertHubClient> _hub;

    public AlertsController(IAlertService alerts, Microsoft.AspNetCore.SignalR.IHubContext<AiCameraSystem.API.Hubs.AlertHub, AiCameraSystem.API.Hubs.IAlertHubClient> hub)
    { _alerts = alerts; _hub = hub; }

    [HttpPut("{id:guid}/dismiss")]
    [Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> Dismiss(Guid id, CancellationToken ct)
    {
        var alert = await _alerts.DismissAsync(id, GetCurrentUserId(), ct);
        await _hub.Clients.All.AlertUpdated(alert);
        return Ok(ApiResponse<AlertDto>.Ok(alert, "Đã đánh dấu nhận diện nhầm"));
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
    [Authorize(Roles = "Admin,Manager,Viewer")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<AlertDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? status   = null,
        [FromQuery] string? severity = null,
        [FromQuery] Guid?   cameraId = null,
        [FromQuery] int     page     = 1,
        [FromQuery] int     pageSize = 20,
        CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);
        var filter = new AlertFilterDto(status, severity, cameraId, page, pageSize);
        var result = await _alerts.GetAllAsync(filter, ct);
        return Ok(ApiResponse<PagedResult<AlertDto>>.Ok(result));
    }

    /// <summary>Get a single alert by ID with full detection details.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Roles = "Admin,Manager,Viewer")]
    [ProducesResponseType(typeof(ApiResponse<AlertDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var alert = await _alerts.GetByIdAsync(id, ct);
        return Ok(ApiResponse<AlertDto>.Ok(alert));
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
        var userId = GetCurrentUserId();
        var alert  = await _alerts.AcknowledgeAsync(id, userId, ct);
        await _hub.Clients.All.AlertUpdated(alert);
        return Ok(ApiResponse<AlertDto>.Ok(alert, "Alert acknowledged"));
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
        var userId = GetCurrentUserId();
        var alert  = await _alerts.ResolveAsync(id, dto, userId, ct);
        await _hub.Clients.All.AlertUpdated(alert);
        return Ok(ApiResponse<AlertDto>.Ok(alert, "Alert resolved"));
    }

    private Guid GetCurrentUserId()
    {
        var idClaim = User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub")
            ?? throw new UnauthorizedAccessException();
        return Guid.Parse(idClaim);
    }
}
