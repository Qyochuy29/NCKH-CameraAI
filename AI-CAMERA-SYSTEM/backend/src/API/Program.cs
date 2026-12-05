using System.Reflection;
using System.Security.Claims;
using System.Text;
using AiCameraSystem.API.Middleware;
using AiCameraSystem.Application;
using AiCameraSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;
using FluentValidation;
using FluentValidation.AspNetCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Serilog;
using Serilog.Events;

// =============================================================================
// AI-CAMERA-SYSTEM — Backend API Entry Point
// =============================================================================

// ── Serilog early init (captures startup errors) ──────────────────────────────
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Debug()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Information)
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
    .WriteTo.File("logs/api-.log", rollingInterval: RollingInterval.Day)
    .CreateBootstrapLogger();

try
{
    Log.Information("Starting AI-CAMERA-SYSTEM Backend API");

    var builder = WebApplication.CreateBuilder(args);

    // ── Serilog — full integration ─────────────────────────────────────────────
    builder.Host.UseSerilog((ctx, services, cfg) => cfg
        .ReadFrom.Configuration(ctx.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console()
        .WriteTo.File("logs/api-.log", rollingInterval: RollingInterval.Day)
    );

    // ── Application + Infrastructure layers ───────────────────────────────────
    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(builder.Configuration);

    // ── Controllers ───────────────────────────────────────────────────────────
    builder.Services.AddHttpClient();
    builder.Services.AddControllers()
        .AddJsonOptions(opts =>
        {
            opts.JsonSerializerOptions.PropertyNamingPolicy        = System.Text.Json.JsonNamingPolicy.CamelCase;
            opts.JsonSerializerOptions.DefaultIgnoreCondition      = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull;
            opts.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
        });

    // ── FluentValidation (auto-validate on all controllers) ───────────────────
    builder.Services.AddFluentValidationAutoValidation()
                    .AddFluentValidationClientsideAdapters();

    // ── JWT Authentication ─────────────────────────────────────────────────────
    var jwtKey = builder.Configuration["Jwt:SecretKey"]
        ?? throw new InvalidOperationException("Jwt:SecretKey is not configured");

    builder.Services
        .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(opts =>
        {
            opts.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey         = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
                ValidateIssuer           = true,
                ValidIssuer              = builder.Configuration["Jwt:Issuer"],
                ValidateAudience         = true,
                ValidAudience            = builder.Configuration["Jwt:Audience"],
                ValidateLifetime         = true,
                ClockSkew                = TimeSpan.Zero
            };

            // Support SignalR WebSocket tokens (passed via query string)
            opts.Events = new JwtBearerEvents
            {
                OnMessageReceived = ctx =>
                {
                    var token = ctx.Request.Query["access_token"];
                    var path  = ctx.HttpContext.Request.Path;
                    if (!string.IsNullOrEmpty(token) && (path.StartsWithSegments("/hubs") || path.StartsWithSegments("/api/hubs")))
                        ctx.Token = token;
                    return Task.CompletedTask;
                },
                OnTokenValidated = async ctx =>
                {
                    var subject = ctx.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                    var role = ctx.Principal?.FindFirstValue(ClaimTypes.Role);
                    if (!Guid.TryParse(subject, out var id) ||
                        !Enum.TryParse<AiCameraSystem.Domain.Entities.UserRole>(role, out var currentRole))
                    {
                        ctx.Fail("Invalid account claims.");
                        return;
                    }
                    var db = ctx.HttpContext.RequestServices.GetRequiredService<AiCameraSystem.Infrastructure.Persistence.ApplicationDbContext>();
                    if (!await db.Users.AnyAsync(u => u.Id == id && u.Role == currentRole &&
                        u.Status == AiCameraSystem.Domain.Entities.UserStatus.Active, ctx.HttpContext.RequestAborted))
                        ctx.Fail("Account permissions changed.");
                }
            };
        });

    // ── Authorization Policies ────────────────────────────────────────────────
    builder.Services.AddAuthorization(opts =>
    {
        opts.AddPolicy("AdminOnly",    p => p.RequireRole("Admin"));
        opts.AddPolicy("ManagerUp",    p => p.RequireRole("Admin", "Manager"));
        opts.AddPolicy("ViewerUp",     p => p.RequireRole("Admin", "Manager", "Viewer"));
    });

    // ── SignalR ───────────────────────────────────────────────────────────────
    builder.Services.AddSignalR();

    // ── Response Caching ──────────────────────────────────────────────────────
    builder.Services.AddResponseCaching();

    // ── CORS ──────────────────────────────────────────────────────────────────
    builder.Services.AddCors(opts => opts.AddPolicy("AllowFrontend", p =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? ["http://localhost:3000"];
        p.WithOrigins(origins)
         .AllowAnyHeader()
         .AllowAnyMethod()
         .AllowCredentials();
    }));

    // ── Health Checks ─────────────────────────────────────────────────────────
    builder.Services.AddHealthChecks();
        // .AddNpgsql(builder.Configuration.GetConnectionString("PostgreSQL")!)
        // .AddRedis(builder.Configuration.GetConnectionString("Redis")!);

    // ── Background Services ───────────────────────────────────────────────────
    builder.Services.AddHostedService<AiCameraSystem.API.Services.RabbitMqConsumerService>();
    builder.Services.AddSingleton<AiCameraSystem.API.Services.ExamCameraStreams>();
    builder.Services.AddScoped<AiCameraSystem.API.Services.ExamAlertAccess>();
    builder.Services.AddHostedService<AiCameraSystem.API.Services.ExamCameraHealthWorker>();

    // ── Swagger / OpenAPI ─────────────────────────────────────────────────────
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(opts =>
    {
        opts.SwaggerDoc("v1", new OpenApiInfo
        {
            Title       = "AI Camera Monitoring System API",
            Version     = "v1",
            Description = "Production API for detecting mobile phone usage through CCTV cameras",
            Contact     = new OpenApiContact { Name = "AI-CAMERA-SYSTEM Team" }
        });

        // JWT Bearer auth button in Swagger UI
        var secScheme = new OpenApiSecurityScheme
        {
            Name         = "Authorization",
            Type         = SecuritySchemeType.Http,
            Scheme       = "bearer",
            BearerFormat = "JWT",
            In           = ParameterLocation.Header,
            Description  = "Enter: **Bearer {token}**"
        };
        opts.AddSecurityDefinition("Bearer", secScheme);
        opts.AddSecurityRequirement(new OpenApiSecurityRequirement
        {
            {
                new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
                },
                Array.Empty<string>()
            }
        });

        // Include XML comments
        var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
        var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
        if (File.Exists(xmlPath)) opts.IncludeXmlComments(xmlPath);
    });

    // =========================================================================
    var app = builder.Build();
    
    await using (var scope = app.Services.CreateAsyncScope())
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<AiCameraSystem.Infrastructure.Persistence.ApplicationDbContext>();
        var startupLogger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        
        try
        {
            await dbContext.Database.MigrateAsync();
        }
        catch (Npgsql.PostgresException ex) when (ex.SqlState == "42P07")
        {
            // Bảng đã tồn tại do script init SQL (01_schema.sql) chạy trước.
            // EF Core migration không cần tạo lại — schema đã đúng, tiếp tục bình thường.
            startupLogger.LogWarning("Schema already exists (created by init SQL). Skipping EF migration: {Message}", ex.Message);
        }
        
        var uow = scope.ServiceProvider.GetRequiredService<AiCameraSystem.Application.Common.Interfaces.IUnitOfWork>();
        if (!await dbContext.Users.AnyAsync())
        {
            var passwordHasher = scope.ServiceProvider.GetRequiredService<AiCameraSystem.Application.Common.Interfaces.IPasswordHasher>();
            var admin = AiCameraSystem.Domain.Entities.User.Create("admin", "temp", "System Administrator", AiCameraSystem.Domain.Entities.UserRole.Admin);
            admin.UpdatePassword(passwordHasher.Hash("admin"));
            await uow.Users.AddAsync(admin);
            await uow.SaveChangesAsync();
        }
    }
    // =========================================================================

    // ── Middleware pipeline (ORDER MATTERS) ────────────────────────────────────
    app.UseExceptionHandling();      // ① Catch all exceptions first
    app.UseRequestLogging();         // ② Log every request/response
    app.UseSerilogRequestLogging();  // ③ Structured Serilog HTTP logging

    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI(opts =>
        {
            opts.SwaggerEndpoint("/swagger/v1/swagger.json", "AI Camera System API v1");
            opts.RoutePrefix = "swagger";
        });
    }

    app.UseResponseCaching();
    app.UseCors("AllowFrontend");
    app.UseAuthentication();          // ④ JWT validation
    app.UseAuthorization();           // ⑤ Role checks
    app.UseWebSockets();              // ⑥ Enable WebSockets for SignalR

    // ── Endpoints ─────────────────────────────────────────────────────────────
    app.MapControllers();
    app.MapHub<AiCameraSystem.API.Hubs.AlertHub>("/api/hubs/alerts")
        .RequireAuthorization();
    app.MapGet("/api/test", () => "Hello from API Test Route");
    app.MapHealthChecks("/health");

    Log.Information("AI-CAMERA-SYSTEM Backend API running on {Urls}", string.Join(", ", app.Urls));
    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}
