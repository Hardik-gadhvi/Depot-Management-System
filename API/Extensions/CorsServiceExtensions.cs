using Core.Common;

namespace API.Extensions
{
    public static class CorsServiceExtensions
    {
        public const string PolicyName = "DmsCorsPolicy";

        public static IServiceCollection AddDmsCors(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            var settings = configuration.GetSection(CorsSettings.SectionName).Get<CorsSettings>()
                           ?? new CorsSettings();

            if (settings.AllowedOrigins.Length == 0)
            {
                throw new InvalidOperationException(
                    "Cors:AllowedOrigins must list at least one origin. " +
                    "The policy allows credentials, so a wildcard origin is not valid.");
            }

            services.AddCors(options =>
            {
                options.AddPolicy(PolicyName, policy => policy
                    .WithOrigins(settings.AllowedOrigins)
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .AllowCredentials());
            });

            return services;
        }
    }
}
