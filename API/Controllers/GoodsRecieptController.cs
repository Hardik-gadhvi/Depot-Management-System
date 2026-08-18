using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Core.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [ApiController]
    [Route("api/grn")]
    [Authorize]
    [Produces("application/json")]
    public class GoodsReceiptController : ControllerBase
    {
        private readonly IGoodsReceiptService _service;
        private readonly ICurrentUserService _currentUser;

        public GoodsReceiptController(
            IGoodsReceiptService service,
            ICurrentUserService currentUser)
        {
            _service = service;
            _currentUser = currentUser;
        }

        /// <summary>Records receipt of goods and posts the quantities to stock.</summary>
        /// <remarks>
        /// Send an <c>idempotencyKey</c> to make a retry safe: replaying the same
        /// key returns the original receipt rather than posting stock twice.
        /// </remarks>
        /// <response code="422">
        /// The receipt includes parts that were not ordered, or would exceed the
        /// quantity ordered.
        /// </response>
        [HttpPost]
        [Authorize(Roles = DmsRoles.AdminOrDepotManager)]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> Create(
            CreateGRNDto dto,
            CancellationToken cancellationToken)
        {
            var id = await _service.CreateAsync(
                dto, _currentUser.GetRequiredUserId(), cancellationToken);

            return CreatedAtAction(nameof(GetById), new { id }, new { grnId = id });
        }

        /// <summary>Searchable, filterable, paged goods receipts.</summary>
        /// <remarks>Filter by depot, purchase order and received-date range.</remarks>
        [HttpGet]
        [ProducesResponseType(typeof(PagedResponse<GoodsReceiptSummaryDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Search(
            [FromQuery] GoodsReceiptQuery query,
            CancellationToken cancellationToken)
        {
            return Ok(await _service.SearchAsync(query, cancellationToken));
        }

        /// <summary>A single goods receipt with the lines it posted.</summary>
        [HttpGet("{id:guid}")]
        [ProducesResponseType(typeof(GoodsReceiptDetailDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
        {
            return Ok(await _service.GetDetailAsync(id, cancellationToken));
        }
    }
}
