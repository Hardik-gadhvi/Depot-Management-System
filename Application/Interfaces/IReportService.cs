using Application.DTOs;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Interfaces
{
    /// <summary>
    /// The aggregate reports.
    ///
    /// Separate from <see cref="IStockService"/> and the procurement services
    /// because it answers a different kind of question: those return rows a user
    /// acts on, these return counts a user reasons about. Mixing them would put a
    /// GROUP BY next to a worklist and make it unclear which is which.
    ///
    /// Every figure is aggregated in the database. The temptation on a report is
    /// to load the rows and count them in memory, which is what makes these
    /// screens quietly become the slowest page in an application.
    /// </summary>
    public interface IReportService
    {
        Task<StockSummaryDto> GetStockSummaryAsync(
            StockSummaryQuery query,
            CancellationToken cancellationToken = default);

        Task<ProcurementReportDto> GetProcurementSummaryAsync(
            ProcurementSummaryQuery query,
            CancellationToken cancellationToken = default);
    }
}
