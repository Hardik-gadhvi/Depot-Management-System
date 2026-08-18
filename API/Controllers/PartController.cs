using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Core.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [ApiController]
    [Route("api/parts")]
    [Authorize]
    [Produces("application/json")]
    public class PartController : ControllerBase
    {
        private readonly IPartService _service;
        private readonly ICurrentUserService _currentUser;

        public PartController(IPartService service, ICurrentUserService currentUser)
        {
            _service = service;
            _currentUser = currentUser;
        }

        [HttpPost]
        [Authorize(Roles = DmsRoles.AdminOrDivisionManager)]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Create(
            CreatePartDto dto,
            CancellationToken cancellationToken)
        {
            var id = await _service.CreateAsync(
                dto, _currentUser.GetRequiredUserId(), cancellationToken);

            return CreatedAtAction(nameof(Create), new { id }, new { partId = id });
        }

        /// <summary>Searchable, sortable, paged parts catalogue.</summary>
        /// <remarks>
        /// Sort by <c>code</c> (default), <c>name</c> or <c>created</c>.
        /// Page size is capped at 100.
        /// </remarks>
        [HttpGet]
        [ProducesResponseType(typeof(PagedResponse<PartResponseDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Search(
            [FromQuery] PartQuery query,
            CancellationToken cancellationToken)
        {
            return Ok(await _service.SearchAsync(query, cancellationToken));
        }
    }
}
