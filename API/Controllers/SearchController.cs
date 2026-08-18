using Application.DTOs;
using Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [ApiController]
    [Route("api/search")]
    [Authorize]
    [Produces("application/json")]
    public class SearchController : ControllerBase
    {
        private readonly ISearchService _service;

        public SearchController(ISearchService service)
        {
            _service = service;
        }

        /// <summary>Searches parts, purchase requests, orders, receipts and tyres at once.</summary>
        /// <remarks>
        /// Results are grouped by type and filtered to what the caller may see, so
        /// the palette cannot become a way to discover another depot's documents by
        /// typing their numbers.
        ///
        /// A term shorter than two characters returns nothing rather than most of
        /// the database.
        /// </remarks>
        [HttpGet]
        [ProducesResponseType(typeof(SearchResultsDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<SearchResultsDto>> Search(
            [FromQuery] string? q,
            CancellationToken cancellationToken)
        {
            return Ok(await _service.SearchAsync(q, cancellationToken));
        }
    }
}
