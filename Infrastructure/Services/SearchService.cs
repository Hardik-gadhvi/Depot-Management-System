using Application.DTOs;
using Application.Interfaces;
using Core.Authorization;
using Core.Entities;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Infrastructure.Services
{
    /// <summary>
    /// The header search.
    ///
    /// Five queries, each narrow and each scoped, assembled into one response.
    /// They are separate rather than a UNION because the projections differ and a
    /// union of five shapes would have to be widened to their union — every row
    /// carrying columns that mean nothing for four of the five types.
    ///
    /// **On performance, honestly:** these are `contains` matches, so a B-tree
    /// index cannot serve them however well the columns are indexed for lookup.
    /// One extra row per group is fetched to detect "there are more" without a
    /// second count. At demo scale this is unremarkable; the point at which it
    /// stops being so is the point to reach for PostgreSQL trigram indexes
    /// (pg_trgm) or a real full-text column, and both are a change here only.
    /// </summary>
    public class SearchService : ISearchService
    {
        private readonly DataContext _context;
        private readonly ICurrentUserService _currentUser;

        public SearchService(DataContext context, ICurrentUserService currentUser)
        {
            _context = context;
            _currentUser = currentUser;
        }

        public async Task<SearchResultsDto> SearchAsync(
            string? term,
            CancellationToken cancellationToken = default)
        {
            var trimmed = term?.Trim() ?? string.Empty;

            if (trimmed.Length < ISearchService.MinimumTermLength)
            {
                return new SearchResultsDto { Query = trimmed };
            }

            // Lowered on both sides rather than using ILike, which is
            // PostgreSQL-only and would break the SQLite tests.
            var match = trimmed.ToLower();
            var scope = _currentUser.Scope;

            // Sequential, deliberately. These five are independent and the obvious
            // "optimisation" is Task.WhenAll — which would be a bug: they share one
            // scoped DbContext, and EF throws when a second operation starts on a
            // context that is still busy. Running them concurrently needs a
            // DbContextFactory and five connections, which is a real technique and
            // the wrong trade here: the palette is debounced, each query is narrow,
            // and five short round trips cost less than five pooled connections
            // held open per keystroke.
            var groups = new List<SearchGroupDto>
            {
                await SearchPartsAsync(match, cancellationToken),
                await SearchPurchaseRequestsAsync(match, scope, cancellationToken),
                await SearchPurchaseOrdersAsync(match, scope, cancellationToken),
                await SearchGoodsReceiptsAsync(match, scope, cancellationToken),
                await SearchTyresAsync(match, scope, cancellationToken)
            };

            // An empty group is dropped rather than rendered as a heading with
            // nothing under it.
            var populated = groups.Where(group => group.Hits.Count > 0).ToList();

            return new SearchResultsDto
            {
                Query = trimmed,
                Groups = populated,
                TotalHits = populated.Sum(group => group.Hits.Count)
            };
        }

        /// <summary>
        /// Parts are master data and shared across depots, so they are not scoped.
        /// A depot manager who cannot see another depot's stock can still look up
        /// what a part number means.
        /// </summary>
        private async Task<SearchGroupDto> SearchPartsAsync(
            string match,
            CancellationToken cancellationToken)
        {
            var hits = await Take(
                _context.Parts
                    .AsNoTracking()
                    .Where(x => x.IsActive &&
                                (x.PartCode.ToLower().Contains(match) ||
                                 x.PartName.ToLower().Contains(match)))
                    .OrderBy(x => x.PartCode)
                    .Select(x => new SearchHitDto
                    {
                        Type = SearchHitType.Part,
                        TypeName = "Part",
                        Id = x.Id,
                        Title = x.PartCode,
                        Subtitle = x.PartName
                    }),
                cancellationToken);

            return Group(SearchHitType.Part, "Parts", hits);
        }

        private async Task<SearchGroupDto> SearchPurchaseRequestsAsync(
            string match,
            AccessScope scope,
            CancellationToken cancellationToken)
        {
            var query = _context.PurchaseRequests
                .AsNoTracking()
                .Where(x => x.IsActive && x.RequestNumber.ToLower().Contains(match))
                .WithinScope(scope);


            var hits = await Take(
                query
                    .OrderByDescending(x => x.CreatedAt)
                    .Select(x => new SearchHitDto
                    {
                        Type = SearchHitType.PurchaseRequest,
                        TypeName = "Purchase request",
                        Id = x.Id,
                        Title = x.RequestNumber,
                        // Status and depot: the two things that tell two requests
                        // for the same depot apart at a glance.
                        Subtitle = x.Status.ToString() + " · " + x.Depot.Name
                    }),
                cancellationToken);

            return Group(SearchHitType.PurchaseRequest, "Purchase requests", hits);
        }

        private async Task<SearchGroupDto> SearchPurchaseOrdersAsync(
            string match,
            AccessScope scope,
            CancellationToken cancellationToken)
        {
            var query = _context.PurchaseOrders
                .AsNoTracking()
                .Where(x => x.IsActive && x.OrderNumber.ToLower().Contains(match))
                .WithinScope(scope);


            var hits = await Take(
                query
                    .OrderByDescending(x => x.CreatedAt)
                    .Select(x => new SearchHitDto
                    {
                        Type = SearchHitType.PurchaseOrder,
                        TypeName = "Purchase order",
                        Id = x.Id,
                        Title = x.OrderNumber,
                        Subtitle = x.PurchaseRequest.Depot.Name
                    }),
                cancellationToken);

            return Group(SearchHitType.PurchaseOrder, "Purchase orders", hits);
        }

        private async Task<SearchGroupDto> SearchGoodsReceiptsAsync(
            string match,
            AccessScope scope,
            CancellationToken cancellationToken)
        {
            var query = _context.GoodsReceiptNotes
                .AsNoTracking()
                .Where(x => x.IsActive && x.GrnNumber.ToLower().Contains(match))
                .WithinScope(scope);


            var hits = await Take(
                query
                    .OrderByDescending(x => x.ReceivedDate)
                    .Select(x => new SearchHitDto
                    {
                        Type = SearchHitType.GoodsReceipt,
                        TypeName = "Goods receipt",
                        Id = x.Id,
                        Title = x.GrnNumber,
                        Subtitle = x.Depot.Name
                    }),
                cancellationToken);

            return Group(SearchHitType.GoodsReceipt, "Goods receipts", hits);
        }

        private async Task<SearchGroupDto> SearchTyresAsync(
            string match,
            AccessScope scope,
            CancellationToken cancellationToken)
        {
            var query = _context.Tyres
                .AsNoTracking()
                .Where(x => x.IsActive && x.TyreNumber.ToLower().Contains(match))
                .WithinScope(scope);


            var hits = await Take(
                query
                    .OrderBy(x => x.TyreNumber)
                    .Select(x => new SearchHitDto
                    {
                        Type = SearchHitType.Tyre,
                        TypeName = "Tyre",
                        Id = x.Id,
                        Title = x.TyreNumber,
                        Subtitle = x.Status.ToString() + " · " + x.Depot.Name
                    }),
                cancellationToken);

            return Group(SearchHitType.Tyre, "Tyres", hits);
        }

        /// <summary>
        /// Fetches one more than will be shown. That extra row is how "there are
        /// more" is known without running a second COUNT over the same predicate.
        /// </summary>
        private static Task<List<SearchHitDto>> Take(
            IQueryable<SearchHitDto> query,
            CancellationToken cancellationToken) =>
            query.Take(ISearchService.HitsPerGroup + 1).ToListAsync(cancellationToken);

        private static SearchGroupDto Group(
            SearchHitType type,
            string label,
            List<SearchHitDto> hits)
        {
            var hasMore = hits.Count > ISearchService.HitsPerGroup;

            return new SearchGroupDto
            {
                Type = type,
                Label = label,
                Hits = hits.Take(ISearchService.HitsPerGroup).ToList(),
                HasMore = hasMore
            };
        }
    }
}
