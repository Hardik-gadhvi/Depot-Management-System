using System.IO.Compression;
using Microsoft.AspNetCore.ResponseCompression;

namespace API.Extensions
{
    public static class PerformanceExtensions
    {
        public static IServiceCollection AddDmsPerformance(this IServiceCollection services)
        {
            services.AddResponseCompression(options =>
            {
                // Enabled for HTTPS deliberately. The BREACH attack that made this
                // risky needs a secret reflected in the response body alongside
                // attacker-controlled input; this API returns JSON with no CSRF
                // token or session value in the payload — the refresh token lives
                // in an httpOnly cookie, never in a body.
                options.EnableForHttps = true;

                options.Providers.Add<BrotliCompressionProvider>();
                options.Providers.Add<GzipCompressionProvider>();

                options.MimeTypes = ResponseCompressionDefaults.MimeTypes
                    .Concat(new[] { "application/json", "application/problem+json" });
            });

            // Fastest: these payloads are small JSON lists where the CPU cost of a
            // higher level buys almost nothing over the wire.
            services.Configure<BrotliCompressionProviderOptions>(
                o => o.Level = CompressionLevel.Fastest);

            services.Configure<GzipCompressionProviderOptions>(
                o => o.Level = CompressionLevel.Fastest);

            return services;
        }
    }
}
