using System.Net;

namespace Core.Exceptions
{
    /// <summary>The caller is authenticated but is not permitted to perform this action.</summary>
    public class ForbiddenException : AppException
    {
        public ForbiddenException(string message = "You do not have permission to perform this action.")
            : base(message, HttpStatusCode.Forbidden)
        {
        }
    }
}
