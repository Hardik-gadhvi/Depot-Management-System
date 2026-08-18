using System;

namespace Core.Entities
{
    public class RefreshToken : BaseEntity
    {
        public Guid UserId { get; set; }
        public User User { get; set; } = null!;

        /// <summary>
        /// SHA-256 hash of the token, never the token itself. The raw value exists
        /// only in the client's cookie, so a database disclosure cannot be replayed
        /// to impersonate a user.
        /// </summary>
        public string TokenHash { get; set; } = null!;

        public DateTime ExpiryDate { get; set; }

        public bool IsRevoked { get; set; }
        public DateTime? RevokedAt { get; set; }

        /// <summary>
        /// The token issued when this one was rotated. Presenting a token that has
        /// already been replaced means the value leaked, which triggers revocation
        /// of the whole chain.
        /// </summary>
        public Guid? ReplacedByTokenId { get; set; }

        public bool IsExpired(DateTime utcNow) => ExpiryDate <= utcNow;

        public bool IsUsable(DateTime utcNow) => !IsRevoked && !IsExpired(utcNow);
    }
}
