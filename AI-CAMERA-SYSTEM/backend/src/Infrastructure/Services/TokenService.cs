using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using AiCameraSystem.Application.Common.Interfaces;
using AiCameraSystem.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace AiCameraSystem.Infrastructure.Services;

// =============================================================================
// TokenService — JWT generation and validation
// =============================================================================

public class TokenService : ITokenService
{
    private readonly IConfiguration _cfg;
    private readonly SymmetricSecurityKey _signingKey;

    public TokenService(IConfiguration cfg)
    {
        _cfg = cfg;
        var secret = cfg["Jwt:SecretKey"] ?? throw new InvalidOperationException("JWT SecretKey not configured");
        _signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
    }

    public string GenerateAccessToken(User user)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub,   user.Id.ToString()),
            new(JwtRegisteredClaimNames.Name,  user.Username),
            new(JwtRegisteredClaimNames.Jti,   Guid.NewGuid().ToString()),
            new(ClaimTypes.Role,               user.Role.ToString()),
            new("fullName",                    user.FullName),
            new("status",                      user.Status.ToString())
        };

        var credentials = new SigningCredentials(_signingKey, SecurityAlgorithms.HmacSha256);
        var expiry      = GetAccessTokenExpiry();

        var token = new JwtSecurityToken(
            issuer:              _cfg["Jwt:Issuer"],
            audience:            _cfg["Jwt:Audience"],
            claims:              claims,
            notBefore:           DateTime.UtcNow,
            expires:             expiry,
            signingCredentials:  credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string GenerateRefreshToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(64);
        return Convert.ToBase64String(bytes);
    }

    public ClaimsPrincipal? ValidateAccessToken(string token)
    {
        var handler = new JwtSecurityTokenHandler();
        try
        {
            var principal = handler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey         = _signingKey,
                ValidateIssuer           = true,
                ValidIssuer              = _cfg["Jwt:Issuer"],
                ValidateAudience         = true,
                ValidAudience            = _cfg["Jwt:Audience"],
                ValidateLifetime         = false,  // Allow expired tokens for refresh
                ClockSkew                = TimeSpan.Zero
            }, out _);
            return principal;
        }
        catch
        {
            return null;
        }
    }

    public DateTime GetAccessTokenExpiry() =>
        DateTime.UtcNow.AddMinutes(double.Parse(_cfg["Jwt:ExpiryMinutes"] ?? "60"));
}

// =============================================================================
// PasswordHasher — BCrypt wrapper
// =============================================================================

public class PasswordHasher : IPasswordHasher
{
    public string Hash(string password)   => BCrypt.Net.BCrypt.HashPassword(password, workFactor: 12);
    public bool   Verify(string password, string hash) => BCrypt.Net.BCrypt.Verify(password, hash);
}
