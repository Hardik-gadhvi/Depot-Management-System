using Core.Entities;
using System;
using System.Collections.Generic;

namespace Application.Interfaces
{
    public interface IJwtTokenService
    {
        /// <summary>
        /// Issues an access token carrying the caller's roles and the grants that
        /// scope them, so a query can be filtered without a round trip to the
        /// mappings table on every request.
        /// </summary>
        AccessToken GenerateAccessToken(User user, UserGrants grants);

        /// <summary>
        /// Produces a new refresh token. The entity carries only the hash; the raw
        /// value is returned separately and must go straight into the cookie.
        /// </summary>
        RefreshTokenResult GenerateRefreshToken(Guid userId);

        /// <summary>Hashes a presented token so it can be matched against storage.</summary>
        string HashRefreshToken(string rawToken);
    }

    /// <summary>
    /// What a user's active mappings amount to: the roles they hold and the parts
    /// of the organisation those roles apply to.
    /// </summary>
    public record UserGrants(
        IReadOnlyList<string> Roles,
        IReadOnlyList<Guid> DivisionIds,
        IReadOnlyList<Guid> DepotIds);

    public record AccessToken(string Value, DateTime ExpiresAtUtc);

    public record RefreshTokenResult(RefreshToken Entity, string RawToken);
}
