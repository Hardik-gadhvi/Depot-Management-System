using System.Net;

namespace Core.Exceptions
{
    /// <summary>
    /// A domain invariant was violated — insufficient stock, an illegal workflow
    /// transition, receiving more than was ordered. The request is syntactically fine;
    /// the business refuses it.
    /// </summary>
    public class BusinessRuleException : AppException
    {
        public BusinessRuleException(string message)
            : base(message, HttpStatusCode.UnprocessableEntity)
        {
        }

        public BusinessRuleException(string message, IReadOnlyList<string> errors)
            : base(message, HttpStatusCode.UnprocessableEntity, errors)
        {
        }
    }
}
