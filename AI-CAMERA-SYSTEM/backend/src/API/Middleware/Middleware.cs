using System.Net;
using System.Text.Json;
using AiCameraSystem.Application.DTOs.Common;
using FluentValidation;

namespace AiCameraSystem.API.Middleware;

// =============================================================================
// ExceptionHandlingMiddleware — Global exception → RFC 7807 Problem Details
// =============================================================================

public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next   = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext ctx)
    {
        try
        {
            await _next(ctx);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(ctx, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext ctx, Exception ex)
    {
        var (status, message, errors) = ex switch
        {
            ValidationException ve => (
                HttpStatusCode.UnprocessableEntity,
                "Validation failed",
                (object)ve.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray())
            ),
            KeyNotFoundException   => (HttpStatusCode.NotFound,        ex.Message, (object?)null),
            UnauthorizedAccessException => (HttpStatusCode.Unauthorized, ex.Message, null),
            InvalidOperationException => (HttpStatusCode.BadRequest,   ex.Message, null),
            ArgumentException      => (HttpStatusCode.BadRequest,      ex.Message, null),
            OperationCanceledException => (HttpStatusCode.BadRequest,  "Request was cancelled", null),
            _                      => (HttpStatusCode.InternalServerError, "An unexpected error occurred", null)
        };

        if (status == HttpStatusCode.InternalServerError)
        {
            _logger.LogError(ex, "Unhandled exception: {Message}", ex.Message);
        }
        else
        {
            _logger.LogWarning(ex, "Handled exception [{Status}]: {Message}", (int)status, ex.Message);
        }

        ctx.Response.StatusCode  = (int)status;
        ctx.Response.ContentType = "application/json";

        var response = new
        {
            success = false,
            message,
            errors,
            traceId = ctx.TraceIdentifier
        };

        await ctx.Response.WriteAsync(
            JsonSerializer.Serialize(response, new JsonSerializerOptions
            {
                PropertyNamingPolicy        = JsonNamingPolicy.CamelCase,
                DefaultIgnoreCondition      = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
            })
        );
    }
}

// =============================================================================
// RequestLoggingMiddleware — Structured HTTP request/response logging
// =============================================================================

public class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;

    public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
    {
        _next   = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext ctx)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            await _next(ctx);
        }
        finally
        {
            sw.Stop();

            var level = ctx.Response.StatusCode >= 500
                ? Microsoft.Extensions.Logging.LogLevel.Error
                : ctx.Response.StatusCode >= 400
                    ? Microsoft.Extensions.Logging.LogLevel.Warning
                    : Microsoft.Extensions.Logging.LogLevel.Information;

            _logger.Log(level,
                "HTTP {Method} {Path} responded {StatusCode} in {Elapsed}ms | TraceId: {TraceId}",
                ctx.Request.Method,
                ctx.Request.Path,
                ctx.Response.StatusCode,
                sw.ElapsedMilliseconds,
                ctx.TraceIdentifier
            );
        }
    }
}

// ── Extension methods for clean startup registration ──────────────────────────
public static class MiddlewareExtensions
{
    public static IApplicationBuilder UseExceptionHandling(this IApplicationBuilder app) =>
        app.UseMiddleware<ExceptionHandlingMiddleware>();

    public static IApplicationBuilder UseRequestLogging(this IApplicationBuilder app) =>
        app.UseMiddleware<RequestLoggingMiddleware>();
}
