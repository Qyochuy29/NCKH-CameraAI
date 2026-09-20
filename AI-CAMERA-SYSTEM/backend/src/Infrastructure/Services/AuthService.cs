using System.Security.Cryptography;
using System.Text;
using AiCameraSystem.Application.Common.Interfaces;
using AiCameraSystem.Application.DTOs.Auth;
using AiCameraSystem.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AiCameraSystem.Infrastructure.Services;

// =============================================================================
// AuthService — Authentication business logic
// =============================================================================

public class AuthService : IAuthService
{
    private readonly IUnitOfWork       _uow;
    private readonly ITokenService     _tokens;
    private readonly IPasswordHasher   _hasher;
    private readonly IAuditLogService  _audit;
    private readonly IConfiguration    _cfg;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IUnitOfWork uow, ITokenService tokens, IPasswordHasher hasher,
        IAuditLogService audit, IConfiguration cfg, ILogger<AuthService> logger)
    {
        _uow    = uow;
        _tokens = tokens;
        _hasher = hasher;
        _audit  = audit;
        _cfg    = cfg;
        _logger = logger;
    }

    // ── POST /api/auth/login ──────────────────────────────────────────────────
    public async Task<LoginResponseDto> LoginAsync(LoginRequestDto request, string? ip, CancellationToken ct = default)
    {
        var user = await _uow.Users.GetByUsernameAsync(request.Username, ct)
            ?? throw new UnauthorizedAccessException("Invalid username or password");

        if (!user.IsActive)
            throw new UnauthorizedAccessException("Account is not active");

        if (!_hasher.Verify(request.Password, user.PasswordHash))
            throw new UnauthorizedAccessException("Invalid username or password");

        // Generate tokens
        var accessToken  = _tokens.GenerateAccessToken(user);
        var rawRefresh   = _tokens.GenerateRefreshToken();
        var refreshHash  = HashToken(rawRefresh);
        var expiryDays   = int.Parse(_cfg["Jwt:RefreshExpiryDays"] ?? "7");
        var refreshToken = RefreshToken.Create(user.Id, refreshHash, DateTime.UtcNow.AddDays(expiryDays), ip);

        await _uow.Users.AddRefreshTokenAsync(refreshToken, ct);
        user.RecordLogin();
        await _uow.SaveChangesAsync(ct);

        await _audit.LogAsync(user.Id, AuditAction.Login, ip: ip, ct: ct);

        _logger.LogInformation("User {Username} logged in from {IP}", user.Username, ip);

        return new LoginResponseDto(
            accessToken, rawRefresh,
            _tokens.GetAccessTokenExpiry(),
            user.ToProfileDto()
        );
    }

    // ── POST /api/auth/refresh ────────────────────────────────────────────────
    public async Task<LoginResponseDto> RefreshTokenAsync(string refreshToken, string? ip, CancellationToken ct = default)
    {
        var hash  = HashToken(refreshToken);
        var token = await _uow.Users.GetRefreshTokenAsync(hash, ct)
            ?? throw new UnauthorizedAccessException("Invalid refresh token");

        if (!token.IsActive)
            throw new UnauthorizedAccessException("Refresh token is expired or revoked");

        var user = token.User
            ?? throw new UnauthorizedAccessException("User not found");

        if (!user.IsActive)
            throw new UnauthorizedAccessException("Account is not active");

        // Rotate: revoke old, issue new
        token.Revoke();

        var newRaw   = _tokens.GenerateRefreshToken();
        var newHash  = HashToken(newRaw);
        var expiryDays = int.Parse(_cfg["Jwt:RefreshExpiryDays"] ?? "7");
        var newToken = RefreshToken.Create(user.Id, newHash, DateTime.UtcNow.AddDays(expiryDays), ip);

        await _uow.Users.AddRefreshTokenAsync(newToken, ct);
        await _uow.SaveChangesAsync(ct);

        return new LoginResponseDto(
            _tokens.GenerateAccessToken(user),
            newRaw,
            _tokens.GetAccessTokenExpiry(),
            user.ToProfileDto()
        );
    }

    // ── GET /api/auth/profile ─────────────────────────────────────────────────
    public async Task<UserProfileDto> GetProfileAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _uow.Users.GetByIdAsync(userId, ct)
            ?? throw new KeyNotFoundException("User not found");
        return user.ToProfileDto();
    }

    // ── POST /api/auth/logout ─────────────────────────────────────────────────
    public async Task LogoutAsync(Guid userId, string refreshToken, CancellationToken ct = default)
    {
        var hash  = HashToken(refreshToken);
        var token = await _uow.Users.GetRefreshTokenAsync(hash, ct);
        token?.Revoke();
        await _uow.SaveChangesAsync(ct);
        await _audit.LogAsync(userId, AuditAction.Logout, ct: ct);
    }

    // ── POST /api/auth/change-password ────────────────────────────────────────
    public async Task ChangePasswordAsync(Guid userId, ChangePasswordRequestDto request, CancellationToken ct = default)
    {
        var user = await _uow.Users.GetByIdAsync(userId, ct)
            ?? throw new KeyNotFoundException("User not found");

        if (!_hasher.Verify(request.CurrentPassword, user.PasswordHash))
            throw new InvalidOperationException("Current password is incorrect");

        user.UpdatePassword(_hasher.Hash(request.NewPassword));
        await _uow.Users.RevokeAllUserTokensAsync(userId, ct);  // Invalidate all sessions
        await _uow.SaveChangesAsync(ct);
    }

    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(bytes);
    }
}
