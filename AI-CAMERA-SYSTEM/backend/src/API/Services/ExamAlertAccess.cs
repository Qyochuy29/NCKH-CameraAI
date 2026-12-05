using AiCameraSystem.API.Hubs;
using AiCameraSystem.Application.DTOs.Alerts;
using AiCameraSystem.Application.DTOs.Detections;
using AiCameraSystem.Domain.Entities;
using AiCameraSystem.Infrastructure.Persistence;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace AiCameraSystem.API.Services;

public sealed class ExamAlertAccess(ApplicationDbContext db, IHubContext<AlertHub, IAlertHubClient> hub,
    ILogger<ExamAlertAccess> logger)
{
    private IQueryable<ExamSession> ActiveSessions(DateTime now) =>
        db.ExamSessions.Where(x => x.StartsAt <= now && now < x.EndsAt);

    public IQueryable<Alert> VisibleAlerts(Guid userId)
    {
        var active = ActiveSessions(DateTime.UtcNow);
        return db.Alerts.Where(alert => db.Users.Any(user => user.Id == userId && user.Status == UserStatus.Active &&
            (user.Role == UserRole.Admin ||
             ((user.Role == UserRole.Manager || user.Role == UserRole.Viewer) && alert.ExamRoomName == null &&
                (alert.Detection == null || alert.Detection.Camera.ExamRoomId == null)) ||
             (user.Role == UserRole.Invigilator && active.Any(session => session.Id == alert.ExamSessionId &&
                session.RoomId == alert.ExamRoomId &&
                session.Assignments.Any(assignment => assignment.UserId == userId))))));
    }

    public async Task CaptureRoomAsync(Alert alert, Guid cameraId, DateTime detectedAt, CancellationToken ct)
    {
        var assignment = await db.ExamCameraAssignments.Where(x => x.CameraId == cameraId &&
                x.LinkedAt <= detectedAt && (x.UnlinkedAt == null || detectedAt < x.UnlinkedAt))
            .Select(x => new { x.RoomId, RoomName = x.Room.Name }).SingleOrDefaultAsync(ct);
        if (assignment is null) return;
        alert.ExamRoomId = assignment.RoomId;
        alert.ExamRoomName = assignment.RoomName;
        alert.ExamSessionId = await db.ExamSessions.Where(x => x.RoomId == assignment.RoomId &&
                x.StartsAt <= detectedAt && detectedAt < x.EndsAt)
            .Select(x => (Guid?)x.Id).SingleOrDefaultAsync(ct);
    }

    public async Task PublishAsync(AlertDto dto, DetectionDto? detection = null, bool updated = false)
    {
        try
        {
            var scope = await db.Alerts.Where(x => x.Id == dto.Id).Select(x => new
            {
                x.ExamSessionId,
                x.ExamRoomId,
                IsExam = x.ExamRoomName != null || (x.Detection != null && x.Detection.Camera.ExamRoomId != null)
            }).SingleAsync();
            var active = ActiveSessions(DateTime.UtcNow);
            var recipients = await db.Users.Where(user => user.Status == UserStatus.Active &&
                    (user.Role == UserRole.Admin ||
                     (!scope.IsExam && (user.Role == UserRole.Manager || user.Role == UserRole.Viewer)) ||
                     (user.Role == UserRole.Invigilator && scope.ExamSessionId != null &&
                         active.Any(session => session.Id == scope.ExamSessionId && session.RoomId == scope.ExamRoomId &&
                             session.Assignments.Any(assignment => assignment.UserId == user.Id)))))
                .Select(user => user.Id).ToListAsync();
            var clients = hub.Clients.Users(recipients.Select(id => id.ToString()).ToList());
            if (updated)
            {
                // Fetch review contents through the scoped API. Other invigilators' notes stay private.
                await clients.AlertUpdated(dto with { Reviews = [] });
            }
            else
            {
                if (detection is not null) await clients.ReceiveDetection(detection);
                await clients.ReceiveAlert(dto);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Alert {AlertId} stored, but live notification could not be delivered.", dto.Id);
        }
    }
}
