using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Core.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    /// <summary>
    /// User administration. Administrator-only in full: this is the surface that
    /// decides who may do anything at all, so it is not delegated to division or
    /// depot managers.
    ///
    /// Every mutation passes the caller's own id to the service, which is how the
    /// lock-out guards work — the API layer does not police them itself, because a
    /// rule enforced in a controller is a rule that a second controller can forget.
    /// </summary>
    [ApiController]
    [Route("api/users")]
    [Authorize(Roles = DmsRoles.Admin)]
    [Produces("application/json")]
    public class UserController : ControllerBase
    {
        private readonly IUserService _service;
        private readonly ICurrentUserService _currentUser;

        public UserController(IUserService service, ICurrentUserService currentUser)
        {
            _service = service;
            _currentUser = currentUser;
        }

        /// <summary>Lists user accounts, including deactivated ones.</summary>
        [HttpGet]
        [ProducesResponseType(typeof(PagedResponse<UserListItemDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<PagedResponse<UserListItemDto>>> Search(
            [FromQuery] UserQuery query,
            CancellationToken cancellationToken)
        {
            return Ok(await _service.SearchAsync(query, cancellationToken));
        }

        /// <summary>One account and every role it currently holds.</summary>
        /// <response code="404">No such user.</response>
        [HttpGet("{id:guid}")]
        [ProducesResponseType(typeof(UserDetailDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        public async Task<ActionResult<UserDetailDto>> GetById(
            Guid id,
            CancellationToken cancellationToken)
        {
            return Ok(await _service.GetByIdAsync(id, cancellationToken));
        }

        /// <summary>Creates an account together with its first role.</summary>
        /// <response code="201">The user was created and can sign in.</response>
        /// <response code="409">The email is already registered.</response>
        /// <response code="422">The role cannot be granted at the scope requested.</response>
        [HttpPost]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> Create(
            CreateUserDto dto,
            CancellationToken cancellationToken)
        {
            var id = await _service.CreateAsync(
                dto, _currentUser.GetRequiredUserId(), cancellationToken);

            return CreatedAtAction(nameof(GetById), new { id }, new { userId = id });
        }

        /// <summary>Grants a role, scoped to a division or depot where the role requires it.</summary>
        /// <response code="409">The user already holds this exact grant.</response>
        /// <response code="422">The role cannot be granted at the scope requested.</response>
        [HttpPost("{id:guid}/assignments")]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> AssignRole(
            Guid id,
            AssignRoleDto dto,
            CancellationToken cancellationToken)
        {
            var assignmentId = await _service.AssignRoleAsync(
                id, dto, _currentUser.GetRequiredUserId(), cancellationToken);

            return CreatedAtAction(nameof(GetById), new { id }, new { assignmentId });
        }

        /// <summary>Withdraws a role. Refused if it is the user's last one.</summary>
        /// <response code="204">The role was withdrawn and the user's sessions ended.</response>
        /// <response code="403">You cannot withdraw your own administrator role.</response>
        /// <response code="422">It is the last role, or the last administrator.</response>
        [HttpDelete("{id:guid}/assignments/{assignmentId:guid}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> RemoveAssignment(
            Guid id,
            Guid assignmentId,
            CancellationToken cancellationToken)
        {
            await _service.RemoveAssignmentAsync(
                id, assignmentId, _currentUser.GetRequiredUserId(), cancellationToken);

            return NoContent();
        }

        /// <summary>Restores sign-in for a deactivated account.</summary>
        [HttpPost("{id:guid}/activate")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Activate(Guid id, CancellationToken cancellationToken)
        {
            await _service.SetActiveAsync(
                id, true, _currentUser.GetRequiredUserId(), cancellationToken);

            return NoContent();
        }

        /// <summary>
        /// Withdraws sign-in and ends every live session. This is the intended way
        /// to remove someone's access; their history stays attributable.
        /// </summary>
        /// <response code="403">You cannot deactivate your own account.</response>
        /// <response code="422">This is the only administrator account.</response>
        [HttpPost("{id:guid}/deactivate")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
        {
            await _service.SetActiveAsync(
                id, false, _currentUser.GetRequiredUserId(), cancellationToken);

            return NoContent();
        }

        /// <summary>Sets a new password and ends the account's sessions.</summary>
        [HttpPost("{id:guid}/reset-password")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> ResetPassword(
            Guid id,
            ResetPasswordDto dto,
            CancellationToken cancellationToken)
        {
            await _service.ResetPasswordAsync(
                id, dto, _currentUser.GetRequiredUserId(), cancellationToken);

            return NoContent();
        }
    }
}
