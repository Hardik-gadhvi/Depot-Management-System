using System.Net;

namespace Core.Exceptions
{
    /// <summary>The request itself is malformed or self-contradictory.</summary>
    public class BadRequestException : AppException
    {
        public BadRequestException(string message)
            : base(message, HttpStatusCode.BadRequest)
        {
        }
    }
}
