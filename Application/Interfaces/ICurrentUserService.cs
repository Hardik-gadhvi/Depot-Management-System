using Core.Authorization;
using System;
using System.Collections.Generic;

namespace Application.Interfaces
{
    /// <summary>
    /// The authenticated caller, taken from the validated access token.
    ///
    /// Services use this instead of accepting a user id on the request body.
    /// Previously CreatePurchaseRequestDto, CreateGRNDto and CreateStockIssueDto
    /// each carried the acting user's id, which let any caller attribute an action
    /// to somebody else.
    /// </summary>
    public interface ICurrentUserService
    {
        Guid? UserId { get; }
        string? Email { get; }
        IReadOnlyList<string> Roles { get; }
        bool IsAuthenticated { get; }

        /// <summary>
        /// How much of the organisation this caller may see, from their token.
        ///
        /// Read by the services rather than passed down from a controller: a
        /// filter that each controller has to remember to apply is a filter that
        /// the next controller will not.
        /// </summary>
        AccessScope Scope { get; }

        /// <summary>
        /// The caller's id, or <see cref="Core.Exceptions.UnauthorizedException"/>
        /// when the request is anonymous. Use this wherever a user id is required
        /// so the failure is a 401 rather than a null-reference.
        /// </summary>
        Guid GetRequiredUserId();

        bool IsInRole(string role);
    }
}
