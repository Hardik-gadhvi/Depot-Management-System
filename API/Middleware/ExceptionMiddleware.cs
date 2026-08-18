using System.Net;
using System.Text.Json;
using Core.Common;
using Core.Exceptions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace API.Middleware
{
    /// <summary>
    /// Terminal error handler. Converts every unhandled exception into the single
    /// <see cref="ApiErrorResponse"/> contract.
    ///
    /// Known failures (<see cref="AppException"/>) map to their own status code and
    /// keep their message. Everything else is a fault: it is logged in full, and the
    /// client receives a generic message plus the traceId needed to look it up.
    /// </summary>
    public class ExceptionMiddleware
    {
        private const string UnexpectedErrorMessage =
            "An unexpected error occurred. Quote the trace id when reporting this.";

        private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

        private readonly RequestDelegate _next;
        private readonly ILogger<ExceptionMiddleware> _logger;
        private readonly IHostEnvironment _environment;

        public ExceptionMiddleware(
            RequestDelegate next,
            ILogger<ExceptionMiddleware> logger,
            IHostEnvironment environment)
        {
            _next = next;
            _logger = logger;
            _environment = environment;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (AppException ex)
            {
                // Expected outcome of a business rule — a warning, not an error.
                _logger.LogWarning(
                    "Handled {ExceptionType} on {Method} {Path}: {Message}",
                    ex.GetType().Name,
                    context.Request.Method,
                    context.Request.Path,
                    ex.Message);

                await WriteAsync(context, ex.StatusCode, ex.Message, ex.Errors);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                // Two callers changed the same stock balance at once. The xmin
                // token caught it, so nothing was lost — the caller just needs to
                // reread and retry against the current figure.
                _logger.LogWarning(
                    ex,
                    "Concurrent modification on {Method} {Path}",
                    context.Request.Method,
                    context.Request.Path);

                await WriteAsync(
                    context,
                    HttpStatusCode.Conflict,
                    "Someone else changed this record while you were working on it. " +
                    "Reload and try again.",
                    Array.Empty<string>());
            }
            catch (DbUpdateException ex) when (TryMapDatabaseError(ex, out var mapped))
            {
                // A constraint the service checks for explicitly can still fire
                // under a race between the check and the insert. Mapping it keeps
                // the caller on the same contract instead of seeing a 500.
                _logger.LogWarning(
                    ex,
                    "Database constraint violation on {Method} {Path}",
                    context.Request.Method,
                    context.Request.Path);

                await WriteAsync(context, mapped.Status, mapped.Message, Array.Empty<string>());
            }
            catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
            {
                // The caller disconnected. Nothing to report and nowhere to report it.
                _logger.LogInformation(
                    "Request cancelled by client: {Method} {Path}",
                    context.Request.Method,
                    context.Request.Path);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Unhandled exception on {Method} {Path}",
                    context.Request.Method,
                    context.Request.Path);

                // Detail is surfaced in development only; never in production.
                var message = _environment.IsDevelopment() ? ex.Message : UnexpectedErrorMessage;
                var errors = _environment.IsDevelopment() && ex.StackTrace is not null
                    ? new[] { ex.StackTrace }
                    : Array.Empty<string>();

                await WriteAsync(context, HttpStatusCode.InternalServerError, message, errors);
            }
        }

        /// <summary>
        /// Translates the PostgreSQL integrity errors we can describe usefully.
        /// Anything else falls through to the generic handler, because guessing at
        /// an unknown database fault would tell the caller something untrue.
        /// </summary>
        private static bool TryMapDatabaseError(
            DbUpdateException exception,
            out (HttpStatusCode Status, string Message) mapped)
        {
            if (exception.InnerException is PostgresException postgres)
            {
                switch (postgres.SqlState)
                {
                    case PostgresErrorCodes.UniqueViolation:
                        mapped = (HttpStatusCode.Conflict,
                            "That record already exists. Check for a duplicate code or name.");
                        return true;

                    case PostgresErrorCodes.ForeignKeyViolation:
                        mapped = (HttpStatusCode.UnprocessableEntity,
                            "The request references a record that does not exist.");
                        return true;

                    case PostgresErrorCodes.NotNullViolation:
                    case PostgresErrorCodes.CheckViolation:
                        mapped = (HttpStatusCode.UnprocessableEntity,
                            "The request violates a data rule and was rejected.");
                        return true;
                }
            }

            mapped = default;
            return false;
        }

        private static async Task WriteAsync(
            HttpContext context,
            HttpStatusCode statusCode,
            string message,
            IReadOnlyList<string> errors)
        {
            if (context.Response.HasStarted)
            {
                // The body is already on the wire; overwriting it would corrupt the response.
                return;
            }

            context.Response.Clear();
            context.Response.StatusCode = (int)statusCode;
            context.Response.ContentType = "application/json";

            var payload = ApiErrorResponse.Create(message, context.TraceIdentifier, errors);

            await context.Response.WriteAsync(
                JsonSerializer.Serialize(payload, SerializerOptions),
                context.RequestAborted);
        }
    }
}
