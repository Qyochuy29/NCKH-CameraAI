using AiCameraSystem.Application.DTOs.Auth;
using AiCameraSystem.Application.DTOs.Cameras;
using AiCameraSystem.Application.DTOs.Detections;
using AiCameraSystem.Application.DTOs.Alerts;
using AiCameraSystem.Application.DTOs.Dashboard;
using AiCameraSystem.Application.DTOs.Common;
using AiCameraSystem.Domain.Entities;
using System.Security.Claims;

namespace AiCameraSystem.Application.Common.Interfaces;

// =============================================================================
// Service Interfaces — Contracts between API and Infrastructure layers
// =============================================================================

// ── Token Service ─────────────────────────────────────────────────────────────
public interface ITokenService
{
    string      GenerateAccessToken(User user);
    string      GenerateRefreshToken();
    ClaimsPrincipal? ValidateAccessToken(string token);
    DateTime    GetAccessTokenExpiry();
}

// ── Auth Service ──────────────────────────────────────────────────────────────
public interface IAuthService
{
    Task<LoginResponseDto>  LoginAsync(LoginRequestDto request, string? ip, CancellationToken ct = default);
    Task<LoginResponseDto>  RefreshTokenAsync(string refreshToken, string? ip, CancellationToken ct = default);
    Task<UserProfileDto>    GetProfileAsync(Guid userId, CancellationToken ct = default);
    Task                    LogoutAsync(Guid userId, string refreshToken, CancellationToken ct = default);
    Task                    ChangePasswordAsync(Guid userId, ChangePasswordRequestDto request, CancellationToken ct = default);
}

// ── Camera Service ────────────────────────────────────────────────────────────
public interface ICameraService
{
    Task<PagedResult<CameraDto>> GetAllAsync(CameraFilterDto filter, CancellationToken ct = default);
    Task<CameraDto>              GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<CameraDto>              CreateAsync(CreateCameraDto dto, Guid createdByUserId, CancellationToken ct = default);
    Task<CameraDto>              UpdateAsync(Guid id, UpdateCameraDto dto, Guid updatedByUserId, CancellationToken ct = default);
    Task                         DeleteAsync(Guid id, Guid deletedByUserId, CancellationToken ct = default);
}

// ── Detection Service ─────────────────────────────────────────────────────────
public interface IDetectionService
{
    Task<PagedResult<DetectionDto>> GetAllAsync(DetectionFilterDto filter, CancellationToken ct = default);
    Task<DetectionDto>              GetByIdAsync(Guid id, CancellationToken ct = default);
}

// ── Alert Service ─────────────────────────────────────────────────────────────
public interface IAlertService
{
    Task<PagedResult<AlertDto>> GetAllAsync(AlertFilterDto filter, CancellationToken ct = default);
    Task<AlertDto>              GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<AlertDto>              ResolveAsync(Guid id, ResolveAlertDto dto, Guid resolvedByUserId, CancellationToken ct = default);
    Task<AlertDto>              AcknowledgeAsync(Guid id, Guid acknowledgedByUserId, CancellationToken ct = default);
    Task<AlertDto>              DismissAsync(Guid id, Guid userId, CancellationToken ct = default);
}

// ── Dashboard Service ─────────────────────────────────────────────────────────
public interface IDashboardService
{
    Task<DashboardStatisticsDto> GetStatisticsAsync(CancellationToken ct = default);
}

// ── Audit Log Service ─────────────────────────────────────────────────────────
public interface IAuditLogService
{
    Task LogAsync(Guid? userId, AuditAction action,
        string? resourceType = null, Guid? resourceId = null,
        object? newValues = null, object? oldValues = null,
        string? ip = null, string? userAgent = null,
        CancellationToken ct = default);
}

// ── Password Hasher ───────────────────────────────────────────────────────────
public interface IPasswordHasher
{
    string  Hash(string password);
    bool    Verify(string password, string hash);
}
