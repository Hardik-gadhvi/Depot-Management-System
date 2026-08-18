using API.Reports;
using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Core.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text;

namespace API.Controllers
{
    [ApiController]
    [Route("api/stock")]
    [Authorize]
    [Produces("application/json")]
    public class StockController : ControllerBase
    {
        private readonly IStockService _service;

        public StockController(IStockService service)
        {
            _service = service;
        }

        /// <summary>Current stock balances across depots.</summary>
        /// <remarks>
        /// Filter by depot, category or status (<c>InStock</c>, <c>Zero</c>,
        /// <c>Negative</c>). Sort by <c>code</c> (default), <c>quantity</c> or
        /// <c>depot</c>. A negative balance is an anomaly worth investigating.
        /// </remarks>
        [HttpGet]
        [ProducesResponseType(typeof(PagedResponse<StockBalanceDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Search(
            [FromQuery] StockQuery query,
            CancellationToken cancellationToken)
        {
            return Ok(await _service.SearchAsync(query, cancellationToken));
        }

        /// <summary>The same balances as a CSV file, unpaged.</summary>
        /// <remarks>
        /// Takes exactly the filters the list takes, so what is exported is what
        /// was on screen — with the paging removed, which is the whole point of a
        /// report. Use <c>status=BelowReorder</c> for the reorder worklist.
        /// </remarks>
        /// <response code="200">The file.</response>
        /// <response code="422">The filter matches more rows than an export allows.</response>
        [HttpGet("export")]
        [Produces("text/csv")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> Export(
            [FromQuery] StockQuery query,
            CancellationToken cancellationToken)
        {
            var rows = await _service.ListForExportAsync(query, cancellationToken);

            var csv = CsvWriter.Write(rows, StockExport.Columns);

            // UTF-8 with a BOM: without it Excel on Windows reads the file as the
            // system codepage and mangles any non-ASCII part name.
            var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetBytes(csv);

            return File(bytes, "text/csv", StockExport.FileName(query));
        }

        /// <summary>Stock ledger — every movement, signed, with its running balance.</summary>
        /// <remarks>
        /// Filter by depot, part, movement type (<c>GRN</c>, <c>ISSUE</c>,
        /// <c>ADJUSTMENT</c>) and date range. Newest first by default.
        ///
        /// Replaying the movements for a depot and part sums to that part's
        /// current balance — which is what makes a missed or duplicated posting
        /// detectable rather than invisible.
        /// </remarks>
        [HttpGet("ledger")]
        [ProducesResponseType(typeof(PagedResponse<StockMovementDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Ledger(
            [FromQuery] StockLedgerQuery query,
            CancellationToken cancellationToken)
        {
            return Ok(await _service.SearchMovementsAsync(query, cancellationToken));
        }
    }
}
