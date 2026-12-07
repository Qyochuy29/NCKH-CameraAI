using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AiCameraSystem.API.Services;
using AiCameraSystem.Application.DTOs.Alerts;
using AiCameraSystem.Application.DTOs.Common;
using AiCameraSystem.Application.DTOs.Detections;
using AiCameraSystem.Domain.Entities;
using AiCameraSystem.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiCameraSystem.API.Controllers;

public record WebcamSourceRequest(Guid SourceKey, [Required, StringLength(100, MinimumLength = 1)] string Name);

[ApiController, Route("api/webcam/sources"), Authorize(Roles = "Admin,Manager,Viewer")]
public class WebcamSourcesController(ApplicationDbContext db) : ControllerBase
{
    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
    private static object Source(Camera camera) => new { cameraId = camera.Id, camera.Name, camera.SourceKey };

    [HttpPost]
    public async Task<IActionResult> Register(WebcamSourceRequest request, CancellationToken ct)
    {
        if (request.SourceKey == Guid.Empty || string.IsNullOrWhiteSpace(request.Name)) return BadRequest();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var key = $"webcam:{UserId}:{request.SourceKey}";
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", ct);
        var camera = await db.Cameras.FirstOrDefaultAsync(c => c.OwnerUserId == UserId && c.SourceKey == request.SourceKey, ct);
        if (camera is null)
        {
            camera = Camera.CreateWebcam(request.Name, UserId, request.SourceKey);
            db.Cameras.Add(camera);
        }
        camera.RecordHeartbeat();
        camera.SetStatus(CameraStatus.Online);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Ok(ApiResponse<object>.Ok(Source(camera)));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var camera = await db.Cameras.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id && c.SourceType == "Webcam" && c.OwnerUserId == UserId, ct);
        return camera is null ? NotFound() : Ok(ApiResponse<object>.Ok(Source(camera)));
    }
}

public record IncidentCreateRequest(Guid EventId, Guid CameraId, DateTimeOffset StartedAt,
    DateTimeOffset ConfirmedAt, DateTimeOffset DetectedAt, DateTimeOffset LastSeenAt,
    DateTimeOffset? EndedAt, decimal Confidence, JsonElement BoundingBoxes,
    [Required, MaxLength(3_000_000)] string ImageBase64);
public record IncidentProgressRequest(DateTimeOffset LastSeenAt, DateTimeOffset? EndedAt);

