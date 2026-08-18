using Core.Common;
using Application.DTOs;
using Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace API.Controllers
{
    [ApiController]
    [Route("api/depots")]
    [Authorize]
    public class DepotController : ControllerBase
    {
        private readonly IDepotService _service;

        public DepotController(IDepotService service)
        {
            _service = service;
        }

        [HttpPost]
        [Authorize(Roles = DmsRoles.AdminOrDivisionManager)]
        public async Task<IActionResult> Create(CreateDepotDto dto)
        {
            var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            return Ok(await _service.CreateAsync(dto, userId));
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            return Ok(await _service.GetAllAsync());
        }
    }

}
