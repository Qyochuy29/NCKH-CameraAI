using System.ComponentModel;
using System.Diagnostics;
using AiCameraSystem.Domain.Entities;
using AiCameraSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AiCameraSystem.API.Services;

public sealed class ExamCameraStreams(IConfiguration configuration, ILogger<ExamCameraStreams> logger)
{
    private readonly SemaphoreSlim _viewers = new(8);

    public static bool IsRtsp(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "rtsp" or "rtsps";

    public static IQueryable<Camera> AccessibleCameras(ApplicationDbContext db, Guid userId, Guid cameraId, DateTime now)
    {
        var users = db.Users.Where(u => u.Id == userId && u.Status == UserStatus.Active);
        return db.Cameras.Where(c => c.Id == cameraId && users.Any(u =>
            u.Role == UserRole.Admin ||
            (u.Role == UserRole.Invigilator && db.ExamSessions.Any(s =>
                s.RoomId == c.ExamRoomId && s.StartsAt <= now && now < s.EndsAt &&
                s.Assignments.Any(a => a.UserId == userId)))));
    }

    public bool TryAcquireViewer() => _viewers.Wait(0);
    public void ReleaseViewer() => _viewers.Release();

    public Process? Start(string url, bool singleFrame)
    {
        var start = new ProcessStartInfo(configuration["ExamCameras:FFmpegPath"] ?? "ffmpeg")
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
        };
        foreach (var argument in new[] { "-nostdin", "-hide_banner", "-loglevel", "error", "-rtsp_transport", "tcp",
            "-timeout", "5000000", "-analyzeduration", "1000000", "-probesize", "65536", "-fpsprobesize", "8",
            "-i", url, "-map", "0:v:0", "-an", "-threads", "1" })
            start.ArgumentList.Add(argument);
        string[] output = singleFrame
            ? ["-frames:v", "1", "-abort_on", "empty_output", "-f", "null", "-"]
            : ["-filter_threads", "1", "-vf", "fps=6,scale='min(960,iw)':-2", "-c:v", "mjpeg",
                "-q:v", "5", "-f", "mpjpeg", "-flush_packets", "1", "-boundary_tag", "frame", "pipe:1"];
        foreach (var argument in output) start.ArgumentList.Add(argument);

        try
        {
            var process = Process.Start(start);
            process?.BeginErrorReadLine();
            return process;
        }
        catch (Win32Exception ex)
        {
            logger.LogDebug("Could not start FFmpeg (OS error {Error}).", ex.NativeErrorCode);
            return null;
        }
    }

    public static void Stop(Process process)
    {
        try
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException) { }
    }
}

public sealed class ExamCameraHealthWorker(
    IServiceScopeFactory scopes, ExamCameraStreams streams, ILogger<ExamCameraHealthWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var interval = new PeriodicTimer(TimeSpan.FromSeconds(20));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var cameras = await db.Cameras.AsNoTracking()
                    .Where(c => c.SourceType == "Rtsp" && c.Status != CameraStatus.Maintenance && c.RtspUrl != null)
                    .Select(c => new { c.Id, c.RtspUrl }).ToListAsync(stoppingToken);
                await Parallel.ForEachAsync(cameras, new ParallelOptions
                {
                    MaxDegreeOfParallelism = 3, CancellationToken = stoppingToken
                }, async (camera, ct) =>
                {
                    if (!ExamCameraStreams.IsRtsp(camera.RtspUrl)) return;
                    using var process = streams.Start(camera.RtspUrl!, singleFrame: true);
                    if (process is null) return;
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    timeout.CancelAfter(TimeSpan.FromSeconds(8));
                    var online = false;
                    try
                    {
                        await process.WaitForExitAsync(timeout.Token);
                        online = process.ExitCode == 0;
                    }
                    catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
                    finally { ExamCameraStreams.Stop(process); }

                    var now = DateTime.UtcNow;
                    await using var updateScope = scopes.CreateAsyncScope();
                    await updateScope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Cameras
                        .Where(x => x.Id == camera.Id && x.RtspUrl == camera.RtspUrl && x.Status != CameraStatus.Maintenance)
                        .ExecuteUpdateAsync(x => x
                            .SetProperty(c => c.Status, online ? CameraStatus.Online : CameraStatus.Offline)
                            .SetProperty(c => c.LastSeenAt, c => online ? now : c.LastSeenAt), ct);
                });
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Exam camera status check failed.");
            }
        }
        while (await interval.WaitForNextTickAsync(stoppingToken));
    }
}
