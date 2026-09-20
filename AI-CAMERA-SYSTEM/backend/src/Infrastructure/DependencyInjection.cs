using AiCameraSystem.Application.Common.Interfaces;
using AiCameraSystem.Infrastructure.Persistence;
using AiCameraSystem.Infrastructure.Repositories;
using AiCameraSystem.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace AiCameraSystem.Infrastructure;

// =============================================================================
// Infrastructure Layer DI Registration
// =============================================================================

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration cfg)
    {
        // ── PostgreSQL via EF Core ────────────────────────────────────────────
        services.AddDbContext<ApplicationDbContext>(opts =>
            opts.UseNpgsql(
                cfg.GetConnectionString("PostgreSQL"),
                npg => npg.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName)
            )
        );

        // ── Repositories ─────────────────────────────────────────────────────
        services.AddScoped<IUserRepository,      UserRepository>();
        services.AddScoped<ICameraRepository,    CameraRepository>();
        services.AddScoped<IDetectionRepository, DetectionRepository>();
        services.AddScoped<IAlertRepository,     AlertRepository>();
        services.AddScoped<IAuditLogRepository,  AuditLogRepository>();
        services.AddScoped<IUnitOfWork,          UnitOfWork>();

        // ── Services ─────────────────────────────────────────────────────────
        services.AddScoped<ITokenService,       TokenService>();
        services.AddScoped<IPasswordHasher,     PasswordHasher>();
        services.AddScoped<IAuthService,        AuthService>();
        services.AddScoped<ICameraService,      CameraService>();
        services.AddScoped<IDetectionService,   DetectionService>();
        services.AddScoped<IAlertService,       AlertService>();
        services.AddScoped<IDashboardService,   DashboardService>();
        services.AddScoped<IAuditLogService,    AuditLogService>();

        // ── Redis ─────────────────────────────────────────────────────────────
        var redisConn = cfg.GetConnectionString("Redis");
        if (!string.IsNullOrEmpty(redisConn))
        {
            services.AddSingleton<IConnectionMultiplexer>(
                ConnectionMultiplexer.Connect(redisConn));
        }



        return services;
    }
}
