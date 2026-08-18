namespace Core.Common
{
    /// <summary>
    /// Envelope for a successful response that carries a payload.
    /// Used where the client benefits from a uniform shape (lists, command results).
    /// Plain 204/404 responses are left unwrapped — HTTP already says enough.
    /// </summary>
    public class ApiResponse<T>
    {
        public bool Success { get; init; } = true;
        public string? Message { get; init; }
        public T? Data { get; init; }

        public static ApiResponse<T> Ok(T data, string? message = null) =>
            new() { Data = data, Message = message };
    }

    /// <summary>Envelope for a successful response with no payload.</summary>
    public class ApiResponse
    {
        public bool Success { get; init; } = true;
        public string? Message { get; init; }

        public static ApiResponse Ok(string? message = null) => new() { Message = message };
    }
}
