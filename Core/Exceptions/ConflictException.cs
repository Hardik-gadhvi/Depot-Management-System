using System.Net;

namespace Core.Exceptions
{
    /// <summary>
    /// The action conflicts with the current state of the resource — a duplicate key,
    /// a concurrent modification, or an attempt to repeat a one-time operation.
    /// </summary>
    public class ConflictException : AppException
    {
        public ConflictException(string message)
            : base(message, HttpStatusCode.Conflict)
        {
        }
    }
}
