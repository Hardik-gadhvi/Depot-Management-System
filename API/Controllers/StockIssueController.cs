using Core.Common;
using Application.DTOs;
using Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [ApiController]
    [Route("api/stock-issue")]
    [Authorize]
    [Produces("application/json")]
    public class StockIssueController : ControllerBase
    {
        private readonly IStockIssueService _service;
        private readonly ICurrentUserService _currentUser;

        public StockIssueController(
            IStockIssueService service,
            ICurrentUserService currentUser)
        {
            _service = service;
            _currentUser = currentUser;
        }

        /// <summary>Issues stock out of a depot, reducing the ledger balance.</summary>
        /// <response code="204">Stock issued.</response>
        /// <response code="422">Insufficient stock, or the part is not held at this depot.</response>
        [HttpPost]
        [Authorize(Roles = DmsRoles.AdminOrDepotManager)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> Issue(
            CreateStockIssueDto dto,
            CancellationToken cancellationToken)
        {
            await _service.IssueAsync(dto, _currentUser.GetRequiredUserId(), cancellationToken);

            return NoContent();
        }
    }
}
