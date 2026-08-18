using Core.Common;
using Microsoft.Extensions.Options;

namespace API.Extensions
{
    /// <summary>
    /// The only place the refresh token touches the wire. Writing it exclusively
    /// as an httpOnly cookie is what keeps it out of reach of injected script.
    /// </summary>
    public static class RefreshCookieExtensions
    {
        public static void WriteRefreshCookie(
            this HttpResponse response,
            IOptions<AuthSettings> options,
            string token,
            DateTime expiresAtUtc)
        {
            var settings = options.Value.RefreshCookie;

            response.Cookies.Append(settings.Name, token, new CookieOptions
            {
                HttpOnly = true,
                Secure = settings.Secure,
                SameSite = ParseSameSite(settings.SameSite),
                Path = settings.Path,
                Expires = new DateTimeOffset(expiresAtUtc, TimeSpan.Zero),
                IsEssential = true
            });
        }

        public static void ClearRefreshCookie(
            this HttpResponse response,
            IOptions<AuthSettings> options)
        {
            var settings = options.Value.RefreshCookie;

            // Path and SameSite must match the original for the browser to
            // recognise this as the same cookie and drop it.
            response.Cookies.Delete(settings.Name, new CookieOptions
            {
                HttpOnly = true,
                Secure = settings.Secure,
                SameSite = ParseSameSite(settings.SameSite),
                Path = settings.Path
            });
        }

        public static string? ReadRefreshCookie(
            this HttpRequest request,
            IOptions<AuthSettings> options)
        {
            return request.Cookies.TryGetValue(options.Value.RefreshCookie.Name, out var value)
                ? value
                : null;
        }

        private static SameSiteMode ParseSameSite(string value) => value switch
        {
            "Strict" => SameSiteMode.Strict,
            "Lax" => SameSiteMode.Lax,
            "None" => SameSiteMode.None,
            _ => throw new InvalidOperationException(
                $"Auth:RefreshCookie:SameSite must be Strict, Lax or None — got '{value}'.")
        };
    }
}
