using AiCameraSystem.Application.Common.Interfaces;
using AiCameraSystem.Application.Validators;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace AiCameraSystem.Application;

// =============================================================================
// Application Layer DI Registration
// =============================================================================

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // FluentValidation — auto-discover all validators in this assembly
        services.AddValidatorsFromAssemblyContaining<LoginRequestValidator>();

        return services;
    }
}
