using System.Net;

namespace Core.Exceptions
{
    /// <summary>The requested resource does not exist, or is not visible to the caller.</summary>
    public class NotFoundException : AppException
    {
        public NotFoundException(string message)
            : base(message, HttpStatusCode.NotFound)
        {
        }

        public NotFoundException(string resourceName, object key)
            : base($"{resourceName} '{key}' was not found.", HttpStatusCode.NotFound)
        {
        }
    }
}
