using AiCameraSystem.Application.DTOs.Alerts;
using AiCameraSystem.Application.DTOs.Detections;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace AiCameraSystem.API.Hubs;

// =============================================================================
// SignalR Hub — Real-time event broadcasting to React clients
// =============================================================================

public interface IAlertHubClient
{
    Task ReceiveDetection(DetectionDto detection);
    Task ReceiveAlert(AlertDto alert);
    Task AlertUpdated(AlertDto alert);
    Task SystemNotification(string message);
}

[Authorize(Roles = "Admin,Manager,Viewer,Invigilator")]
public class AlertHub : Hub<IAlertHubClient>
{
    private readonly ILogger<AlertHub> _logger;

    public AlertHub(ILogger<AlertHub> logger)
    {
        _logger = logger;
    }

    public override async Task OnConnectedAsync()
    {
        _logger.LogInformation("Client connected: {ConnectionId} (User: {User})", 
            Context.ConnectionId, Context.User?.Identity?.Name);
        
        await Groups.AddToGroupAsync(Context.ConnectionId, "AuthenticatedUsers");
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        _logger.LogInformation(exception, "Client disconnected: {ConnectionId}", Context.ConnectionId);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, "AuthenticatedUsers");
        await base.OnDisconnectedAsync(exception);
    }
}
