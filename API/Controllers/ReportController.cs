using API.Reports;
using Application.DTOs;
using Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text;

namespace API.Controllers
{
    /// <summary>
    /// The aggregate reports.
    ///
    /// Open to any signed-in user, matching the list endpoints they summarise —
    /// a report that counted rows the caller may not list would be a way to read
    /// them indirectly. Note that the underlying queries are not yet scoped to the
    /// caller's division or depot; see the gap recorded in HANDOFF.md.
    /// </summary>
    [ApiController]
    [Route("api/reports")]
    [Authorize]
    [Produces("application/json")]
    public class ReportController : ControllerBase
    {
        private readonly IReportService _service;

        public ReportController(IReportService service)
        {
            _service = service;
        }

        /// <summary>Stock broken down by depot or by category.</summary>
        /// <remarks>
        /// Counts of lines only. Quantities are held in different units per part,
        /// so there is no total quantity, and a part carries no price, so there is
        /// no valuation — either would be a number with no meaning behind it.
        /// </remarks>
        [HttpGet("stock")]
        [ProducesResponseType(typeof(StockSummaryDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<StockSummaryDto>> Stock(
            [FromQuery] StockSummaryQuery query,
            CancellationToken cancellationToken)
        {
            return Ok(await _service.GetStockSummaryAsync(query, cancellationToken));
        }

        /// <summary>The stock summary as a CSV file, totals row included.</summary>
        [HttpGet("stock/export")]
        [Produces("text/csv")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> ExportStock(
            [FromQuery] StockSummaryQuery query,
            CancellationToken cancellationToken)
        {
            var report = await _service.GetStockSummaryAsync(query, cancellationToken);

            return Csv(StockSummaryExport.Write(report), StockSummaryExport.FileName(query.GroupBy));
        }

        /// <summary>Procurement activity over a period: requests, orders and receipts.</summary>
        /// <remarks>
        /// Each document is dated by the event that matters for it — a request by
        /// when it was raised, a receipt by when the goods arrived. Both bounds are
        /// inclusive dates.
        /// </remarks>
        [HttpGet("procurement")]
        [ProducesResponseType(typeof(ProcurementReportDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<ProcurementReportDto>> Procurement(
            [FromQuery] ProcurementSummaryQuery query,
            CancellationToken cancellationToken)
        {
            return Ok(await _service.GetProcurementSummaryAsync(query, cancellationToken));
        }

        /// <summary>The per-depot procurement table as a CSV file.</summary>
        [HttpGet("procurement/export")]
        [Produces("text/csv")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> ExportProcurement(
            [FromQuery] ProcurementSummaryQuery query,
            CancellationToken cancellationToken)
        {
            var report = await _service.GetProcurementSummaryAsync(query, cancellationToken);

            return Csv(ProcurementExport.Write(report), ProcurementExport.FileName(query));
        }

        /// <summary>
        /// UTF-8 with a BOM: without it Excel on Windows reads the file as the
        /// system codepage and mangles any non-ASCII name in it.
        /// </summary>
        private FileContentResult Csv(string content, string fileName)
        {
            var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetBytes(content);

            return File(bytes, "text/csv", fileName);
        }
    }
}
