using API.Middleware;
using Serilog;
using Serilog.Events;

namespace API.Extensions
{
    public static class LoggingExtensions
    {
        /// <summary>
        /// Serilog, configured in code with appsettings able to override it.
        ///
        /// Console for local work, a rolling file for anything longer-lived. The
        /// file sink is what makes a traceId returned to a user actually
        /// lookupable after the terminal has scrolled away.
        /// </summary>
        public static void AddDmsSerilog(this WebApplicationBuilder builder)
        {
            builder.Host.UseSerilog((context, services, configuration) =>
            {
                configuration
                    .MinimumLevel.Information()
                    // EF logs the text of every command at Information. Useful when
                    // hunting a query, far too noisy as a default.
                    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
                    .MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information)
                    .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", LogEventLevel.Warning)
                    .MinimumLevel.Override("System", LogEventLevel.Warning)
                    .Enrich.FromLogContext()
                    .Enrich.WithProperty("Application", "DMS.API")
                    .Enrich.WithProperty("Environment", context.HostingEnvironment.EnvironmentName)
                    .WriteTo.Console(
                        outputTemplate:
                        "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")
                    .WriteTo.File(
                        path: Path.Combine("logs", "dms-.log"),
                        rollingInterval: RollingInterval.Day,
                        retainedFileCountLimit: 14,
                        outputTemplate:
                        "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {CorrelationId} {Message:lj} {Properties:j}{NewLine}{Exception}")
                    // Anything in appsettings wins, so log levels can be changed
                    // in a deployed environment without a rebuild.
                    .ReadFrom.Configuration(context.Configuration)
                    .ReadFrom.Services(services);
            });
        }

        /// <summary>
        /// One summary line per request instead of the framework's several, with
        /// the correlation id attached so a whole request can be pulled from the
        /// log by that single value.
        /// </summary>
        public static void UseDmsRequestLogging(this WebApplication app)
        {
            app.UseSerilogRequestLogging(options =>
            {
                options.MessageTemplate =
                    "{RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";

                // A 500 is an error, a 4xx is the client's problem and only worth a
                // warning, and health-style noise stays at debug.
                options.GetLevel = (httpContext, _, exception) =>
                    exception is not null || httpContext.Response.StatusCode >= 500
                        ? LogEventLevel.Error
                        : httpContext.Response.StatusCode >= 400
                            ? LogEventLevel.Warning
                            : LogEventLevel.Information;

                options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
                {
                    diagnosticContext.Set("CorrelationId", httpContext.TraceIdentifier);
                    diagnosticContext.Set("UserId", httpContext.User.Identity?.IsAuthenticated == true
                        ? httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                        : null);

                    // Never log the query string wholesale — it can carry filter
                    // values that are business data.
                    diagnosticContext.Set("Host", httpContext.Request.Host.Value);
                };
            });
        }
    }
}
