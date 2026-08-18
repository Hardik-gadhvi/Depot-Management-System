using System.Net;

namespace Core.Exceptions
{
    /// <summary>The caller could not be authenticated.</summary>
    public class UnauthorizedException : AppException
    {
        public UnauthorizedException(string message = "Authentication is required to access this resource.")
            : base(message, HttpStatusCode.Unauthorized)
        {
        }
    }
}
