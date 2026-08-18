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
    [Route("api/part-categories")]
    [Authorize]
    public class PartCategoryController : ControllerBase
    {
        private readonly IPartCategoryService _service;

        public PartCategoryController(IPartCategoryService service)
        {
            _service = service;
        }

        [HttpPost]
        [Authorize(Roles = DmsRoles.AdminOrDivisionManager)]
        public async Task<IActionResult> Create(CreatePartCategoryDto dto)
        {
            var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            return Ok(await _service.CreateAsync(dto, userId));
        }

        [HttpGet("tree")]
        public async Task<IActionResult> GetTree()
        {
            return Ok(await _service.GetTreeAsync());
        }
    }

}
