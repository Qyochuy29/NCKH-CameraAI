using AiCameraSystem.Application.DTOs.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace AiCameraSystem.API.Controllers;

[ApiController]
[Route("api/settings")]
[Authorize]
[Produces("application/json")]
public class SettingsController : ControllerBase
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<SettingsController> _logger;
    private readonly string _settingsFilePath;

    public SettingsController(IHttpClientFactory httpClientFactory, ILogger<SettingsController> logger, IWebHostEnvironment env)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _settingsFilePath = Path.Combine(env.ContentRootPath, "system_settings.json");
    }

    public class SystemSettingsDto
    {
        public float ConfidenceThreshold { get; set; } = 0.25f;
        public int AlertCooldown { get; set; } = 3;
        public int FrameSkip { get; set; } = 3;
        public bool EmailNotification { get; set; } = false;
        public bool SoundNotification { get; set; } = true;
        public string ProcessingMode { get; set; } = "Balanced";
    }

    [HttpGet]
    [Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> GetSettings()
    {
        var settings = await LoadSettingsAsync();
        return Ok(ApiResponse<SystemSettingsDto>.Ok(settings));
    }

    [HttpPut]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateSettings([FromBody] SystemSettingsDto req)
    {
        await SaveSettingsAsync(req);

        // Đồng bộ cài đặt sang AI service
        try
        {
            var client = _httpClientFactory.CreateClient();
            client.BaseAddress = new Uri("http://ai-service:8000");
            
            var payload = new {
                yolo_confidence_threshold = req.ConfidenceThreshold,
                alert_cooldown = req.AlertCooldown,
                frame_skip_interval = req.FrameSkip
            };
            
            // Đường dẫn đúng: AI service đăng ký tại /api/v1/streams/settings
            var response = await client.PutAsJsonAsync("/api/v1/streams/settings", payload);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("AI Service returned {StatusCode} when updating settings", response.StatusCode);
                // Trả về thành công một phần: cài đặt đã lưu cục bộ nhưng AI chưa nhận
                return Ok(ApiResponse<SystemSettingsDto>.Ok(req,
                    "Đã lưu cấu hình, nhưng AI service không phản hồi — ngưỡng AI chưa được cập nhật ngay."));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not update AI service settings");
            return Ok(ApiResponse<SystemSettingsDto>.Ok(req,
                "Đã lưu cấu hình cục bộ, nhưng không kết nối được AI service."));
        }

        return Ok(ApiResponse<SystemSettingsDto>.Ok(req, "Đã lưu và đồng bộ cấu hình thành công."));
    }

    private async Task<SystemSettingsDto> LoadSettingsAsync()
    {
        if (!System.IO.File.Exists(_settingsFilePath))
        {
            var defaultSettings = new SystemSettingsDto();
            await SaveSettingsAsync(defaultSettings);
            return defaultSettings;
        }

        var json = await System.IO.File.ReadAllTextAsync(_settingsFilePath);
        return JsonSerializer.Deserialize<SystemSettingsDto>(json, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }) ?? new SystemSettingsDto();
    }

    private async Task SaveSettingsAsync(SystemSettingsDto settings)
    {
        var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        await System.IO.File.WriteAllTextAsync(_settingsFilePath, json);
    }
}
