using Core.Authorization;
using Core.Entities;

namespace Infrastructure.Data
{
    /// <summary>
    /// Narrows a query to what the caller may see.
    ///
    /// The specifications carry their own copy of this because they compose
    /// predicates rather than queries. These exist for the services that build an
    /// <see cref="IQueryable{T}"/> directly — the reports and the search — where
    /// the alternative was the same four lines written out eight times, with the
    /// obvious consequence: the reports were written without them and counted
    /// every depot in the country for everybody.
    ///
    /// One method per entity rather than one generic method taking two key
    /// selectors: combining selector expressions by hand produces a tree EF
    /// cannot translate, and the cleverness would buy nothing over five short
    /// methods that each say plainly how their type reaches a depot.
    /// </summary>
    internal static class ScopeFilters
    {
        public static IQueryable<StockLedger> WithinScope(
            this IQueryable<StockLedger> query, AccessScope scope)
        {
            if (scope.IsUnrestricted) return query;

            var depots = scope.DepotIds;
            var divisions = scope.DivisionIds;

            return query.Where(x =>
                depots.Contains(x.DepotId) || divisions.Contains(x.Depot.DivisionId));
        }

        public static IQueryable<PurchaseRequest> WithinScope(
            this IQueryable<PurchaseRequest> query, AccessScope scope)
        {
            if (scope.IsUnrestricted) return query;

            var depots = scope.DepotIds;
            var divisions = scope.DivisionIds;

            return query.Where(x =>
                depots.Contains(x.DepotId) || divisions.Contains(x.Depot.DivisionId));
        }

        /// <summary>An order has no depot of its own — it belongs where its request was raised.</summary>
        public static IQueryable<PurchaseOrder> WithinScope(
            this IQueryable<PurchaseOrder> query, AccessScope scope)
        {
            if (scope.IsUnrestricted) return query;

            var depots = scope.DepotIds;
            var divisions = scope.DivisionIds;

            return query.Where(x =>
                depots.Contains(x.PurchaseRequest.DepotId) ||
                divisions.Contains(x.PurchaseRequest.Depot.DivisionId));
        }

        public static IQueryable<GoodsReceiptNote> WithinScope(
            this IQueryable<GoodsReceiptNote> query, AccessScope scope)
        {
            if (scope.IsUnrestricted) return query;

            var depots = scope.DepotIds;
            var divisions = scope.DivisionIds;

            return query.Where(x =>
                depots.Contains(x.DepotId) || divisions.Contains(x.Depot.DivisionId));
        }

        public static IQueryable<Tyre> WithinScope(
            this IQueryable<Tyre> query, AccessScope scope)
        {
            if (scope.IsUnrestricted) return query;

            var depots = scope.DepotIds;
            var divisions = scope.DivisionIds;

            return query.Where(x =>
                depots.Contains(x.DepotId) || divisions.Contains(x.Depot.DivisionId));
        }

        /// <summary>
        /// Divisions the caller has any reach into — their own, plus the ones
        /// holding depots they work at.
        /// </summary>
        public static IQueryable<Division> WithinScope(
            this IQueryable<Division> query, AccessScope scope)
        {
            if (scope.IsUnrestricted) return query;

            var depots = scope.DepotIds;
            var divisions = scope.DivisionIds;

            return query.Where(x =>
                divisions.Contains(x.Id) || x.Depots.Any(depot => depots.Contains(depot.Id)));
        }
    }
}
