using System.Security.Claims;
using AiCameraSystem.Application.Common.Interfaces;
using AiCameraSystem.Application.DTOs.Auth;
using AiCameraSystem.Application.DTOs.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AiCameraSystem.API.Controllers;

// =============================================================================
// AuthController — Authentication & profile endpoints
// =============================================================================

/// <summary>Authentication — login, refresh, profile, logout.</summary>
[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public class AuthController : ControllerBase
{
    private readonly IAuthService    _auth;
    private readonly ILogger<AuthController> _logger;

    public AuthController(IAuthService auth, ILogger<AuthController> logger)
    {
        _auth   = auth;
        _logger = logger;
    }

    /// <summary>Authenticate with username and password. Returns JWT access + refresh tokens.</summary>
    /// <response code="200">Login successful</response>
    /// <response code="401">Invalid credentials</response>
    /// <response code="422">Validation error</response>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<LoginResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequestDto request,
        CancellationToken ct)
    {
        var ip     = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _auth.LoginAsync(request, ip, ct);
        return Ok(ApiResponse<LoginResponseDto>.Ok(result, "Login successful"));
    }

    /// <summary>Get the authenticated user's profile.</summary>
    /// <response code="200">Profile returned</response>
    /// <response code="401">Not authenticated</response>
    [HttpGet("profile")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<UserProfileDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetProfile(CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        var profile = await _auth.GetProfileAsync(userId, ct);
        return Ok(ApiResponse<UserProfileDto>.Ok(profile));
    }

    /// <summary>Refresh an expired access token using a valid refresh token.</summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<LoginResponseDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Refresh(
        [FromBody] RefreshTokenRequestDto request,
        CancellationToken ct)
    {
        var ip     = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _auth.RefreshTokenAsync(request.RefreshToken, ip, ct);
        return Ok(ApiResponse<LoginResponseDto>.Ok(result, "Token refreshed"));
    }

    /// <summary>Invalidate the current refresh token (logout).</summary>
    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(
        [FromBody] RefreshTokenRequestDto request,
        CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        await _auth.LogoutAsync(userId, request.RefreshToken, ct);
        return Ok(ApiResponse.Ok("Logged out successfully"));
    }

    /// <summary>Change the authenticated user's password.</summary>
    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequestDto request,
        CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        await _auth.ChangePasswordAsync(userId, request, ct);
        return Ok(ApiResponse.Ok("Password changed successfully. Please log in again."));
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
    private Guid GetCurrentUserId()
    {
        var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub")
            ?? throw new UnauthorizedAccessException("User ID not found in token");
        return Guid.Parse(idClaim);
    }
}
