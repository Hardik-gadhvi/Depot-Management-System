namespace API.Middleware
{
    /// <summary>
    /// Establishes one identifier that ties together the client's request, every log
    /// entry produced while handling it, and the traceId returned on failure.
    /// Honours an inbound X-Correlation-Id so a call chain keeps a single id.
    /// </summary>
    public class CorrelationIdMiddleware
    {
        public const string HeaderName = "X-Correlation-Id";

        private readonly RequestDelegate _next;

        public CorrelationIdMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context, ILogger<CorrelationIdMiddleware> logger)
        {
            var correlationId = ResolveCorrelationId(context);

            // TraceIdentifier is what ExceptionMiddleware reports back to the client,
            // so aligning it here makes the returned traceId the correlation id.
            context.TraceIdentifier = correlationId;

            context.Response.OnStarting(() =>
            {
                context.Response.Headers[HeaderName] = correlationId;
                return Task.CompletedTask;
            });

            using (logger.BeginScope(new Dictionary<string, object>
                   {
                       ["CorrelationId"] = correlationId,
                       ["RequestPath"] = context.Request.Path.Value ?? string.Empty
                   }))
            {
                await _next(context);
            }
        }

        private static string ResolveCorrelationId(HttpContext context)
        {
            if (context.Request.Headers.TryGetValue(HeaderName, out var inbound))
            {
                var candidate = inbound.ToString();

                // Bounded and sanitised: this value is echoed in a response header,
                // so it must not carry caller-controlled control characters.
                if (!string.IsNullOrWhiteSpace(candidate) &&
                    candidate.Length <= 64 &&
                    candidate.All(c => char.IsLetterOrDigit(c) || c is '-' or '_'))
                {
                    return candidate;
                }
            }

            return context.TraceIdentifier;
        }
    }
}
