using Application.Common;
using Application.DTOs;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Interfaces
{
    public interface IStockService
    {
        /// <summary>Largest export the server will assemble in one request.</summary>
        const int ExportRowLimit = 10_000;

        Task<PagedResponse<StockBalanceDto>> SearchAsync(
            StockQuery query,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Every balance matching the filter, unpaged, for export.
        ///
        /// Refuses rather than truncates when the filter matches more than
        /// <see cref="ExportRowLimit"/> rows: a file that silently is not the whole
        /// answer is worse than no file, because nothing in a CSV can say so.
        /// </summary>
        Task<IReadOnlyList<StockBalanceDto>> ListForExportAsync(
            StockQuery query,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// The movement history — the audit trail behind every balance.
        /// </summary>
        Task<PagedResponse<StockMovementDto>> SearchMovementsAsync(
            StockLedgerQuery query,
            CancellationToken cancellationToken = default);
    }
}
