using Application.DTOs;
using Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [ApiController]
    [Route("api/notifications")]
    [Authorize]
    [Produces("application/json")]
    public class NotificationController : ControllerBase
    {
        private readonly INotificationService _service;

        public NotificationController(INotificationService service)
        {
            _service = service;
        }

        /// <summary>What is waiting for you.</summary>
        /// <remarks>
        /// Computed from the state of the work rather than read from a store of
        /// notifications: nothing here can go stale, and there is no "mark as read"
        /// because an item disappears when the thing it is about is dealt with.
        ///
        /// Scoped like every list, and role-aware — approval queues are only
        /// counted for people who can approve.
        /// </remarks>
        [HttpGet]
        [ProducesResponseType(typeof(NotificationsDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<NotificationsDto>> Get(CancellationToken cancellationToken)
        {
            return Ok(await _service.GetAsync(cancellationToken));
        }
    }
}
