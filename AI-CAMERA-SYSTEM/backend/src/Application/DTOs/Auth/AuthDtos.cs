using AiCameraSystem.Domain.Entities;

namespace AiCameraSystem.Application.DTOs.Auth;

// =============================================================================
// Auth DTOs
// =============================================================================

/// <summary>POST /api/auth/login — request body.</summary>
public record LoginRequestDto(
    string Username,
    string Password
);

/// <summary>POST /api/auth/login — response body.</summary>
public record LoginResponseDto(
    string      AccessToken,
    string      RefreshToken,
    DateTime    ExpiresAt,
    UserProfileDto User
);

/// <summary>GET /api/auth/profile — response body.</summary>
public record UserProfileDto(
    Guid        Id,
    string      Username,
    string      FullName,
    string      Role,
    string      Status,
    DateTime?   LastLoginAt,
    DateTime    CreatedAt
);

/// <summary>POST /api/auth/refresh — request body.</summary>
public record RefreshTokenRequestDto(string RefreshToken);

/// <summary>POST /api/auth/change-password — request body.</summary>
public record ChangePasswordRequestDto(
    string CurrentPassword,
    string NewPassword,
    string ConfirmPassword
);

// ── Mapping Extension ─────────────────────────────────────────────────────────
public static class UserMappingExtensions
{
    public static UserProfileDto ToProfileDto(this User u) => new(
        u.Id, u.Username, u.FullName,
        u.Role.ToString(), u.Status.ToString(),
        u.LastLoginAt, u.CreatedAt
    );
}
