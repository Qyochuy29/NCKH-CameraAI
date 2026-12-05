using System.Net.Http.Headers;
using System.Security.Claims;
using AiCameraSystem.Application.Common.Interfaces;
using AiCameraSystem.Application.DTOs.Cameras;
using AiCameraSystem.Application.DTOs.Common;
using AiCameraSystem.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiCameraSystem.API.Controllers;

// =============================================================================
// CamerasController — Camera CRUD management
// =============================================================================

/// <summary>Camera management — create, list, update, delete CCTV cameras.</summary>
[ApiController]
[Route("api/cameras")]
[Authorize]
[Produces("application/json")]
public class CamerasController : ControllerBase
{
    private readonly ICameraService _cameras;
    private readonly ILogger<CamerasController> _logger;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ApplicationDbContext _db;
    private readonly string _mediaMtxBaseUrl;
    // Base URL của AI service — đọc từ cấu hình, fallback về địa chỉ mặc định khi chạy Docker
    private readonly string _aiServiceBaseUrl;

    public CamerasController(
        ICameraService cameras,
        ILogger<CamerasController> logger,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ApplicationDbContext db)
    {
        _cameras           = cameras;
        _logger            = logger;
        _httpClientFactory = httpClientFactory;
        _db = db;
        _mediaMtxBaseUrl = configuration["MediaMtx:BaseUrl"] ?? "http://127.0.0.1:8889";
        _aiServiceBaseUrl  = configuration["AiService:BaseUrl"] ?? "http://ai-service:8000";
    }

