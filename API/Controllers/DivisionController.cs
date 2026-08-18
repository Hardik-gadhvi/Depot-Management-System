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
    [Route("api/divisions")]
    [Authorize]
    public class DivisionController : ControllerBase
    {
        private readonly IDivisionService _service;

        public DivisionController(IDivisionService service)
        {
            _service = service;
        }

        [HttpPost]
        [Authorize(Roles = DmsRoles.Admin)]
        public async Task<IActionResult> Create(CreateDivisionDto dto)
        {
            var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var id = await _service.CreateAsync(dto, userId);
            return Ok(id);
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            return Ok(await _service.GetAllAsync());
        }
    }

}
