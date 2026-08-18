using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Core.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    /// <summary>
    /// The tyre register.
    ///
    /// Reading is open to any signed-in user and filtered to their depots. Fitting
    /// and removing are depot-side work, so they carry the same role gate as
    /// issuing stock — it is the same kind of act: something physical happened at
    /// a depot and the record has to follow.
    /// </summary>
    [ApiController]
    [Route("api/tyres")]
    [Authorize]
    [Produces("application/json")]
    public class TyreController : ControllerBase
    {
        private readonly ITyreService _service;
        private readonly ICurrentUserService _currentUser;

        public TyreController(ITyreService service, ICurrentUserService currentUser)
        {
            _service = service;
            _currentUser = currentUser;
        }

        /// <summary>The tyres held at the depots you can see.</summary>
        /// <remarks>
        /// Filter by depot, status (<c>InStock</c>, <c>Fitted</c>, <c>Scrapped</c>)
        /// and whether the warranty has run out. Sort by <c>number</c> (default),
        /// <c>size</c> or <c>warranty</c>.
        /// </remarks>
        [HttpGet]
        [ProducesResponseType(typeof(PagedResponse<TyreResponseDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<PagedResponse<TyreResponseDto>>> Search(
            [FromQuery] TyreQuery query,
            CancellationToken cancellationToken)
        {
            return Ok(await _service.SearchAsync(query, cancellationToken));
        }

        /// <summary>One tyre, with every vehicle it has been on.</summary>
        [HttpGet("{id:guid}")]
        [ProducesResponseType(typeof(TyreDetailDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        public async Task<ActionResult<TyreDetailDto>> GetById(
            Guid id,
            CancellationToken cancellationToken)
        {
            return Ok(await _service.GetByIdAsync(id, cancellationToken));
        }

        /// <summary>Adds a tyre to a depot's stock.</summary>
        /// <response code="409">That tyre number is already registered.</response>
        [HttpPost]
        [Authorize(Roles = DmsRoles.AdminOrDepotManager)]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Create(
            CreateTyreDto dto,
            CancellationToken cancellationToken)
        {
            var id = await _service.CreateAsync(
                dto, _currentUser.GetRequiredUserId(), cancellationToken);

            return CreatedAtAction(nameof(GetById), new { id }, new { tyreId = id });
        }

        /// <summary>Puts the tyre on a vehicle.</summary>
        /// <remarks>
        /// If that wheel already carries a tyre, it comes off in the same
        /// transaction and is recorded as the one replaced — a swap is one act, not
        /// two requests.
        /// </remarks>
        /// <response code="422">The tyre is already fitted, or has been scrapped.</response>
        [HttpPost("{id:guid}/fit")]
        [Authorize(Roles = DmsRoles.AdminOrDepotManager)]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> Fit(
            Guid id,
            FitTyreDto dto,
            CancellationToken cancellationToken)
        {
            var installationId = await _service.FitAsync(
                id, dto, _currentUser.GetRequiredUserId(), cancellationToken);

            return CreatedAtAction(nameof(GetById), new { id }, new { installationId });
        }

        /// <summary>Takes the tyre off, back to stock or to scrap.</summary>
        /// <response code="422">The tyre is not on a vehicle.</response>
        [HttpPost("{id:guid}/remove")]
        [Authorize(Roles = DmsRoles.AdminOrDepotManager)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> Remove(
            Guid id,
            RemoveTyreDto dto,
            CancellationToken cancellationToken)
        {
            await _service.RemoveAsync(id, dto, _currentUser.GetRequiredUserId(), cancellationToken);

            return NoContent();
        }

        /// <summary>Scraps a tyre that is in stock.</summary>
        /// <response code="422">The tyre is on a vehicle, or is already scrapped.</response>
        [HttpPost("{id:guid}/scrap")]
        [Authorize(Roles = DmsRoles.AdminOrDepotManager)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> Scrap(Guid id, CancellationToken cancellationToken)
        {
            await _service.ScrapAsync(id, _currentUser.GetRequiredUserId(), cancellationToken);

            return NoContent();
        }

        /// <summary>Installation history — which tyres went on which vehicles, and when.</summary>
        /// <remarks>
        /// <c>current=true</c> gives what is on the road right now;
        /// <c>current=false</c> gives what has come off.
        /// </remarks>
        [HttpGet("installations")]
        [ProducesResponseType(typeof(PagedResponse<TyreInstallationDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<PagedResponse<TyreInstallationDto>>> Installations(
            [FromQuery] TyreInstallationQuery query,
            CancellationToken cancellationToken)
        {
            return Ok(await _service.SearchInstallationsAsync(query, cancellationToken));
        }
    }
}