/// <summary>Private AI ingestion, authenticated using a separate machine secret.</summary>
[ApiController, Route("api/ai/incidents"), AllowAnonymous]
public class IncidentIngestController(ApplicationDbContext db, IConfiguration config,
    ExamAlertAccess access, IWebHostEnvironment environment) : ControllerBase
{
    private bool IsTrusted()
    {
        var expected = config["Webcam:IngestSecret"];
        var actual = Request.Headers["X-AI-Ingest-Key"].ToString();
        return !string.IsNullOrEmpty(expected) && expected.Length >= 32 &&
            CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(actual));
    }

    private string EvidenceDirectory => Path.GetFullPath(config["Evidence:Directory"] ?? Path.Combine(environment.ContentRootPath, "App_Data", "evidence"));

    [HttpPost, RequestSizeLimit(4_500_000)]
    public async Task<IActionResult> Create(IncidentCreateRequest body, CancellationToken ct)
    {
        if (!IsTrusted()) return Unauthorized();
        var now = DateTimeOffset.UtcNow;
        var confirmationSeconds = config.GetValue("Webcam:ConfirmationSeconds", 2.0);
        if (body.EventId == Guid.Empty || body.CameraId == Guid.Empty || body.Confidence is < 0 or > 1 ||
            !double.IsFinite(confirmationSeconds) || confirmationSeconds <= 0 ||
            (body.ConfirmedAt - body.StartedAt).TotalSeconds < confirmationSeconds || body.LastSeenAt < body.StartedAt ||
            body.DetectedAt < body.StartedAt || body.DetectedAt > body.LastSeenAt || body.ConfirmedAt > now.AddMinutes(1) ||
            body.EndedAt.HasValue && body.EndedAt < body.LastSeenAt || body.BoundingBoxes.ValueKind != JsonValueKind.Array ||
            body.BoundingBoxes.GetArrayLength() is < 1 or > 100)
            return BadRequest(new { message = "Invalid confirmed incident" });
        byte[] image;
        try { image = Convert.FromBase64String(body.ImageBase64); }
        catch (FormatException) { return BadRequest(new { message = "Invalid evidence image" }); }
        if (image.Length is < 4 or > 2_200_000 || image[0] != 0xff || image[1] != 0xd8 || image[^2] != 0xff || image[^1] != 0xd9)
            return BadRequest(new { message = "Evidence must be a bounded JPEG image" });
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var key = $"incident:{body.EventId}";
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", ct);
        var existing = await db.Alerts.Include(a => a.Detection!).ThenInclude(d => d.Camera)
            .FirstOrDefaultAsync(a => a.Detection != null && a.Detection.EventId == body.EventId, ct);
        if (existing is not null)
        {
            if (existing.Detection!.CameraId != body.CameraId) return Conflict();
            // A retry may also carry a later heartbeat or the final end time.
            // Merge it even when the original create response was lost.
            existing.Detection.UpdateIncident(existing.Detection.StartedAt ?? body.StartedAt.UtcDateTime,
                body.LastSeenAt.UtcDateTime, body.EndedAt?.UtcDateTime);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Ok(new { eventId = body.EventId, alert = existing.ToDto(), created = false });
        }
        var camera = await db.Cameras.FindAsync([body.CameraId], ct);
        if (camera is null) return NotFound(new { message = "Camera source not found" });
        Directory.CreateDirectory(EvidenceDirectory);
        var path = Path.Combine(EvidenceDirectory, $"{body.EventId:N}.jpg");
        if (!System.IO.File.Exists(path))
        {
            var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                await System.IO.File.WriteAllBytesAsync(temporary, image, ct);
                System.IO.File.Move(temporary, path, overwrite: false);
            }
            finally { if (System.IO.File.Exists(temporary)) System.IO.File.Delete(temporary); }
        }
        var detection = Detection.Create(body.EventId, camera.Id, body.Confidence,
            body.BoundingBoxes.GetRawText(), body.DetectedAt.UtcDateTime, now.UtcDateTime,
            imageUrl: $"/api/evidence/{body.EventId}");
        detection.UpdateIncident(body.StartedAt.UtcDateTime, body.LastSeenAt.UtcDateTime, body.EndedAt?.UtcDateTime);
        var alert = Alert.Create(detection.Id, AlertSeverity.Medium, "Phát hiện điện thoại ổn định trong vùng giám sát");
        await access.CaptureRoomAsync(alert, camera.Id, body.DetectedAt.UtcDateTime, ct);
        db.Detections.Add(detection);
        db.Alerts.Add(alert);
        camera.RecordHeartbeat();
        camera.SetStatus(CameraStatus.Online);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        // Navigation is populated by EF relationship fixup for the saved source/detection.
        var dto = alert.ToDto();
        await access.PublishAsync(dto, detection.ToDto());
        return Ok(new { eventId = body.EventId, alert = dto, created = true });
    }

    [HttpPut("{eventId:guid}")]
    public async Task<IActionResult> Progress(Guid eventId, IncidentProgressRequest body, CancellationToken ct)
    {
        if (!IsTrusted()) return Unauthorized();
        var detection = await db.Detections.FirstOrDefaultAsync(d => d.EventId == eventId, ct);
        if (detection is null) return NotFound();
        if (!detection.StartedAt.HasValue || body.LastSeenAt.UtcDateTime < detection.StartedAt ||
            body.LastSeenAt > DateTimeOffset.UtcNow.AddMinutes(1) || body.EndedAt.HasValue && body.EndedAt < body.LastSeenAt)
            return BadRequest();
        detection.UpdateIncident(detection.StartedAt.Value, body.LastSeenAt.UtcDateTime, body.EndedAt?.UtcDateTime);
        await db.SaveChangesAsync(ct);
        return Ok(new { eventId, detection.LastSeenAt, detection.EndedAt });
    }
}

[ApiController, Route("api/evidence"), Authorize(Roles = "Admin,Manager,Viewer,Invigilator")]
public class EvidenceController(IConfiguration config,
    IWebHostEnvironment environment, ExamAlertAccess access) : ControllerBase
{
    [HttpGet("{eventId:guid}")]
    public async Task<IActionResult> Get(Guid eventId, CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var expected = $"/api/evidence/{eventId}";
        if (!await access.VisibleAlerts(userId).AnyAsync(a =>
            a.Detection != null && a.Detection.EventId == eventId && a.Detection.ImageUrl == expected, ct)) return NotFound();
        var directory = Path.GetFullPath(config["Evidence:Directory"] ?? Path.Combine(environment.ContentRootPath, "App_Data", "evidence"));
        var path = Path.Combine(directory, $"{eventId:N}.jpg");
        if (!System.IO.File.Exists(path)) return NotFound();
        Response.Headers.CacheControl = "private, no-store";
        return PhysicalFile(path, "image/jpeg");
    }
}
