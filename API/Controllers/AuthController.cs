using API.Extensions;
using API.Filters;
using Core.Common;
using Application.DTOs;
using Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace API.Controllers
{
    [ApiController]
    [Route("api/auth")]
    [Produces("application/json")]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;
        private readonly ICurrentUserService _currentUser;
        private readonly IOptions<AuthSettings> _authOptions;

        public AuthController(
            IAuthService authService,
            ICurrentUserService currentUser,
            IOptions<AuthSettings> authOptions)
        {
            _authService = authService;
            _currentUser = currentUser;
            _authOptions = authOptions;
        }

        /// <summary>Exchanges credentials for an access token.</summary>
        /// <remarks>
        /// The refresh token is returned as an httpOnly cookie, not in the body,
        /// so script cannot read it. Send credentials with the request.
        /// </remarks>
        /// <response code="200">Authenticated.</response>
        /// <response code="401">The credentials were not accepted.</response>
        [HttpPost("login")]
        [AllowAnonymous]
        [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
        public async Task<ActionResult<AuthResponseDto>> Login(
            LoginRequestDto request,
            CancellationToken cancellationToken)
        {
            var result = await _authService.LoginAsync(request, cancellationToken);

            Response.WriteRefreshCookie(
                _authOptions, result.RefreshToken, result.RefreshTokenExpiresAt);

            return Ok(result.Response);
        }

        /// <summary>Rotates the refresh cookie and issues a new access token.</summary>
        /// <response code="200">A new access token was issued.</response>
        /// <response code="401">The session has expired or the token was replayed.</response>
        [HttpPost("refresh")]
        [AllowAnonymous]
        [RequireCsrfHeader]
        [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
        public async Task<ActionResult<AuthResponseDto>> Refresh(CancellationToken cancellationToken)
        {
            var token = Request.ReadRefreshCookie(_authOptions);

            try
            {
                var result = await _authService.RefreshAsync(token ?? string.Empty, cancellationToken);

                Response.WriteRefreshCookie(
                    _authOptions, result.RefreshToken, result.RefreshTokenExpiresAt);

                return Ok(result.Response);
            }
            catch
            {
                // Whatever went wrong, the cookie the caller holds is no longer
                // usable — clearing it stops the client retrying a dead token.
                Response.ClearRefreshCookie(_authOptions);
                throw;
            }
        }

        /// <summary>Revokes the current refresh token and clears the cookie.</summary>
        /// <response code="204">Signed out. Also returned when no session existed.</response>
        [HttpPost("logout")]
        [AllowAnonymous]
        [RequireCsrfHeader]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> Logout(CancellationToken cancellationToken)
        {
            await _authService.LogoutAsync(Request.ReadRefreshCookie(_authOptions), cancellationToken);

            Response.ClearRefreshCookie(_authOptions);

            return NoContent();
        }

        /// <summary>The caller's own identity and roles.</summary>
        [HttpGet("me")]
        [Authorize]
        [ProducesResponseType(typeof(UserSummaryDto), StatusCodes.Status200OK)]
        public ActionResult<UserSummaryDto> Me()
        {
            return Ok(new UserSummaryDto
            {
                Id = _currentUser.GetRequiredUserId(),
                UserName = User.FindFirst("username")?.Value ?? string.Empty,
                Email = _currentUser.Email ?? string.Empty,
                Roles = _currentUser.Roles
            });
        }

    }
}
