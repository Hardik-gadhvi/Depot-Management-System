namespace Core.Common
{
    /// <summary>
    /// The single error shape returned by the API. Every non-2xx response produced by
    /// <c>ExceptionMiddleware</c> uses this contract so the Angular client has exactly
    /// one error model to parse.
    /// </summary>
    public class ApiErrorResponse
    {
        public bool Success { get; init; }
        public string Message { get; init; } = string.Empty;
        public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();

        /// <summary>Correlates this response with the server-side log entry.</summary>
        public string TraceId { get; init; } = string.Empty;

        public static ApiErrorResponse Create(
            string message,
            string traceId,
            IReadOnlyList<string>? errors = null) =>
            new()
            {
                Success = false,
                Message = message,
                TraceId = traceId,
                Errors = errors ?? Array.Empty<string>()
            };
    }
}
