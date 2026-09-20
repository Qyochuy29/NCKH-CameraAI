namespace AiCameraSystem.Application.DTOs.Dashboard;

// =============================================================================
// Dashboard DTOs
// =============================================================================

/// <summary>GET /api/dashboard/statistics — response body.</summary>
public record DashboardStatisticsDto(
    // Camera KPIs
    int TotalCameras,
    int OnlineCameras,
    int OfflineCameras,
    int ErrorCameras,

    // Detection KPIs
    int TodayDetections,
    int TotalDetections,
    int HighConfidenceDetections,     // confidence ≥ 0.80
    double AverageConfidence,

    // Alert KPIs
    int ActiveAlerts,                 // open + acknowledged
    int CriticalAlerts,
    int HighAlerts,
    int ResolvedTodayAlerts,

    // Recent activity
    IReadOnlyList<RecentDetectionDto> RecentDetections,
    IReadOnlyList<RecentAlertDto>     RecentAlerts,

    // Trend (last 7 days)
    IReadOnlyList<DailyDetectionTrendDto> DetectionTrend
);

public record RecentDetectionDto(
    Guid     Id,
    string   CameraName,
    string   CameraLocation,
    decimal  Confidence,
    string?  ImageUrl,
    DateTime Timestamp
);

public record RecentAlertDto(
    Guid     Id,
    string   Severity,
    string   Message,
    string   Status,
    DateTime CreatedAt
);

public record DailyDetectionTrendDto(
    DateOnly Date,
    int      Count,
    double   AvgConfidence
);
