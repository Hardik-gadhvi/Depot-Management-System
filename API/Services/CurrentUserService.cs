using Core.Authorization;
using Core.Common;
using Core.Exceptions;
using Application.Interfaces;
using System.Security.Claims;

namespace API.Services
{
    /// <summary>
    /// Reads the caller's identity from the token the JWT middleware already
    /// validated. Lives in the API project because HttpContext is an API concern;
    /// Infrastructure depends only on the <see cref="ICurrentUserService"/>
    /// abstraction in Core.
    /// </summary>
    public class CurrentUserService : ICurrentUserService
    {
        private readonly IHttpContextAccessor _httpContextAccessor;

        public CurrentUserService(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        private ClaimsPrincipal? Principal => _httpContextAccessor.HttpContext?.User;

        public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated ?? false;

        public Guid? UserId =>
            Guid.TryParse(Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
                ? id
                : null;

        public string? Email => Principal?.FindFirstValue(ClaimTypes.Email);

        public IReadOnlyList<string> Roles =>
            Principal?.FindAll(ClaimTypes.Role).Select(c => c.Value).ToArray()
            ?? Array.Empty<string>();

        /// <summary>
        /// Rebuilt per access rather than cached: the principal is fixed for the
        /// lifetime of a request, and a scoped service already lives exactly that
        /// long, so there is nothing to gain and a stale field to get wrong.
        /// </summary>
        public AccessScope Scope =>
            AccessScope.From(Roles, ClaimedIds(DmsClaims.Division), ClaimedIds(DmsClaims.Depot));

        /// <summary>
        /// A malformed id is dropped rather than throwing. The token was signed by
        /// this system, so a value that will not parse is a bug on the issuing
        /// side — and narrowing what the caller sees is the safe way to fail.
        /// </summary>
        private IEnumerable<Guid> ClaimedIds(string claimType) =>
            Principal?.FindAll(claimType)
                .Select(claim => Guid.TryParse(claim.Value, out var id) ? id : (Guid?)null)
                .Where(id => id.HasValue)
                .Select(id => id!.Value)
            ?? Enumerable.Empty<Guid>();

        public Guid GetRequiredUserId() =>
            UserId ?? throw new UnauthorizedException(
                "The access token does not identify a user.");

        public bool IsInRole(string role) => Principal?.IsInRole(role) ?? false;
    }
}
