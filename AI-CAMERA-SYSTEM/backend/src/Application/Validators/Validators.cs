using AiCameraSystem.Application.DTOs.Auth;
using AiCameraSystem.Application.DTOs.Cameras;
using FluentValidation;

namespace AiCameraSystem.Application.Validators;

// =============================================================================
// FluentValidation Validators
// =============================================================================

// ── Login ─────────────────────────────────────────────────────────────────────
public class LoginRequestValidator : AbstractValidator<LoginRequestDto>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Username)
            .NotEmpty().WithMessage("Username is required")
            .MaximumLength(100).WithMessage("Username must not exceed 100 characters");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required")
            .MinimumLength(5).WithMessage("Password must be at least 5 characters");
    }
}

// ── Change Password ───────────────────────────────────────────────────────────
public class ChangePasswordValidator : AbstractValidator<ChangePasswordRequestDto>
{
    public ChangePasswordValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty();

        RuleFor(x => x.NewPassword)
            .NotEmpty()
            .MinimumLength(8).WithMessage("Password must be at least 8 characters")
            .Matches("[A-Z]").WithMessage("Password must contain at least one uppercase letter")
            .Matches("[a-z]").WithMessage("Password must contain at least one lowercase letter")
            .Matches("[0-9]").WithMessage("Password must contain at least one digit");

        RuleFor(x => x.ConfirmPassword)
            .Equal(x => x.NewPassword).WithMessage("Passwords do not match");
    }
}

// ── Create Camera ─────────────────────────────────────────────────────────────
public class CreateCameraValidator : AbstractValidator<CreateCameraDto>
{
    public CreateCameraValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Camera name is required")
            .MaximumLength(255).WithMessage("Name must not exceed 255 characters");

        RuleFor(x => x.Location)
            .NotEmpty().WithMessage("Location is required")
            .MaximumLength(500).WithMessage("Location must not exceed 500 characters");

        RuleFor(x => x.RtspUrl)
            .NotEmpty().WithMessage("RTSP URL is required")
            .Must(url => url.StartsWith("rtsp://", StringComparison.OrdinalIgnoreCase))
            .WithMessage("RTSP URL must start with rtsp://");

        RuleFor(x => x.Fps)
            .InclusiveBetween(1, 120).WithMessage("FPS must be between 1 and 120");

        RuleFor(x => x.ResolutionWidth)
            .GreaterThan(0).When(x => x.ResolutionWidth.HasValue)
            .WithMessage("Resolution width must be positive");

        RuleFor(x => x.ResolutionHeight)
            .GreaterThan(0).When(x => x.ResolutionHeight.HasValue)
            .WithMessage("Resolution height must be positive");
    }
}

// ── Update Camera ─────────────────────────────────────────────────────────────
public class UpdateCameraValidator : AbstractValidator<UpdateCameraDto>
{
    public UpdateCameraValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Camera name is required")
            .MaximumLength(255);

        RuleFor(x => x.Location)
            .NotEmpty().WithMessage("Location is required")
            .MaximumLength(500);

        RuleFor(x => x.RtspUrl)
            .NotEmpty()
            .Must(url => url.StartsWith("rtsp://", StringComparison.OrdinalIgnoreCase))
            .WithMessage("RTSP URL must start with rtsp://");

        RuleFor(x => x.Fps)
            .InclusiveBetween(1, 120).WithMessage("FPS must be between 1 and 120");
    }
}
