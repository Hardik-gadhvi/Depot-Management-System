using System;
using System.Collections.Generic;

namespace Application.DTOs
{
    /// <summary>
    /// What the client receives on sign-in and on refresh.
    ///
    /// The refresh token is deliberately absent: it is delivered as an httpOnly
    /// cookie so script cannot read it. Only the short-lived access token crosses
    /// into JavaScript, and it is held in memory rather than storage.
    /// </summary>
    public class AuthResponseDto
    {
        public string AccessToken { get; set; } = null!;

        /// <summary>Absolute UTC expiry, so the client can refresh proactively.</summary>
        public DateTime AccessTokenExpiresAt { get; set; }

        public UserSummaryDto User { get; set; } = null!;
    }

    public class UserSummaryDto
    {
        public Guid Id { get; set; }
        public string UserName { get; set; } = null!;
        public string Email { get; set; } = null!;
        public IReadOnlyList<string> Roles { get; set; } = Array.Empty<string>();
    }

    /// <summary>
    /// Carries the raw refresh token back to the API layer, which is the only
    /// place allowed to write it to a cookie. It never appears in a response body.
    /// </summary>
    public class AuthResult
    {
        public AuthResponseDto Response { get; set; } = null!;
        public string RefreshToken { get; set; } = null!;
        public DateTime RefreshTokenExpiresAt { get; set; }
    }
}
