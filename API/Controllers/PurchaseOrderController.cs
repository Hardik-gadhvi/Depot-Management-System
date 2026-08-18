using Application.Common;
using Core.Common;
using Application.DTOs;
using Core.Exceptions;
using Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [ApiController]
    [Route("api/purchase-orders")]
    [Authorize]
    [Produces("application/json")]
    public class PurchaseOrderController : ControllerBase
    {
        private readonly IPurchaseOrderService _service;
        private readonly ICurrentUserService _currentUser;

        public PurchaseOrderController(
            IPurchaseOrderService service,
            ICurrentUserService currentUser)
        {
            _service = service;
            _currentUser = currentUser;
        }

        /// <summary>
        /// Raises a purchase order against an approved request.
        /// Restricted to division-level roles: creating the order currently also
        /// approves the request.
        /// </summary>
        [HttpPost]
        [Authorize(Roles = DmsRoles.AdminOrDivisionManager)]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Create(
            CreatePurchaseOrderDto dto,
            CancellationToken cancellationToken)
        {
            var id = await _service.CreateAsync(
                dto, _currentUser.GetRequiredUserId(), cancellationToken);

            return CreatedAtAction(nameof(GetById), new { id }, new { purchaseOrderId = id });
        }

        /// <summary>Searchable, filterable, paged purchase orders.</summary>
        [HttpGet]
        [ProducesResponseType(typeof(PagedResponse<PurchaseOrderResponseDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Search(
            [FromQuery] PurchaseOrderQuery query,
            CancellationToken cancellationToken)
        {
            return Ok(await _service.SearchAsync(query, cancellationToken));
        }

        [HttpGet("{id:guid}")]
        [ProducesResponseType(typeof(PurchaseOrderDetailDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
        {
            return Ok(await _service.GetDetailAsync(id, cancellationToken));
        }
    }
}
