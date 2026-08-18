using System.Net;

namespace Core.Exceptions
{
    /// <summary>
    /// Base type for every exception the application throws deliberately.
    /// Anything deriving from this is considered a "known" failure: the middleware
    /// is allowed to surface its message to the client, including in production.
    /// Any other exception is treated as an unexpected fault and is masked.
    /// </summary>
    public abstract class AppException : Exception
    {
        protected AppException(
            string message,
            HttpStatusCode statusCode,
            IReadOnlyList<string>? errors = null)
            : base(message)
        {
            StatusCode = statusCode;
            Errors = errors ?? Array.Empty<string>();
        }

        public HttpStatusCode StatusCode { get; }

        /// <summary>
        /// Field-level or rule-level detail. Empty for exceptions that only carry a message.
        /// </summary>
        public IReadOnlyList<string> Errors { get; }
    }
}
