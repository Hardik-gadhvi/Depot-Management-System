using Application.DTOs;
using Core.Authorization;
using Core.Entities;

namespace Application.Specifications
{
    /// <summary>
    /// Stock balances flattened across depot, part and category.
    ///
    /// The projection is the point: without it EF would materialise three related
    /// entity graphs per row to render five columns.
    /// </summary>
    public sealed class StockBalancesWithFilterSpecification
        : BaseSpecification<StockLedger, StockBalanceDto>
    {
        public StockBalancesWithFilterSpecification(
            StockQuery query, AccessScope scope, bool applyPaging = true)
            : base(stock => new StockBalanceDto
            {
                Id = stock.Id,
                DepotId = stock.DepotId,
                DepotName = stock.Depot.Name,
                PartId = stock.PartId,
                PartCode = stock.Part.PartCode,
                PartName = stock.Part.PartName,
                Unit = stock.Part.Unit,
                CategoryId = stock.Part.CategoryId,
                CategoryName = stock.Part.Category.Name,
                AvailableQuantity = stock.AvailableQuantity,
                ReorderLevel = stock.Part.ReorderLevel
            })
        {
            AddCriteria(stock => stock.IsActive);

            if (!scope.IsUnrestricted)
            {
                var depots = scope.DepotIds;
                var divisions = scope.DivisionIds;

                AddCriteria(x =>
                    depots.Contains(x.DepotId) ||
                    divisions.Contains(x.Depot.DivisionId));
            }

            if (query.DepotId.HasValue)
            {
                AddCriteria(stock => stock.DepotId == query.DepotId.Value);
            }

            if (query.CategoryId.HasValue)
            {
                AddCriteria(stock => stock.Part.CategoryId == query.CategoryId.Value);
            }

            switch (query.Status)
            {
                case StockStatusFilter.InStock:
                    AddCriteria(stock => stock.AvailableQuantity > 0);
                    break;

                case StockStatusFilter.Zero:
                    AddCriteria(stock => stock.AvailableQuantity == 0);
                    break;

                case StockStatusFilter.Negative:
                    // Should never happen. Surfacing it is the point — a negative
                    // balance means something posted twice or out of order.
                    AddCriteria(stock => stock.AvailableQuantity < 0);
                    break;

                case StockStatusFilter.BelowReorder:
                    // A reorder level of zero means the part is not tracked, so it
                    // is excluded rather than treated as permanently short.
                    AddCriteria(stock =>
                        stock.Part.ReorderLevel > 0 &&
                        stock.AvailableQuantity <= stock.Part.ReorderLevel);
                    break;
            }

            var search = query.NormalizedSearch;
            if (search is not null)
            {
                var lowered = search.ToLower();
                AddCriteria(stock =>
                    stock.Part.PartCode.ToLower().Contains(lowered) ||
                    stock.Part.PartName.ToLower().Contains(lowered));
            }

            switch (query.SortBy?.ToLowerInvariant())
            {
                case "quantity":
                    if (query.SortDescending) ApplyOrderByDescending(s => s.AvailableQuantity);
                    else ApplyOrderBy(s => s.AvailableQuantity);
                    break;

                case "depot":
                    if (query.SortDescending) ApplyOrderByDescending(s => s.Depot.Name);
                    else ApplyOrderBy(s => s.Depot.Name);
                    break;

                case "shortfall":
                    // How far under the reorder level the line is, computed in the
                    // database. Sorting the page in memory would order the page
                    // rather than the result, which on page two is a lie.
                    if (query.SortDescending)
                        ApplyOrderByDescending(s => s.Part.ReorderLevel - s.AvailableQuantity);
                    else
                        ApplyOrderBy(s => s.Part.ReorderLevel - s.AvailableQuantity);
                    break;

                default:
                    if (query.SortDescending) ApplyOrderByDescending(s => s.Part.PartCode);
                    else ApplyOrderBy(s => s.Part.PartCode);
                    break;
            }

            if (applyPaging)
            {
                ApplyPaging(query.Skip, query.PageSize);
            }
        }
    }

