using Application.DTOs;
using Application.Interfaces;
using Core.Entities;
using Core.Enums;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Infrastructure.Services
{
    public class ReportService : IReportService
    {
        private readonly DataContext _context;
        private readonly ICurrentUserService _currentUser;

        public ReportService(DataContext context, ICurrentUserService currentUser)
        {
            _context = context;
            _currentUser = currentUser;
        }

        public async Task<StockSummaryDto> GetStockSummaryAsync(
            StockSummaryQuery query,
            CancellationToken cancellationToken = default)
        {
            // Scoped before anything else. A report is the worst place to leak a
            // row, because it leaks as a number: a depot manager reading "412
            // stocked lines" cannot tell that 300 of them are somebody else's, and
            // nothing on the screen invites them to ask.
            var lines = _context.StockLedgers
                .AsNoTracking()
                .Where(x => x.IsActive)
                .WithinScope(_currentUser.Scope);

            if (query.DepotId.HasValue)
            {
                lines = lines.Where(x => x.DepotId == query.DepotId.Value);
            }

            if (query.CategoryId.HasValue)
            {
                lines = lines.Where(x => x.Part.CategoryId == query.CategoryId.Value);
            }

            // Two explicit branches rather than one query with a conditional key.
            // A grouping key chosen at runtime cannot be expressed as a single
            // expression EF will translate, and the duplication here is four lines
            // against a query that would silently fall back to client evaluation.
            var grouped = query.GroupBy == StockGrouping.Category
                ? GroupByCategory(lines)
                : GroupByDepot(lines);

            var rows = await grouped
                .OrderBy(row => row.GroupName)
                .ToListAsync(cancellationToken);

            return new StockSummaryDto
            {
                GroupBy = query.GroupBy,
                Rows = rows,
                Totals = await TotalsAsync(lines, cancellationToken)
            };
        }

        public async Task<ProcurementReportDto> GetProcurementSummaryAsync(
            ProcurementSummaryQuery query,
            CancellationToken cancellationToken = default)
        {
            var scope = _currentUser.Scope;

            var requests = _context.PurchaseRequests
                .AsNoTracking().Where(x => x.IsActive).WithinScope(scope);

            var orders = _context.PurchaseOrders
                .AsNoTracking().Where(x => x.IsActive).WithinScope(scope);

            var receipts = _context.GoodsReceiptNotes
                .AsNoTracking().Where(x => x.IsActive).WithinScope(scope);

            // Each document is dated by the event that matters for it: a request by
            // when it was raised, a receipt by when the goods actually arrived —
            // which is not necessarily when the row was written.
            if (query.FromDate.HasValue)
            {
                // Already midnight UTC — the query object pins it, so nothing here
                // has to remember that a bare date carries no timezone.
                var from = query.FromDate.Value;
                requests = requests.Where(x => x.CreatedAt >= from);
                orders = orders.Where(x => x.CreatedAt >= from);
                receipts = receipts.Where(x => x.ReceivedDate >= from);
            }

            if (query.ToDateExclusive.HasValue)
            {
                // Exclusive, so a document created at 14:30 on the end date is
                // inside the range.
                var to = query.ToDateExclusive.Value;
                requests = requests.Where(x => x.CreatedAt < to);
                orders = orders.Where(x => x.CreatedAt < to);
                receipts = receipts.Where(x => x.ReceivedDate < to);
            }

            if (query.DepotId.HasValue)
            {
                var depotId = query.DepotId.Value;
                requests = requests.Where(x => x.DepotId == depotId);
                orders = orders.Where(x => x.PurchaseRequest.DepotId == depotId);
                receipts = receipts.Where(x => x.DepotId == depotId);
            }

            var byStatus = await requests
                .GroupBy(x => x.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken);

            // Money is summed in memory, following the same reasoning as
            // GoodsReceiptService: the row set is bounded by the reporting period
            // and the projection is two fields wide, and a database-side SUM over
            // decimal is not supported by every provider — including the one the
            // tests run on. Counts stay in SQL, where COUNT is universal.
            var orderValues = await orders
                .Select(x => new
                {
                    DepotId = x.PurchaseRequest.DepotId,
                    DepotName = x.PurchaseRequest.Depot.Name,
                    x.TotalAmount
                })
                .ToListAsync(cancellationToken);

            var report = new ProcurementReportDto
            {
                FromDate = query.FromDate,
                ToDate = query.ToDate,
                RequestsByStatus = AllStatuses(byStatus.ToDictionary(x => x.Status, x => x.Count)),
                Requests = byStatus.Sum(x => x.Count),
                Orders = orderValues.Count,
                Receipts = await receipts.CountAsync(cancellationToken),
                OrderValue = orderValues.Sum(x => x.TotalAmount)
            };

            var ordersByDepot = orderValues
                .GroupBy(x => new { x.DepotId, x.DepotName })
                .Select(g => new DepotOrders(
                    g.Key.DepotId, g.Key.DepotName, g.Count(), g.Sum(x => x.TotalAmount)))
                .ToList();

            report.ByDepot = await ByDepotAsync(requests, receipts, ordersByDepot, cancellationToken);

            return report;
        }

        // ---- stock ----------------------------------------------------------

        private static IQueryable<StockSummaryRowDto> GroupByDepot(IQueryable<StockLedger> lines) =>
            lines
                .GroupBy(x => new { Id = x.DepotId, Name = x.Depot.Name })
                .Select(g => new StockSummaryRowDto
                {
                    GroupId = g.Key.Id,
                    GroupName = g.Key.Name,
                    StockedLines = g.Count(),
                    InStock = g.Count(x => x.AvailableQuantity > 0),
                    BelowReorder = g.Count(x =>
                        x.Part.ReorderLevel > 0 && x.AvailableQuantity <= x.Part.ReorderLevel),
                    ZeroStock = g.Count(x => x.AvailableQuantity == 0),
                    NegativeStock = g.Count(x => x.AvailableQuantity < 0)
                });

        private static IQueryable<StockSummaryRowDto> GroupByCategory(IQueryable<StockLedger> lines) =>
            lines
                .GroupBy(x => new { Id = x.Part.CategoryId, Name = x.Part.Category.Name })
                .Select(g => new StockSummaryRowDto
                {
                    GroupId = g.Key.Id,
                    GroupName = g.Key.Name,
                    StockedLines = g.Count(),
                    InStock = g.Count(x => x.AvailableQuantity > 0),
                    BelowReorder = g.Count(x =>
                        x.Part.ReorderLevel > 0 && x.AvailableQuantity <= x.Part.ReorderLevel),
                    ZeroStock = g.Count(x => x.AvailableQuantity == 0),
                    NegativeStock = g.Count(x => x.AvailableQuantity < 0)
                });

        /// <summary>
        /// The totals row, counted over the same filtered set rather than summed
        /// from the rows above. Identical arithmetic today, but it stays right if
        /// the row list ever becomes a top-N.
        /// </summary>
        private static async Task<StockSummaryRowDto> TotalsAsync(
            IQueryable<StockLedger> lines,
            CancellationToken cancellationToken)
        {
            // One pass rather than five. These were five separate COUNT queries
            // over the same filtered rows, differing only in their predicate —
            // exactly what conditional aggregation is for.
            //
            // An empty set produces no group, hence the fallback: a report over a
            // depot with no stock must say zero, not fail.
            var totals = await lines
                .GroupBy(_ => 1)
                .Select(g => new StockSummaryRowDto
                {
                    GroupName = "All",
                    StockedLines = g.Count(),
                    InStock = g.Count(x => x.AvailableQuantity > 0),
                    BelowReorder = g.Count(x =>
                        x.Part.ReorderLevel > 0 && x.AvailableQuantity <= x.Part.ReorderLevel),
                    ZeroStock = g.Count(x => x.AvailableQuantity == 0),
                    NegativeStock = g.Count(x => x.AvailableQuantity < 0)
                })
                .FirstOrDefaultAsync(cancellationToken);

            return totals ?? new StockSummaryRowDto { GroupName = "All" };
        }

        // ---- procurement ----------------------------------------------------

        /// <summary>
        /// Fills in the statuses nobody used, in workflow order. A report that
        /// silently omits "Rejected" reads as "none were rejected" only if you
        /// already knew the row could be missing.
        /// </summary>
        private static List<StatusCountDto> AllStatuses(IReadOnlyDictionary<PurchaseRequestStatus, int> counts)
        {
            return Enum.GetValues<PurchaseRequestStatus>()
                .OrderBy(status => (int)status)
                .Select(status => new StatusCountDto
                {
                    StatusId = (int)status,
                    StatusName = status.ToString(),
                    Count = counts.TryGetValue(status, out var count) ? count : 0
                })
                .ToList();
        }

        /// <summary>Orders already grouped by depot, so the join below stays typed.</summary>
        private sealed record DepotOrders(Guid DepotId, string DepotName, int Count, decimal Value);

        /// <summary>
        /// Counts grouped by the database, joined by depot id in memory.
        ///
        /// One GROUP BY per document type, rather than one query carrying a
        /// correlated subquery per depot per type. Each is something the database
        /// can index; the join afterwards is over a handful of rows.
        ///
        /// A depot appears if it has activity of any kind, so a depot that only
        /// received goods is not silently dropped for having raised no requests.
        /// </summary>
        private async Task<List<DepotProcurementRowDto>> ByDepotAsync(
            IQueryable<PurchaseRequest> requests,
            IQueryable<GoodsReceiptNote> receipts,
            IReadOnlyCollection<DepotOrders> ordersByDepot,
            CancellationToken cancellationToken)
        {
            var requestCounts = await requests
                .GroupBy(x => new { x.DepotId, x.Depot.Name })
                .Select(g => new { g.Key.DepotId, g.Key.Name, Count = g.Count() })
                .ToListAsync(cancellationToken);

            var receiptCounts = await receipts
                .GroupBy(x => new { x.DepotId, x.Depot.Name })
                .Select(g => new { g.Key.DepotId, g.Key.Name, Count = g.Count() })
                .ToListAsync(cancellationToken);

            var names = new Dictionary<Guid, string>();

            foreach (var row in requestCounts) names[row.DepotId] = row.Name;
            foreach (var row in receiptCounts) names[row.DepotId] = row.Name;

            var orders = new Dictionary<Guid, (int Count, decimal Value)>();

            foreach (var row in ordersByDepot)
            {
                names[row.DepotId] = row.DepotName;
                orders[row.DepotId] = (row.Count, row.Value);
            }

            return names
                .Select(depot => new DepotProcurementRowDto
                {
                    DepotId = depot.Key,
                    DepotName = depot.Value,
                    Requests = requestCounts.FirstOrDefault(x => x.DepotId == depot.Key)?.Count ?? 0,
                    Orders = orders.GetValueOrDefault(depot.Key).Count,
                    OrderValue = orders.GetValueOrDefault(depot.Key).Value,
                    Receipts = receiptCounts.FirstOrDefault(x => x.DepotId == depot.Key)?.Count ?? 0
                })
                .OrderBy(row => row.DepotName)
                .ToList();
        }
    }
}
