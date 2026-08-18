using Application.DTOs;
using Core.Authorization;
using Core.Entities;

namespace Application.Specifications
{
    public sealed class PurchaseOrdersWithFilterSpecification
        : BaseSpecification<PurchaseOrder, PurchaseOrderResponseDto>
    {
        public PurchaseOrdersWithFilterSpecification(PurchaseOrderQuery query, AccessScope scope)
            : base(po => new PurchaseOrderResponseDto
            {
                Id = po.Id,
                OrderNumber = po.OrderNumber,
                SubTotal = po.SubTotal,
                GstAmount = po.GstAmount,
                TotalAmount = po.TotalAmount,
                CreatedAt = po.CreatedAt
            })
        {
            AddCriteria(po => po.IsActive);

            // An order carries no depot of its own — it belongs wherever the request it fulfils was raised.
            // Narrowed to what the caller may see. Written as a positive test
            // rather than "unless restricted": a bug that leaves the scope empty
            // then hides rows instead of exposing them.
            if (!scope.IsUnrestricted)
            {
                var depots = scope.DepotIds;
                var divisions = scope.DivisionIds;

                AddCriteria(x =>
                    depots.Contains(x.PurchaseRequest.DepotId) ||
                    divisions.Contains(x.PurchaseRequest.Depot.DivisionId));
            }

            if (query.FromDate.HasValue)
            {
                var from = query.FromDate.Value;
                AddCriteria(po => po.CreatedAt >= from);
            }

            if (query.ToDateExclusive.HasValue)
            {
                // Exclusive, so the end date itself is included. The bound is
                // computed by the query object, which also pinned it to UTC.
                var to = query.ToDateExclusive.Value;
                AddCriteria(po => po.CreatedAt < to);
            }

            var search = query.NormalizedSearch;
            if (search is not null)
            {
                var lowered = search.ToLower();
                AddCriteria(po => po.OrderNumber.ToLower().Contains(lowered));
            }

            switch (query.SortBy?.ToLowerInvariant())
            {
                case "number":
                    if (query.SortDescending) ApplyOrderByDescending(po => po.OrderNumber);
                    else ApplyOrderBy(po => po.OrderNumber);
                    break;

                case "total":
                    if (query.SortDescending) ApplyOrderByDescending(po => po.TotalAmount);
                    else ApplyOrderBy(po => po.TotalAmount);
                    break;

                default:
                    if (query.SortDescending) ApplyOrderBy(po => po.CreatedAt);
                    else ApplyOrderByDescending(po => po.CreatedAt);
                    break;
            }

            ApplyPaging(query.Skip, query.PageSize);
        }
    }

    public sealed class PurchaseOrderByIdSpecification : BaseSpecification<PurchaseOrder>
    {
        public PurchaseOrderByIdSpecification(Guid id, AccessScope scope, bool track = false)
            : base(po => po.Id == id)
        {
            // Scoped like the list. Filtering only the list leaves fetch-by-id open, which is the half-fix that makes row-level security look done.
            // Narrowed to what the caller may see. Written as a positive test
            // rather than "unless restricted": a bug that leaves the scope empty
            // then hides rows instead of exposing them.
            if (!scope.IsUnrestricted)
            {
                var depots = scope.DepotIds;
                var divisions = scope.DivisionIds;

                AddCriteria(x =>
                    depots.Contains(x.PurchaseRequest.DepotId) ||
                    divisions.Contains(x.PurchaseRequest.Depot.DivisionId));
            }

            AddInclude($"{nameof(PurchaseOrder.Items)}.{nameof(PurchaseOrderItem.Part)}");
            AddInclude(po => po.PurchaseRequest);
            EnableSplitQuery();

            if (track)
            {
                EnableTracking();
            }
        }
    }
}
