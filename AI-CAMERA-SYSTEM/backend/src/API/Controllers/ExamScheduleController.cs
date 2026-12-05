using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using AiCameraSystem.Application.DTOs.Common;
using AiCameraSystem.Domain.Entities;
using AiCameraSystem.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AiCameraSystem.API.Controllers;

[ApiController]
[Route("api/exams")]
[Authorize(Roles = "Admin,Invigilator")]
public class ExamScheduleController(ApplicationDbContext db) : ControllerBase
{
    public record RoomRequest([Required, StringLength(100)] string Name);
    public record CameraRoomRequest(Guid? RoomId);
    public record SessionRequest(
        Guid RoomId, [Required, StringLength(160)] string Subject,
        DateTimeOffset StartsAt, DateTimeOffset EndsAt, [Required] Guid[] InvigilatorIds);

    [HttpGet("rooms"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Rooms(CancellationToken ct) =>
        Ok(await db.ExamRooms.OrderBy(x => x.Name).Select(x => new { x.Id, x.Name }).ToListAsync(ct));

    [HttpPost("rooms"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateRoom(RoomRequest request, CancellationToken ct)
    {
        var room = new ExamRoom { Name = request.Name.Trim().ToUpperInvariant() };
        db.ExamRooms.Add(room);
        return await SaveAsync(room, ct);
    }

    [HttpPut("rooms/{id:guid}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> RenameRoom(Guid id, RoomRequest request, CancellationToken ct)
    {
        var room = await db.ExamRooms.FindAsync([id], ct);
        if (room is null) return NotFound();
        room.Name = request.Name.Trim().ToUpperInvariant();
        return await SaveAsync(room, ct);
    }

    [HttpGet("invigilators"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Invigilators(CancellationToken ct) =>
        Ok(await db.Users.Where(x => x.Role == UserRole.Invigilator && x.Status == UserStatus.Active)
            .OrderBy(x => x.FullName).Select(x => new { x.Id, x.FullName, x.Username }).ToListAsync(ct));

    [HttpGet("cameras"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Cameras(CancellationToken ct) =>
        Ok(await db.Cameras.OrderBy(x => x.Name)
            .Select(x => new { x.Id, x.Name, x.Location, x.ExamRoomId, x.Status, x.LastSeenAt, x.SourceType })
            .ToListAsync(ct));

    [HttpPut("cameras/{id:guid}/room"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> SetCameraRoom(Guid id, CameraRoomRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM cameras WHERE id = {id} FOR UPDATE", ct);
        var camera = await db.Cameras.FindAsync([id], ct);
        if (camera is null) return NotFound();
        if (camera.ExamRoomId == request.RoomId) return NoContent();
        if (request.RoomId is not null)
        {
            if (camera.SourceType != "Rtsp")
                return BadRequest(ApiResponse.Fail("Chỉ camera RTSP có thể gắn vào phòng thi."));
            if (!await db.ExamRooms.AnyAsync(x => x.Id == request.RoomId, ct))
                return BadRequest(ApiResponse.Fail("Phòng thi không tồn tại."));
        }
        var now = DateTime.UtcNow;
        var current = await db.ExamCameraAssignments.SingleOrDefaultAsync(x => x.CameraId == id && x.UnlinkedAt == null, ct);
        if (current is not null)
        {
            current.UnlinkedAt = now;
            await db.SaveChangesAsync(ct);
        }
        camera.ExamRoomId = request.RoomId;
        if (request.RoomId is Guid roomId)
            db.ExamCameraAssignments.Add(new ExamCameraAssignment { CameraId = id, RoomId = roomId, LinkedAt = now });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    [HttpGet("sessions"), Authorize(Roles = "Admin")]
    public Task<IActionResult> AllSessions(DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct) =>
        ReadSessions(from, to, isAdminList: true, ct);

    [HttpGet("my-sessions")]
    public Task<IActionResult> MySessions(DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct) =>
        ReadSessions(from, to, isAdminList: false, ct);

    private async Task<IActionResult> ReadSessions(DateTimeOffset? from, DateTimeOffset? to, bool isAdminList, CancellationToken ct)
    {
        var start = from?.UtcDateTime ?? DateTime.UtcNow.Date;
        var end = to?.UtcDateTime ?? start.AddDays(31);
        if (end <= start || end - start > TimeSpan.FromDays(32))
            return BadRequest(ApiResponse.Fail("Khoảng tra cứu tối đa 32 ngày."));

        var sessions = db.ExamSessions.AsNoTracking().Where(x => x.EndsAt > start && x.StartsAt < end);
        if (!isAdminList)
        {
            var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            sessions = sessions.Where(x => x.Assignments.Any(a => a.UserId == userId));
        }

        var now = DateTime.UtcNow;
        return Ok(await sessions.OrderBy(x => x.StartsAt).ThenBy(x => x.Room.Name).Select(x => new
        {
            x.Id, x.RoomId, roomName = x.Room.Name, x.Subject, x.StartsAt, x.EndsAt,
            isActive = x.StartsAt <= now && now < x.EndsAt,
            invigilators = x.Assignments.Where(a => isAdminList)
                .Select(a => new { id = a.UserId, a.User.FullName }).OrderBy(a => a.FullName).ToList(),
            cameras = x.Room.Cameras.OrderBy(c => c.Name)
                .Select(c => new { c.Id, c.Name, c.Status, c.LastSeenAt }).ToList()
        }).ToListAsync(ct));
    }

    [HttpPost("sessions"), Authorize(Roles = "Admin")]
    public Task<IActionResult> CreateSession(SessionRequest request, CancellationToken ct) =>
        WriteSession(null, request, ct);

    [HttpPut("sessions/{id:guid}"), Authorize(Roles = "Admin")]
    public Task<IActionResult> UpdateSession(Guid id, SessionRequest request, CancellationToken ct) =>
        WriteSession(id, request, ct);

    [HttpDelete("sessions/{id:guid}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteSession(Guid id, CancellationToken ct)
    {
        await db.ExamSessions.Where(x => x.Id == id).ExecuteDeleteAsync(ct);
        return NoContent();
    }

    private async Task<IActionResult> WriteSession(Guid? id, SessionRequest request, CancellationToken ct)
    {
        if (request.StartsAt >= request.EndsAt)
            return BadRequest(ApiResponse.Fail("Giờ kết thúc phải sau giờ bắt đầu."));
        if (!await db.ExamRooms.AnyAsync(x => x.Id == request.RoomId, ct))
            return BadRequest(ApiResponse.Fail("Phòng thi không tồn tại."));
        var userIds = request.InvigilatorIds.Distinct().ToHashSet();
        if (await db.Users.CountAsync(x => userIds.Contains(x.Id) &&
            x.Role == UserRole.Invigilator && x.Status == UserStatus.Active, ct) != userIds.Count)
            return BadRequest(ApiResponse.Fail("Danh sách phải gồm các tài khoản giám thị đang hoạt động."));

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var session = new ExamSession();
        if (id is Guid sessionId)
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM exam_sessions WHERE \"Id\" = {sessionId} FOR UPDATE", ct);
            var existing = await db.ExamSessions.Include(x => x.Assignments).SingleOrDefaultAsync(x => x.Id == sessionId, ct);
            if (existing is null) return NotFound();
            session = existing;
        }
        else
        {
            db.ExamSessions.Add(session);
        }
        session.RoomId = request.RoomId;
        session.Subject = request.Subject.Trim();
        session.StartsAt = request.StartsAt.UtcDateTime;
        session.EndsAt = request.EndsAt.UtcDateTime;
        db.ExamAssignments.RemoveRange(session.Assignments.Where(x => !userIds.Contains(x.UserId)));
        userIds.ExceptWith(session.Assignments.Select(x => x.UserId));
        foreach (var userId in userIds)
            session.Assignments.Add(new ExamAssignment { SessionId = session.Id, UserId = userId });

        var result = await SaveAsync(new { session.Id }, ct);
        if (result is OkObjectResult) await transaction.CommitAsync(ct);
        return result;
    }

    private async Task<IActionResult> SaveAsync<T>(T result, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return Ok(result);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ExclusionViolation, ConstraintName: "ex_exam_session_room_time" })
        {
            return Conflict(ApiResponse.Fail("Phòng đã có ca thi trong khoảng thời gian này."));
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_exam_rooms_Name" })
        {
            return Conflict(ApiResponse.Fail("Tên phòng thi đã tồn tại."));
        }
    }
}
