using System.Security.Claims;
using System.Text;
using Core.Common;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace API.Extensions
{
    public static class AuthenticationServiceExtensions
    {
        public static IServiceCollection AddJwtAuthentication(
            this IServiceCollection services,
            IConfiguration configuration,
            IWebHostEnvironment environment)
        {
            // Bound, validated, and checked at startup rather than on first login,
            // so a misconfigured or missing signing key fails the deployment
            // instead of failing every user.
            services.AddOptions<JwtSettings>()
                .Bind(configuration.GetSection(JwtSettings.SectionName))
                .ValidateDataAnnotations()
                .Validate(
                    settings => Encoding.UTF8.GetByteCount(settings.Key) >= JwtSettings.MinimumKeyLengthBytes,
                    $"Jwt:Key must be at least {JwtSettings.MinimumKeyLengthBytes} bytes (256 bits) for HMAC-SHA256.")
                .ValidateOnStart();

            var jwt = configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()
                      ?? throw new InvalidOperationException(
                          "The 'Jwt' configuration section is missing.");

            services
                .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    // HTTPS metadata is only relaxed for local development.
                    options.RequireHttpsMetadata = !environment.IsDevelopment();
                    options.SaveToken = false;

                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidateAudience = true,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,

                        ValidIssuer = jwt.Issuer,
                        ValidAudience = jwt.Audience,
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),

                        NameClaimType = ClaimTypes.NameIdentifier,
                        RoleClaimType = ClaimTypes.Role,
                        ClockSkew = TimeSpan.Zero
                    };
                });

            services.AddAuthorization();

            return services;
        }
    }
}
