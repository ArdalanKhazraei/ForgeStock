
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace ForgeStock.Host.Authentication;

public static class AuthenticationServiceCollectionExtensions
{
    public static IServiceCollection AddForgeStockAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var issuer = configuration["Authentication:Jwt:Issuer"];
        var audience = configuration["Authentication:Jwt:Audience"];
        var signingKey = configuration["Authentication:Jwt:SigningKey"];

        if (!string.IsNullOrWhiteSpace(signingKey))
        {
            if (string.IsNullOrWhiteSpace(issuer))
            {
                throw new InvalidOperationException(
                    "Authentication:Jwt:Issuer must be configured when a JWT signing key is configured.");
            }

            if (string.IsNullOrWhiteSpace(audience))
            {
                throw new InvalidOperationException(
                    "Authentication:Jwt:Audience must be configured when a JWT signing key is configured.");
            }

            if (Encoding.UTF8.GetByteCount(signingKey) < 32)
            {
                throw new InvalidOperationException(
                    "Authentication:Jwt:SigningKey must be at least 32 bytes long.");
            }
        }

        var signingSecurityKey = string.IsNullOrWhiteSpace(signingKey)
            ? null
            : new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = !string.IsNullOrWhiteSpace(issuer),
                    ValidIssuer = issuer,

                    ValidateAudience = !string.IsNullOrWhiteSpace(audience),
                    ValidAudience = audience,

                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = signingSecurityKey,

                    RequireSignedTokens = true,
                    RequireExpirationTime = true,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(1)
                };
            });

        services.AddAuthorization();

        return services;
    }
}