    /// <summary>
    /// The movement history, newest first.
    ///
    /// The source document number is deliberately absent from this projection:
    /// SourceDocumentId is polymorphic (a GRN today, an issue document later) so
    /// it has no foreign key and cannot be joined here. The service resolves the
    /// numbers for the page's rows in one follow-up query.
    /// </summary>
    public sealed class StockMovementsWithFilterSpecification
        : BaseSpecification<StockLedgerHistory, StockMovementDto>
    {
        public StockMovementsWithFilterSpecification(StockLedgerQuery query, AccessScope scope)
            : base(h => new StockMovementDto
            {
                Id = h.Id,
                DepotId = h.DepotId,
                DepotName = h.Depot.Name,
                PartId = h.PartId,
                PartCode = h.Part.PartCode,
                PartName = h.Part.PartName,
                Unit = h.Part.Unit,
                QuantityChanged = h.QuantityChanged,
                BalanceAfter = h.BalanceAfter,
                TransactionType = h.TransactionType,
                Reason = h.Reason,
                ActionDate = h.ActionDate,
                ActionByUserId = h.ActionByUserId,
                SourceDocumentId = h.SourceDocumentId
            })
        {
            AddCriteria(h => h.IsActive);

            if (!scope.IsUnrestricted)
            {
                var depots = scope.DepotIds;
                var divisions = scope.DivisionIds;

                AddCriteria(x =>
                    depots.Contains(x.DepotId) ||
                    divisions.Contains(x.Depot.DivisionId));
            }

            if (query.DepotId.HasValue)
            {
                AddCriteria(h => h.DepotId == query.DepotId.Value);
            }

            if (query.PartId.HasValue)
            {
                AddCriteria(h => h.PartId == query.PartId.Value);
            }

            if (query.TransactionType.HasValue)
            {
                // Stored by name, so the enum is compared as a string.
                var type = query.TransactionType.Value.ToString();
                AddCriteria(h => h.TransactionType == type);
            }

            if (query.FromDate.HasValue)
            {
                var from = query.FromDate.Value;
                AddCriteria(h => h.ActionDate >= from);
            }

            if (query.ToDateExclusive.HasValue)
            {
                // Exclusive, so the end date itself is included. The bound is
                // computed by the query object, which also pinned it to UTC.
                var to = query.ToDateExclusive.Value;
                AddCriteria(h => h.ActionDate < to);
            }

            var search = query.NormalizedSearch;
            if (search is not null)
            {
                var lowered = search.ToLower();
                AddCriteria(h =>
                    h.Part.PartCode.ToLower().Contains(lowered) ||
                    h.Part.PartName.ToLower().Contains(lowered));
            }

            switch (query.SortBy?.ToLowerInvariant())
            {
                case "part":
                    if (query.SortDescending) ApplyOrderByDescending(h => h.Part.PartCode);
                    else ApplyOrderBy(h => h.Part.PartCode);
                    break;

                case "quantity":
                    if (query.SortDescending) ApplyOrderByDescending(h => h.QuantityChanged);
                    else ApplyOrderBy(h => h.QuantityChanged);
                    break;

                default:
                    // A ledger is read newest first.
                    if (query.SortDescending) ApplyOrderBy(h => h.ActionDate);
                    else ApplyOrderByDescending(h => h.ActionDate);
                    break;
            }

            ApplyPaging(query.Skip, query.PageSize);
        }
    }

    /// <summary>The balance for one part at one depot, tracked because callers adjust it.</summary>
    public sealed class StockLedgerByDepotAndPartSpecification : BaseSpecification<StockLedger>
    {
        public StockLedgerByDepotAndPartSpecification(Guid depotId, Guid partId)
            : base(stock => stock.DepotId == depotId && stock.PartId == partId)
        {
            EnableTracking();
        }
    }
}
