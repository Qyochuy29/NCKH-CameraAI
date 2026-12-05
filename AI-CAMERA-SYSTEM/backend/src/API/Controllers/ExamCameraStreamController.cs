using System.Globalization;
using System.Security.Claims;
using AiCameraSystem.API.Services;
using AiCameraSystem.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiCameraSystem.API.Controllers;

[ApiController]
[Route("api/exams/cameras/{id:guid}/stream")]
[Authorize(Roles = "Admin,Invigilator")]
public sealed class ExamCameraStreamController(
    ApplicationDbContext db, ExamCameraStreams streams, IServiceScopeFactory scopes) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Stream(Guid id, CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var camera = await ExamCameraStreams.AccessibleCameras(db, userId, id, DateTime.UtcNow)
            .Select(c => new { c.SourceType, c.RtspUrl }).SingleOrDefaultAsync(ct);
        if (camera is null) return Forbid();
        if (camera.SourceType != "Rtsp" || !ExamCameraStreams.IsRtsp(camera.RtspUrl))
            return NotFound();
        if (!streams.TryAcquireViewer()) return StatusCode(StatusCodes.Status429TooManyRequests);
        try
        {
            using var process = streams.Start(camera.RtspUrl!, singleFrame: false);
            if (process is null) return StatusCode(StatusCodes.Status503ServiceUnavailable);
            using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(ct);
            if (long.TryParse(User.FindFirstValue("exp"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var expires))
            {
                var remaining = DateTimeOffset.FromUnixTimeSeconds(expires) - DateTimeOffset.UtcNow;
                if (remaining <= TimeSpan.Zero)
                {
                    ExamCameraStreams.Stop(process);
                    return Unauthorized();
                }
                lifetime.CancelAfter(remaining);
            }
            using var stopOnCancellation = lifetime.Token.Register(() => ExamCameraStreams.Stop(process));
            var watch = WatchAccess(id, userId, camera.RtspUrl!, lifetime);
            try
            {
                var buffer = new byte[32 * 1024];
                var output = process.StandardOutput.BaseStream;
                var read = await output.ReadAsync(buffer, lifetime.Token).AsTask().WaitAsync(TimeSpan.FromSeconds(10), lifetime.Token);
                if (read == 0) return StatusCode(StatusCodes.Status503ServiceUnavailable);
                Response.ContentType = "multipart/x-mixed-replace; boundary=frame";
                Response.Headers.CacheControl = "private, no-store";
                Response.Headers["X-Accel-Buffering"] = "no";
                while (read > 0)
                {
                    await Response.Body.WriteAsync(buffer.AsMemory(0, read), lifetime.Token);
                    await Response.Body.FlushAsync(lifetime.Token);
                    read = await output.ReadAsync(buffer, lifetime.Token);
                }
                return new EmptyResult();
            }
            catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
            {
                return Response.HasStarted || ct.IsCancellationRequested ? new EmptyResult() : Forbid();
            }
            catch (TimeoutException) { return StatusCode(StatusCodes.Status503ServiceUnavailable); }
            finally
            {
                lifetime.Cancel();
                ExamCameraStreams.Stop(process);
                await watch;
            }
        }
        finally { streams.ReleaseViewer(); }
    }

    private async Task WatchAccess(Guid cameraId, Guid userId, string url, CancellationTokenSource lifetime)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            while (await timer.WaitForNextTickAsync(lifetime.Token))
            {
                await using var scope = scopes.CreateAsyncScope();
                var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                if (!await ExamCameraStreams.AccessibleCameras(database, userId, cameraId, DateTime.UtcNow)
                    .AnyAsync(c => c.RtspUrl == url, lifetime.Token))
                {
                    lifetime.Cancel();
                    return;
                }
            }
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception) { lifetime.Cancel(); }
    }
}
