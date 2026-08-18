using System.Net;

namespace Core.Exceptions
{
    /// <summary>The request was well-formed but failed field-level validation.</summary>
    public class ValidationException : AppException
    {
        private const string DefaultMessage = "One or more validation errors occurred.";

        public ValidationException(IReadOnlyList<string> errors)
            : base(DefaultMessage, HttpStatusCode.UnprocessableEntity, errors)
        {
        }

        public ValidationException(string error)
            : base(DefaultMessage, HttpStatusCode.UnprocessableEntity, new[] { error })
        {
        }

        public ValidationException(string message, IReadOnlyList<string> errors)
            : base(message, HttpStatusCode.UnprocessableEntity, errors)
        {
        }
    }
}
