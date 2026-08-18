using Application.DTOs;
using Core.Authorization;
using Core.Entities;
using Core.Enums;

namespace Application.Specifications
{
    public sealed class PurchaseRequestsWithFilterSpecification
        : BaseSpecification<PurchaseRequest, PurchaseRequestResponseDto>
    {
        public PurchaseRequestsWithFilterSpecification(
            PurchaseRequestQuery query, AccessScope scope)
            : base(pr => new PurchaseRequestResponseDto
            {
                Id = pr.Id,
                RequestNumber = pr.RequestNumber,
                StatusId = (int)pr.Status,
                StatusName = pr.Status.ToString(),
                DepotId = pr.DepotId,
                CreatedAt = pr.CreatedAt
            })
        {
            AddCriteria(pr => pr.IsActive);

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
                AddCriteria(pr => pr.DepotId == query.DepotId.Value);
            }

            if (query.Status.HasValue)
            {
                AddCriteria(pr => pr.Status == query.Status.Value);
            }

            if (query.FromDate.HasValue)
            {
                var from = query.FromDate.Value;
                AddCriteria(pr => pr.CreatedAt >= from);
            }

            if (query.ToDateExclusive.HasValue)
            {
                // Exclusive, so the end date itself is included. The bound is
                // computed by the query object, which also pinned it to UTC.
                var to = query.ToDateExclusive.Value;
                AddCriteria(pr => pr.CreatedAt < to);
            }

            var search = query.NormalizedSearch;
            if (search is not null)
            {
                var lowered = search.ToLower();
                AddCriteria(pr => pr.RequestNumber.ToLower().Contains(lowered));
            }

            switch (query.SortBy?.ToLowerInvariant())
            {
                case "number":
                    if (query.SortDescending) ApplyOrderByDescending(pr => pr.RequestNumber);
                    else ApplyOrderBy(pr => pr.RequestNumber);
                    break;

                case "status":
                    if (query.SortDescending) ApplyOrderByDescending(pr => pr.Status);
                    else ApplyOrderBy(pr => pr.Status);
                    break;

                default:
                    // Newest first: a worklist is read from the top.
                    if (query.SortDescending) ApplyOrderBy(pr => pr.CreatedAt);
                    else ApplyOrderByDescending(pr => pr.CreatedAt);
                    break;
            }

            ApplyPaging(query.Skip, query.PageSize);
        }
    }

    /// <summary>
    /// A single request with everything a detail page shows, in one round trip.
    /// Split query because two collections would otherwise multiply rows.
    /// </summary>
    public sealed class PurchaseRequestByIdSpecification : BaseSpecification<PurchaseRequest>
    {
        public PurchaseRequestByIdSpecification(Guid id, AccessScope scope)
            : base(pr => pr.Id == id)
        {
            // The detail view is scoped as well as the list. Filtering only the
            // list leaves the id guessable-by-enumeration route wide open, which
            // is the half-fix that makes row-level security look done.
            if (!scope.IsUnrestricted)
            {
                var depots = scope.DepotIds;
                var divisions = scope.DivisionIds;

                AddCriteria(x =>
                    depots.Contains(x.DepotId) ||
                    divisions.Contains(x.Depot.DivisionId));
            }


            AddInclude(pr => pr.Depot);
            AddInclude(pr => pr.RequestedByUser);
            AddInclude(pr => pr.ApprovedByUser!);
            AddInclude($"{nameof(PurchaseRequest.Items)}.{nameof(PurchaseRequestItem.Part)}");
            EnableSplitQuery();
        }
    }

    /// <summary>Requests awaiting a decision, for the approval queue and dashboard.</summary>
    public sealed class AwaitingApprovalSpecification : BaseSpecification<PurchaseRequest>
    {
        public AwaitingApprovalSpecification(Guid? depotId = null)
            : base(pr => pr.IsActive && pr.Status == PurchaseRequestStatus.Submitted)
        {
            if (depotId.HasValue)
            {
                AddCriteria(pr => pr.DepotId == depotId.Value);
            }

            ApplyOrderBy(pr => pr.CreatedAt);
        }
    }
}
