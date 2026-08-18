using Application.DTOs;
using Application.Interfaces;
using Core.Common;
using Core.Exceptions;
using Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    /// <summary>
    /// The caller's own account.
    ///
    /// Nothing here takes a user id: every route acts on whoever is holding the
    /// token. That is the whole point of keeping this apart from
    /// <c>/api/users</c> — there is no parameter here that could name somebody
    /// else, so no authorization check to get wrong.
    ///
    /// The one exception is fetching a photo, which names a user because photos
    /// appear beside colleagues' names on shared screens.
    /// </summary>
    [ApiController]
    [Route("api/profile")]
    [Authorize]
    [Produces("application/json")]
    public class ProfileController : ControllerBase
    {
        private readonly IProfileService _service;

        public ProfileController(IProfileService service)
        {
            _service = service;
        }

        /// <summary>Who you are.</summary>
        [HttpGet]
        [ProducesResponseType(typeof(ProfileDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<ProfileDto>> Get(CancellationToken cancellationToken)
        {
            return Ok(await _service.GetAsync(cancellationToken));
        }

        /// <summary>Updates the fields that need nothing proved: name and phone.</summary>
        [HttpPut]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> Update(
            UpdateProfileDto dto,
            CancellationToken cancellationToken)
        {
            await _service.UpdateAsync(dto, cancellationToken);

            return NoContent();
        }

        /// <summary>Changes the sign-in email. Requires the current password.</summary>
        /// <remarks>
        /// No verification message is sent: this system has no mail transport, so
        /// there is nothing that could confirm the new address. The password check
        /// is what stands in for it, and the screen says so.
        /// </remarks>
        /// <response code="401">The current password was not accepted.</response>
        /// <response code="409">Another account already uses that email.</response>
        [HttpPost("email")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> ChangeEmail(
            ChangeEmailDto dto,
            CancellationToken cancellationToken)
        {
            await _service.ChangeEmailAsync(dto, cancellationToken);

            return NoContent();
        }

        /// <summary>Changes your own password, proving you know the current one.</summary>
        /// <remarks>
        /// Ends every session including this one — sign in again with the new
        /// password. An administrator resetting somebody else's password is a
        /// different act with a different endpoint.
        /// </remarks>
        /// <response code="401">The current password was not accepted.</response>
        [HttpPost("password")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> ChangePassword(
            ChangePasswordDto dto,
            CancellationToken cancellationToken)
        {
            await _service.ChangePasswordAsync(dto, cancellationToken);

            return NoContent();
        }

        /// <summary>Settings that follow you rather than the browser.</summary>
        [HttpGet("preferences")]
        [ProducesResponseType(typeof(PreferencesDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<PreferencesDto>> GetPreferences(
            CancellationToken cancellationToken)
        {
            return Ok(await _service.GetPreferencesAsync(cancellationToken));
        }

        /// <summary>Saves preferences and returns them as stored, after clamping.</summary>
        [HttpPut("preferences")]
        [ProducesResponseType(typeof(PreferencesDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<PreferencesDto>> UpdatePreferences(
            PreferencesDto dto,
            CancellationToken cancellationToken)
        {
            return Ok(await _service.UpdatePreferencesAsync(dto, cancellationToken));
        }

        /// <summary>Uploads a profile photo.</summary>
        /// <remarks>
        /// The image type is decided by inspecting the bytes; the browser's
        /// <c>Content-Type</c> is ignored. JPEG, PNG and WebP, up to 2 MB.
        /// </remarks>
        /// <response code="422">Not an accepted image, or too large.</response>
        [HttpPost("photo")]
        [RequestSizeLimit(MaxUploadBytes)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> UploadPhoto(
            IFormFile file,
            CancellationToken cancellationToken)
        {
            if (file is null || file.Length == 0)
                throw new BadRequestException("Choose a file to upload.");

            // Bounded twice: the framework rejects an oversized request before it
            // is read, and the service checks the bytes it actually got. The first
            // stops the memory being spent, the second is the rule.
            if (file.Length > ProfileService.MaxPhotoBytes)
            {
                throw new BusinessRuleException(
                    "That image is too large.",
                    new[] { $"Photos must be {ProfileService.MaxPhotoBytes / (1024 * 1024)} MB or smaller." });
            }

            using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer, cancellationToken);

            await _service.SetPhotoAsync(buffer.ToArray(), cancellationToken);

            return NoContent();
        }

        /// <summary>Removes your photo. Succeeds whether or not there was one.</summary>
        [HttpDelete("photo")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> RemovePhoto(CancellationToken cancellationToken)
        {
            await _service.RemovePhotoAsync(cancellationToken);

            return NoContent();
        }

        /// <summary>Fetches a user's photo. Any signed-in caller may see a colleague's.</summary>
        /// <response code="404">That user has no photo.</response>
        [HttpGet("photo/{userId:guid}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetPhoto(Guid userId, CancellationToken cancellationToken)
        {
            var photo = await _service.GetPhotoAsync(userId, cancellationToken);

            if (photo is null)
            {
                return NotFound();
            }

            // nosniff so a browser cannot decide the bytes are something more
            // interesting than the image type we verified them to be. The content
            // type came from the bytes, so this closes the loop on both ends.
            Response.Headers.XContentTypeOptions = "nosniff";

            // Private: an avatar belongs to the user who asked, and a shared cache
            // has no business holding it. The client busts this with the version
            // from the profile, so a long max-age is safe.
            Response.Headers.CacheControl = "private,max-age=3600";

            return File(photo.Content, photo.ContentType);
        }

        /// <summary>
        /// Slightly above the service's own limit, so an over-sized upload is
        /// refused by our rule with a readable message rather than by Kestrel with
        /// a bare 413.
        /// </summary>
        private const long MaxUploadBytes = ProfileService.MaxPhotoBytes + 64 * 1024;
    }
}
