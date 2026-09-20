using System.Text.Json;
using AiCameraSystem.Application.Common.Interfaces;
using AiCameraSystem.Domain.Entities;

namespace AiCameraSystem.Infrastructure.Services;

// =============================================================================
// AuditLogService — Structured audit trail writer
// =============================================================================

public class AuditLogService : IAuditLogService
{
    private readonly IUnitOfWork _uow;

    public AuditLogService(IUnitOfWork uow) => _uow = uow;

    public async Task LogAsync(
        Guid? userId, AuditAction action,
        string? resourceType = null, Guid? resourceId = null,
        object? newValues = null, object? oldValues = null,
        string? ip = null, string? userAgent = null,
        CancellationToken ct = default)
    {
        var log = AuditLog.Create(
            userId, action, resourceType, resourceId,
            newValues is null ? null : JsonSerializer.Serialize(newValues),
            oldValues is null ? null : JsonSerializer.Serialize(oldValues),
            ip, userAgent
        );

        await _uow.AuditLogs.AddAsync(log, ct);
        await _uow.SaveChangesAsync(ct);
    }
}
