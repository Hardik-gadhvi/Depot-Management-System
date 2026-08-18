using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Core.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [ApiController]
    [Route("api/purchase-requests")]
    [Authorize]
    [Produces("application/json")]
    public class PurchaseRequestController : ControllerBase
    {
        private readonly IPurchaseRequestService _service;
        private readonly ICurrentUserService _currentUser;

        public PurchaseRequestController(
            IPurchaseRequestService service,
            ICurrentUserService currentUser)
        {
            _service = service;
            _currentUser = currentUser;
        }

        /// <summary>Raises a purchase request, as Draft or Submitted.</summary>
        [HttpPost]
        [Authorize(Roles = DmsRoles.AdminOrDepotManager)]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> Create(
            CreatePurchaseRequestDto dto,
            CancellationToken cancellationToken)
        {
            var id = await _service.CreateAsync(
                dto, _currentUser.GetRequiredUserId(), cancellationToken);

            return CreatedAtAction(nameof(GetById), new { id }, new { purchaseRequestId = id });
        }

        /// <summary>Searchable, filterable, paged purchase requests.</summary>
        /// <remarks>
        /// Filter by depot, status and creation date range. Sort by
        /// <c>created</c> (default, newest first), <c>number</c> or <c>status</c>.
        /// </remarks>
        [HttpGet]
        [ProducesResponseType(typeof(PagedResponse<PurchaseRequestResponseDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Search(
            [FromQuery] PurchaseRequestQuery query,
            CancellationToken cancellationToken)
        {
            return Ok(await _service.SearchAsync(query, cancellationToken));
        }

        /// <summary>Full request detail, including its lines and workflow timeline.</summary>
        [HttpGet("{id:guid}")]
        [ProducesResponseType(typeof(PurchaseRequestDetailDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
        {
            return Ok(await _service.GetDetailAsync(id, cancellationToken));
        }

        // --- Workflow -------------------------------------------------------
        // One endpoint per transition. There is deliberately no "set status"
        // endpoint: the legal moves are decided by the domain state machine, not
        // by whatever value a client sends.

        /// <summary>Sends a draft to the division for a decision.</summary>
        /// <response code="422">The request is not in a state that can be submitted.</response>
        [HttpPost("{id:guid}/submit")]
        [Authorize(Roles = DmsRoles.AdminOrDepotManager)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> Submit(Guid id, CancellationToken cancellationToken)
        {
            await _service.SubmitAsync(id, _currentUser.GetRequiredUserId(), cancellationToken);
            return NoContent();
        }

        /// <summary>Approves a submitted request, allowing an order to be raised.</summary>
        /// <response code="403">The approver raised the request.</response>
        [HttpPost("{id:guid}/approve")]
        [Authorize(Roles = DmsRoles.AdminOrDivisionManager)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> Approve(Guid id, CancellationToken cancellationToken)
        {
            await _service.ApproveAsync(id, _currentUser.GetRequiredUserId(), cancellationToken);
            return NoContent();
        }

        /// <summary>Rejects a submitted request. The reason is recorded and is required.</summary>
        [HttpPost("{id:guid}/reject")]
        [Authorize(Roles = DmsRoles.AdminOrDivisionManager)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> Reject(
            Guid id,
            RejectPurchaseRequestDto dto,
            CancellationToken cancellationToken)
        {
            await _service.RejectAsync(
                id, _currentUser.GetRequiredUserId(), dto.Reason, cancellationToken);

            return NoContent();
        }

        /// <summary>Withdraws a request before a decision has been made.</summary>
        [HttpPost("{id:guid}/cancel")]
        [Authorize(Roles = DmsRoles.AdminOrDepotManager)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
        {
            await _service.CancelAsync(id, _currentUser.GetRequiredUserId(), cancellationToken);
            return NoContent();
        }
    }
}
