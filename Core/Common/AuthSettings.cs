namespace Core.Common
{
    public class AuthSettings
    {
        public const string SectionName = "Auth";

        public RefreshCookieSettings RefreshCookie { get; set; } = new();
    }

    public class RefreshCookieSettings
    {
        public string Name { get; set; } = "dms_rt";

        /// <summary>
        /// Scopes the cookie to the refresh endpoints so it is not attached to
        /// every ordinary API call.
        /// </summary>
        public string Path { get; set; } = "/api/auth";

        /// <summary>
        /// "Strict" once the SPA and API share an origin behind a reverse proxy.
        /// Local development serves the client over http and the API over https,
        /// which is schemefully cross-site, so the cookie needs "None" there.
        /// </summary>
        public string SameSite { get; set; } = "None";

        /// <summary>Always true in practice — "None" is invalid without it.</summary>
        public bool Secure { get; set; } = true;
    }
}
