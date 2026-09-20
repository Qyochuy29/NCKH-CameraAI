using AiCameraSystem.Application.Common.Interfaces;
using AiCameraSystem.Application.DTOs.Common;
using AiCameraSystem.Application.DTOs.Dashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AiCameraSystem.API.Controllers;

// =============================================================================
// DashboardController — Aggregated system statistics
// =============================================================================

/// <summary>Dashboard — real-time system statistics and KPIs.</summary>
[ApiController]
[Route("api/dashboard")]
[Authorize]
[Produces("application/json")]
public class DashboardController : ControllerBase
{
    private readonly IDashboardService _dashboard;

    public DashboardController(IDashboardService dashboard) => _dashboard = dashboard;

    /// <summary>
    /// Get aggregated system statistics including:
    /// - Camera counts by status
    /// - Today's detection count
    /// - Active and critical alert counts
    /// - Recent detections and alerts
    /// - 7-day detection trend
    /// </summary>
    [HttpGet("statistics")]
    [Authorize(Roles = "Admin,Manager,Viewer")]
    [ProducesResponseType(typeof(ApiResponse<DashboardStatisticsDto>), StatusCodes.Status200OK)]
    [ResponseCache(Duration = 30)]  // Cache for 30 seconds to reduce DB load
    public async Task<IActionResult> GetStatistics(CancellationToken ct)
    {
        var stats = await _dashboard.GetStatisticsAsync(ct);
        return Ok(ApiResponse<DashboardStatisticsDto>.Ok(stats));
    }
}
