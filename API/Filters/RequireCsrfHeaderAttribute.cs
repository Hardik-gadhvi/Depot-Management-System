using Core.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace API.Filters
{
    /// <summary>
    /// CSRF protection for the cookie-authenticated endpoints.
    ///
    /// The refresh cookie is sent with SameSite=None in development (the SPA is
    /// served over http and the API over https, which is schemefully cross-site),
    /// so a forged cross-origin request would otherwise carry it.
    ///
    /// Requiring a non-simple request header forces the browser to send a CORS
    /// preflight, and the preflight is answered against an explicit origin
    /// allow-list. A page on another origin therefore cannot make the call at all —
    /// it never gets past OPTIONS. Form posts and image tags cannot set headers,
    /// so they are excluded by construction.
    /// </summary>
    public sealed class RequireCsrfHeaderAttribute : ActionFilterAttribute
    {
        public const string HeaderName = "X-DMS-Client";

        public override void OnActionExecuting(ActionExecutingContext context)
        {
            if (!context.HttpContext.Request.Headers.ContainsKey(HeaderName))
            {
                var payload = ApiErrorResponse.Create(
                    $"The {HeaderName} header is required for this request.",
                    context.HttpContext.TraceIdentifier);

                context.Result = new BadRequestObjectResult(payload);
                return;
            }

            base.OnActionExecuting(context);
        }
    }
}