    /// <summary>List all cameras with optional filtering and pagination.</summary>
    /// <param name="status">Filter by status: Online | Offline | Error | Maintenance</param>
    /// <param name="search">Search by name or location (partial match)</param>
    /// <param name="page">Page number (default: 1)</param>
    /// <param name="pageSize">Items per page (default: 20, max: 100)</param>
    [HttpGet]
    [Authorize(Roles = "Admin,Manager,Viewer")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<CameraDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? status   = null,
        [FromQuery] string? search   = null,
        [FromQuery] int     page     = 1,
        [FromQuery] int     pageSize = 20,
        CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);  // Cap at 100 items per page
        var filter = new CameraFilterDto(status, search, page, pageSize, IncludeExamRooms: User.IsInRole("Admin"));
        var result = await _cameras.GetAllAsync(filter, ct);
        return Ok(ApiResponse<PagedResult<CameraDto>>.Ok(result));
    }

    /// <summary>Get a single camera by ID.</summary>
    /// <param name="id">Camera UUID</param>
    [HttpGet("{id:guid}")]
    [Authorize(Roles = "Admin,Manager,Viewer")]
    [ProducesResponseType(typeof(ApiResponse<CameraDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        if (await IsRestrictedExamCamera(id, ct)) return Forbid();
        var camera = await _cameras.GetByIdAsync(id, ct);
        return Ok(ApiResponse<CameraDto>.Ok(camera));
    }

    /// <summary>Create a new camera. Requires Admin or Manager role.</summary>
    [HttpPost]
    [Authorize(Roles = "Admin,Manager")]
    [ProducesResponseType(typeof(ApiResponse<CameraDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromBody] CreateCameraDto dto,
        CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        var camera = await _cameras.CreateAsync(dto, userId, ct);
        return CreatedAtAction(nameof(GetById), new { id = camera.Id },
            ApiResponse<CameraDto>.Ok(camera, "Camera created successfully"));
    }

    /// <summary>Update an existing camera. Requires Admin or Manager role.</summary>
    /// <param name="id">Camera UUID</param>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin,Manager")]
    [ProducesResponseType(typeof(ApiResponse<CameraDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateCameraDto dto,
        CancellationToken ct)
    {
        if (await IsRestrictedExamCamera(id, ct)) return Forbid();
        var userId = GetCurrentUserId();
        var camera = await _cameras.UpdateAsync(id, dto, userId, ct);
        return Ok(ApiResponse<CameraDto>.Ok(camera, "Camera updated successfully"));
    }

    /// <summary>Delete a camera and all associated detections. Requires Admin role.</summary>
    /// <param name="id">Camera UUID</param>
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        await _cameras.DeleteAsync(id, userId, ct);
        return NoContent();
    }

    /// <summary>Start AI processing for a camera.</summary>
    [HttpPost("{id:guid}/start-ai")]
    [Authorize(Roles = "Admin,Manager")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> StartAi(Guid id, CancellationToken ct)
    {
        if (await IsRestrictedExamCamera(id, ct)) return Forbid();
        var camera = await _cameras.GetByIdAsync(id, ct);
        if (camera == null) return NotFound(ApiResponse.Fail("Camera not found"));

        if (camera.SourceType == "Webcam") return BadRequest(ApiResponse.Fail("Bật webcam từ trang Live Monitoring trên laptop nguồn."));

        try
        {
            var client = _httpClientFactory.CreateClient();
            client.BaseAddress = new Uri(_aiServiceBaseUrl);
            // Chuyển tiếp JWT của người dùng hiện tại sang AI service
            if (Request.Headers.TryGetValue("Authorization", out var authHeader))
                client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", authHeader.ToString());
            
            var payload = new { camera_id = id.ToString(), rtsp_url = camera.RtspUrl };
            var response = await client.PostAsJsonAsync("/api/v1/streams/start", payload, ct);
            
            if (response.IsSuccessStatusCode)
            {
                return Ok(ApiResponse.Ok("AI processing started"));
            }
            
            var error = await response.Content.ReadAsStringAsync(ct);
            return BadRequest(ApiResponse.Fail($"Failed to start AI: {error}"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calling AI Service to start stream");
            return BadRequest(ApiResponse.Fail("Could not reach AI Service"));
        }
    }

    /// <summary>Stop AI processing for a camera.</summary>
    [HttpPost("{id:guid}/stop-ai")]
    [Authorize(Roles = "Admin,Manager")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> StopAi(Guid id, CancellationToken ct)
    {
        if (await IsRestrictedExamCamera(id, ct)) return Forbid();
        try
        {
            var client = _httpClientFactory.CreateClient();
            client.BaseAddress = new Uri(_aiServiceBaseUrl);
            // Chuyển tiếp JWT của người dùng hiện tại sang AI service
            if (Request.Headers.TryGetValue("Authorization", out var authHeader))
                client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", authHeader.ToString());
            
            var payload = new { camera_id = id.ToString() };
            var response = await client.PostAsJsonAsync("/api/v1/streams/stop", payload, ct);
            
            if (response.IsSuccessStatusCode)
            {
                return Ok(ApiResponse.Ok("AI processing stopped"));
            }
            
            var error = await response.Content.ReadAsStringAsync(ct);
            return BadRequest(ApiResponse.Fail($"Failed to stop AI: {error}"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calling AI Service to stop stream");
            return BadRequest(ApiResponse.Fail("Could not reach AI Service"));
        }
    }

    [HttpPost("{id:guid}/whep")]
    [Authorize(Roles = "Admin,Manager,Viewer")]
    [RequestSizeLimit(256_000)]
    public async Task<IActionResult> LegacyPreview(Guid id, CancellationToken ct)
    {
        if (await IsRestrictedExamCamera(id, ct)) return Forbid();
        if (!await _db.Cameras.AnyAsync(x => x.Id == id, ct)) return NotFound();
        using var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(12);
        using var offer = new StreamContent(Request.Body);
        offer.Headers.ContentType = new MediaTypeHeaderValue("application/sdp");
        try
        {
            using var answer = await client.PostAsync($"{_mediaMtxBaseUrl.TrimEnd('/')}/{id}/whep", offer, ct);
            if (!answer.IsSuccessStatusCode) return StatusCode((int)answer.StatusCode);
            return Content(await answer.Content.ReadAsStringAsync(ct), "application/sdp");
        }
        catch (HttpRequestException) { return StatusCode(StatusCodes.Status503ServiceUnavailable); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return StatusCode(StatusCodes.Status504GatewayTimeout);
        }
    }

    private Task<bool> IsRestrictedExamCamera(Guid id, CancellationToken ct) =>
        User.IsInRole("Admin") ? Task.FromResult(false)
            : _db.Cameras.AnyAsync(x => x.Id == id && x.ExamRoomId != null, ct);

    public record ValidateRtspDto(string RtspUrl);

    /// <summary>Validate RTSP URL by proxying to AI Service.</summary>
    [HttpPost("validate-rtsp")]
    [Authorize(Roles = "Admin,Manager")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ValidateRtsp([FromBody] ValidateRtspDto dto, CancellationToken ct)
    {
        try
        {
            var client = _httpClientFactory.CreateClient();
            client.BaseAddress = new Uri(_aiServiceBaseUrl);
            
            var payload = new { rtsp_url = dto.RtspUrl };
            var response = await client.PostAsJsonAsync("/api/v1/streams/validate-rtsp", payload, ct);
            
            if (response.IsSuccessStatusCode)
            {
                return Ok(ApiResponse.Ok("RTSP stream is accessible"));
            }
            
            var error = await response.Content.ReadAsStringAsync(ct);
            return BadRequest(ApiResponse.Fail($"RTSP validation failed: {error}"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calling AI Service to validate RTSP");
            return BadRequest(ApiResponse.Fail("Could not reach AI Service for validation"));
        }
    }

    private Guid GetCurrentUserId()
    {
        var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub")
            ?? throw new UnauthorizedAccessException("User ID not found in token");
        return Guid.Parse(idClaim);
    }
}
