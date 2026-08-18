using Application.DTOs;
using Core.Authorization;
using Core.Entities;

namespace Application.Specifications
{
    public sealed class GoodsReceiptsWithFilterSpecification
        : BaseSpecification<GoodsReceiptNote, GoodsReceiptSummaryDto>
    {
        public GoodsReceiptsWithFilterSpecification(GoodsReceiptQuery query, AccessScope scope)
            : base(grn => new GoodsReceiptSummaryDto
            {
                Id = grn.Id,
                GrnNumber = grn.GrnNumber,
                ReceivedDate = grn.ReceivedDate,
                PurchaseOrderId = grn.PurchaseOrderId,
                PurchaseOrderNumber = grn.PurchaseOrder.OrderNumber,
                DepotId = grn.DepotId,
                DepotName = grn.Depot.Name,
                LineCount = grn.Items.Count,
                // Summed in the projection so the list does not have to load the
                // lines just to total them.
                TotalQuantity = grn.Items.Sum(i => i.ReceivedQuantity)
            })
        {
            AddCriteria(grn => grn.IsActive);

            // Narrowed to what the caller may see. Written as a positive
            // test rather than "unless restricted": a bug that leaves the
            // scope empty then hides rows instead of exposing them.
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
                AddCriteria(grn => grn.DepotId == query.DepotId.Value);
            }

            if (query.PurchaseOrderId.HasValue)
            {
                AddCriteria(grn => grn.PurchaseOrderId == query.PurchaseOrderId.Value);
            }

            if (query.FromDate.HasValue)
            {
                var from = query.FromDate.Value;
                AddCriteria(grn => grn.ReceivedDate >= from);
            }

            if (query.ToDateExclusive.HasValue)
            {
                // Exclusive, so the end date itself is included. The bound is
                // computed by the query object, which also pinned it to UTC.
                var to = query.ToDateExclusive.Value;
                AddCriteria(grn => grn.ReceivedDate < to);
            }

            var search = query.NormalizedSearch;
            if (search is not null)
            {
                var lowered = search.ToLower();
                AddCriteria(grn =>
                    grn.GrnNumber.ToLower().Contains(lowered) ||
                    grn.PurchaseOrder.OrderNumber.ToLower().Contains(lowered));
            }

            switch (query.SortBy?.ToLowerInvariant())
            {
                case "number":
                    if (query.SortDescending) ApplyOrderByDescending(g => g.GrnNumber);
                    else ApplyOrderBy(g => g.GrnNumber);
                    break;

                default:
                    // Most recently received first.
                    if (query.SortDescending) ApplyOrderBy(g => g.ReceivedDate);
                    else ApplyOrderByDescending(g => g.ReceivedDate);
                    break;
            }

            ApplyPaging(query.Skip, query.PageSize);
        }
    }

    public sealed class GoodsReceiptByIdSpecification : BaseSpecification<GoodsReceiptNote>
    {
        public GoodsReceiptByIdSpecification(Guid id, AccessScope scope)
            : base(grn => grn.Id == id)
        {
            // Scoped like the list, so a receipt cannot be read by guessing its id.
            // Narrowed to what the caller may see. Written as a positive test
            // rather than "unless restricted": a bug that leaves the scope empty
            // then hides rows instead of exposing them.
            if (!scope.IsUnrestricted)
            {
                var depots = scope.DepotIds;
                var divisions = scope.DivisionIds;

                AddCriteria(x =>
                    depots.Contains(x.DepotId) ||
                    divisions.Contains(x.Depot.DivisionId));
            }

            AddInclude(grn => grn.PurchaseOrder);
            AddInclude(grn => grn.Depot);
            AddInclude($"{nameof(GoodsReceiptNote.Items)}.{nameof(GoodsReceiptItem.Part)}");
            EnableSplitQuery();
        }
    }
}
