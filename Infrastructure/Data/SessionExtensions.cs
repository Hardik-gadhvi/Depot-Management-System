using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Data
{
    /// <summary>
    /// The single way a user's live sessions are ended.
    ///
    /// Three unrelated events must do it — refresh-token reuse, deactivating an
    /// account, and resetting a password — and they were on course to grow three
    /// copies of the same loop. Marking without saving lets the caller commit the
    /// revocation in the same transaction as whatever caused it, so an account
    /// can never end up disabled with its sessions still alive.
    ///
    /// Note what this cannot do: an access token already issued stays valid until
    /// it expires. Revocation takes effect at the next refresh, which is the
    /// trade the short access-token lifetime is there to bound.
    /// </summary>
    internal static class SessionExtensions
    {
        public static async Task<int> RevokeRefreshTokensAsync(
            this DataContext context,
            Guid userId,
            DateTime now,
            CancellationToken cancellationToken)
        {
            var active = await context.RefreshTokens
                .Where(x => x.UserId == userId && !x.IsRevoked)
                .ToListAsync(cancellationToken);

            foreach (var token in active)
            {
                token.IsRevoked = true;
                token.RevokedAt = now;
            }

            return active.Count;
        }
    }
}
