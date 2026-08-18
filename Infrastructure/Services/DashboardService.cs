using Application.DTOs;
using Application.Interfaces;
using Core.Enums;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Services
{
    public class DashboardService : IDashboardService
    {
        private const int RecentCount = 5;
        private const int AlertCount = 5;

        private readonly DataContext _context;
        private readonly ICurrentUserService _currentUser;

        public DashboardService(DataContext context, ICurrentUserService currentUser)
        {
            _context = context;
            _currentUser = currentUser;
        }

        public async Task<DashboardSummaryDto> GetSummaryAsync(
            CancellationToken cancellationToken = default)
        {
            var weekStart = DateTime.UtcNow.Date.AddDays(-7);
            var scope = _currentUser.Scope;

            // Scoped like every list. Without this a depot manager's dashboard
            // counted the whole organisation and named other divisions' depots in
            // the alert list — a leak that arrives as a number, with no row to
            // click and nothing on the screen suggesting it is wrong.
            var requests = _context.PurchaseRequests
                .AsNoTracking().Where(x => x.IsActive).WithinScope(scope);

            var stock = _context.StockLedgers
                .AsNoTracking().Where(x => x.IsActive).WithinScope(scope);

            // One round trip per table rather than one per figure.
            //
            // These were eleven separate COUNT queries — eleven network waits on a
            // screen whose entire job is to load quickly, each one re-reading the
            // same rows to ask a slightly different question. Conditional
            // aggregation asks them all in a single pass.
            //
            // GroupBy over a constant is how EF expresses "aggregate the whole
            // set". An empty table produces no group at all, which is what the
            // fallback is for.
            var procurementCounts = await requests
                .GroupBy(_ => 1)
                .Select(g => new ProcurementCounts(
                    g.Count(x => x.Status == PurchaseRequestStatus.Draft),
                    g.Count(x => x.Status == PurchaseRequestStatus.Submitted),
                    g.Count(x => x.Status == PurchaseRequestStatus.Approved),
                    // Approved but not yet ordered — the actionable queue for a buyer.
                    g.Count(x => x.Status == PurchaseRequestStatus.Approved &&
                                 !_context.PurchaseOrders.Any(
                                     po => po.PurchaseRequestId == x.Id && po.IsActive))))
                .FirstOrDefaultAsync(cancellationToken) ?? ProcurementCounts.Empty;

            var procurement = new ProcurementSummaryDto
            {
                Draft = procurementCounts.Draft,
                AwaitingApproval = procurementCounts.AwaitingApproval,
                Approved = procurementCounts.Approved,
                ReadyToOrder = procurementCounts.ReadyToOrder,

                PurchaseOrders = await _context.PurchaseOrders
                    .AsNoTracking()
                    .Where(x => x.IsActive)
                    .WithinScope(scope)
                    .CountAsync(cancellationToken),

                ReceiptsThisWeek = await _context.GoodsReceiptNotes
                    .AsNoTracking()
                    .Where(x => x.IsActive && x.ReceivedDate >= weekStart)
                    .WithinScope(scope)
                    .CountAsync(cancellationToken)
            };

            var stockCounts = await stock
                .GroupBy(_ => 1)
                .Select(g => new StockCounts(
                    g.Count(),
                    // Only parts with a reorder level set: a level of zero means
                    // "not tracked", not "everything is low".
                    g.Count(x => x.Part.ReorderLevel > 0 &&
                                 x.AvailableQuantity <= x.Part.ReorderLevel &&
                                 x.AvailableQuantity > 0),
                    g.Count(x => x.AvailableQuantity == 0),
                    g.Count(x => x.AvailableQuantity < 0)))
                .FirstOrDefaultAsync(cancellationToken) ?? StockCounts.Empty;

            var inventory = new InventorySummaryDto
            {
                // Deliberately not scoped: this is the size of the parts catalogue,
                // which is shared master data, not a measure of anyone's stock.
                TotalParts = await _context.Parts
                    .AsNoTracking()
                    .CountAsync(x => x.IsActive, cancellationToken),

                StockedLines = stockCounts.StockedLines,
                LowStock = stockCounts.LowStock,
                ZeroStock = stockCounts.ZeroStock,
                NegativeStock = stockCounts.NegativeStock
            };

            var recent = await requests
                .OrderByDescending(x => x.CreatedAt)
                .Take(RecentCount)
                .Select(x => new PurchaseRequestResponseDto
                {
                    Id = x.Id,
                    RequestNumber = x.RequestNumber,
                    StatusId = (int)x.Status,
                    StatusName = x.Status.ToString(),
                    DepotId = x.DepotId,
                    CreatedAt = x.CreatedAt
                })
                .ToListAsync(cancellationToken);

            // Worst first, by severity band rather than by raw quantity.
            //
            // Ordering by the number itself looks obvious and is not: these rows
            // are different parts in different units, so "-5" against "-3" is not a
            // comparison — it is the same mistake as totalling quantities across a
            // depot, which the reports deliberately refuse to do. A negative
            // balance outranks an empty one and an empty one outranks a merely low
            // one; within a band, part code is a stable, meaningful tie-break.
            //
            // It also happens to translate on every provider, where ORDER BY over a
            // decimal does not.
            var alerts = await stock
                .Where(x => x.AvailableQuantity <= 0
                            || (x.Part.ReorderLevel > 0 && x.AvailableQuantity <= x.Part.ReorderLevel))
                .OrderBy(x => x.AvailableQuantity < 0 ? 0 : x.AvailableQuantity == 0 ? 1 : 2)
                .ThenBy(x => x.Part.PartCode)
                .Take(AlertCount)
                .Select(x => new StockBalanceDto
                {
                    Id = x.Id,
                    DepotId = x.DepotId,
                    DepotName = x.Depot.Name,
                    PartId = x.PartId,
                    PartCode = x.Part.PartCode,
                    PartName = x.Part.PartName,
                    Unit = x.Part.Unit,
                    CategoryId = x.Part.CategoryId,
                    CategoryName = x.Part.Category.Name,
                    AvailableQuantity = x.AvailableQuantity,
                    ReorderLevel = x.Part.ReorderLevel
                })
                .ToListAsync(cancellationToken);

            return new DashboardSummaryDto
            {
                Procurement = procurement,
                Inventory = inventory,
                RecentRequests = recent,
                StockAlerts = alerts
            };
        }

        /// <summary>
        /// The conditional counts as one row each, named rather than anonymous so
        /// the projection reads as a shape instead of a tuple.
        /// </summary>
        private sealed record ProcurementCounts(
            int Draft, int AwaitingApproval, int Approved, int ReadyToOrder)
        {
            public static readonly ProcurementCounts Empty = new(0, 0, 0, 0);
        }

        private sealed record StockCounts(
            int StockedLines, int LowStock, int ZeroStock, int NegativeStock)
        {
            public static readonly StockCounts Empty = new(0, 0, 0, 0);
        }
    }
}
