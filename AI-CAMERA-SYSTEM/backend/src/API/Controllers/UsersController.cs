using AiCameraSystem.Application.Common.Interfaces;
using AiCameraSystem.Application.DTOs.Auth;
using AiCameraSystem.Application.DTOs.Common;
using AiCameraSystem.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace AiCameraSystem.API.Controllers;

[ApiController]
[Route("api/users")]
[Authorize]
[Produces("application/json")]
public class UsersController : ControllerBase
{
    private readonly IUnitOfWork _uow;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ILogger<UsersController> _logger;

    public UsersController(IUnitOfWork uow, IPasswordHasher passwordHasher, ILogger<UsersController> logger)
    {
        _uow = uow;
        _passwordHasher = passwordHasher;
        _logger = logger;
    }

    /// <summary>List users (Admin only).</summary>
    [HttpGet]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<UserProfileDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] int page = 1, [FromQuery] int pageSize = 100, CancellationToken ct = default)
    {
        var users = await _uow.Users.GetAllAsync(ct);
        
        var dtos = users.Select(u => u.ToProfileDto()).ToList();
        
        // Manual pagination for simplicity
        var total = dtos.Count;
        var paged = dtos.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        
        var result = new PagedResult<UserProfileDto>(paged, total, page, pageSize);
        return Ok(ApiResponse<PagedResult<UserProfileDto>>.Ok(result));
    }

    public record CreateUserRequest(string Username, string Password, string FullName, string Role);

    /// <summary>Create user (Admin only).</summary>
    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateUser([FromBody] CreateUserRequest req, CancellationToken ct)
    {
        var existing = await _uow.Users.GetByUsernameAsync(req.Username, ct);
        if (existing != null) return Conflict(ApiResponse.Fail("Username already exists"));

        if (!Enum.TryParse<UserRole>(req.Role, out var role)) role = UserRole.Viewer;

        var user = AiCameraSystem.Domain.Entities.User.Create(req.Username, "temp", req.FullName, role);
        user.UpdatePassword(_passwordHasher.Hash(req.Password));
        
        await _uow.Users.AddAsync(user, ct);
        await _uow.SaveChangesAsync(ct);
        
        return Ok(ApiResponse<UserProfileDto>.Ok(user.ToProfileDto(), "User created successfully"));
    }

    public record UpdateRoleRequest(string Role);

    /// <summary>Update user role (Admin only).</summary>
    [HttpPut("{id:guid}/role")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateRole(Guid id, [FromBody] UpdateRoleRequest req, CancellationToken ct)
    {
        var user = await _uow.Users.GetByIdAsync(id, ct);
        if (user == null) return NotFound(ApiResponse.Fail("User not found"));
        
        if (Enum.TryParse<UserRole>(req.Role, out var role))
        {
            user.UpdateRole(role);
            await _uow.SaveChangesAsync(ct);
            return Ok(ApiResponse<UserProfileDto>.Ok(user.ToProfileDto(), "Role updated"));
        }
        
        return BadRequest(ApiResponse.Fail("Invalid role"));
    }

    /// <summary>Suspend or activate a user.</summary>
    [HttpPut("{id:guid}/status")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ToggleStatus(Guid id, CancellationToken ct)
    {
        var user = await _uow.Users.GetByIdAsync(id, ct);
        if (user == null) return NotFound(ApiResponse.Fail("User not found"));

        if (user.Id == GetCurrentUserId()) return BadRequest(ApiResponse.Fail("Cannot suspend yourself"));

        if (user.Status == UserStatus.Active) user.Suspend();
        else user.Activate();

        await _uow.SaveChangesAsync(ct);
        return Ok(ApiResponse<UserProfileDto>.Ok(user.ToProfileDto(), $"User {user.Status.ToString().ToLower()}"));
    }

    /// <summary>Delete user.</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var user = await _uow.Users.GetByIdAsync(id, ct);
        if (user == null) return NotFound(ApiResponse.Fail("User not found"));

        if (user.Id == GetCurrentUserId()) return BadRequest(ApiResponse.Fail("Cannot delete yourself"));

        _uow.Users.Remove(user);
        await _uow.SaveChangesAsync(ct);
        return NoContent();
    }
    
    private Guid GetCurrentUserId()
    {
        var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        return idClaim != null ? Guid.Parse(idClaim) : Guid.Empty;
    }
}
