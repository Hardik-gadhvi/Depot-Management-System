using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Application.Specifications;
using Core.Entities;
using Core.Exceptions;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Threading;
using System.Threading.Tasks;

namespace Infrastructure.Services
{
    /// <summary>
    /// Read side of the stock ledger. Writes go through GoodsReceiptService and
    /// StockIssueService, which own the transactional rules.
    /// </summary>
    public class StockService : IStockService
    {
        private readonly DataContext _context;
        private readonly IRepository<StockLedger> _stock;
        private readonly IRepository<StockLedgerHistory> _movements;
        private readonly ICurrentUserService _currentUser;

        public StockService(
            DataContext context,
            IRepository<StockLedger> stock,
            IRepository<StockLedgerHistory> movements,
            ICurrentUserService currentUser)
        {
            _context = context;
            _stock = stock;
            _movements = movements;
            _currentUser = currentUser;
        }

        public Task<PagedResponse<StockBalanceDto>> SearchAsync(
            StockQuery query,
            CancellationToken cancellationToken = default)
        {
            return _stock.PagedListAsync(
                new StockBalancesWithFilterSpecification(query, _currentUser.Scope),
                query.PageNumber,
                query.PageSize,
                cancellationToken);
        }

        public async Task<IReadOnlyList<StockBalanceDto>> ListForExportAsync(
            StockQuery query,
            CancellationToken cancellationToken = default)
        {
            var specification = new StockBalancesWithFilterSpecification(query, _currentUser.Scope, applyPaging: false);

            // Counted before the rows are fetched, so an over-large export is
            // refused without ever materialising it.
            var total = await _stock.CountAsync(specification, cancellationToken);

            if (total > IStockService.ExportRowLimit)
            {
                throw new BusinessRuleException(
                    $"That export would contain {total:N0} rows.",
                    new[]
                    {
                        $"Exports are limited to {IStockService.ExportRowLimit:N0} rows. " +
                        "Narrow it by depot or category and try again."
                    });
            }

            return await _stock.ListAsync(specification, cancellationToken);
        }

        public async Task<PagedResponse<StockMovementDto>> SearchMovementsAsync(
            StockLedgerQuery query,
            CancellationToken cancellationToken = default)
        {
            var page = await _movements.PagedListAsync(
                new StockMovementsWithFilterSpecification(query, _currentUser.Scope),
                query.PageNumber,
                query.PageSize,
                cancellationToken);

            await ResolveNamesAsync(page.Items, cancellationToken);

            return page;
        }

        /// <summary>
        /// Fills in the acting user and source document for the rows on this page.
        ///
        /// Both are plain Guids rather than navigation properties — ActionByUserId
        /// so history survives a user being removed, and SourceDocumentId because
        /// it is polymorphic. Two bounded lookups keyed on the page's ids is
        /// cheaper and clearer than forcing either into a join.
        /// </summary>
        private async Task ResolveNamesAsync(
            IReadOnlyList<StockMovementDto> rows,
            CancellationToken cancellationToken)
        {
            if (rows.Count == 0)
            {
                return;
            }

            var userIds = rows.Select(r => r.ActionByUserId).Distinct().ToList();

            var users = await _context.Users
                .AsNoTracking()
                .Where(u => userIds.Contains(u.Id))
                .Select(u => new { u.Id, u.UserName })
                .ToDictionaryAsync(u => u.Id, u => u.UserName, cancellationToken);

            var documentIds = rows
                .Where(r => r.SourceDocumentId.HasValue)
                .Select(r => r.SourceDocumentId!.Value)
                .Distinct()
                .ToList();

            var documents = documentIds.Count == 0
                ? new Dictionary<Guid, string>()
                : await _context.GoodsReceiptNotes
                    .AsNoTracking()
                    .Where(g => documentIds.Contains(g.Id))
                    .Select(g => new { g.Id, g.GrnNumber })
                    .ToDictionaryAsync(g => g.Id, g => g.GrnNumber, cancellationToken);

            foreach (var row in rows)
            {
                row.ActionByUserName = users.GetValueOrDefault(row.ActionByUserId);

                if (row.SourceDocumentId.HasValue)
                {
                    row.SourceDocumentNumber =
                        documents.GetValueOrDefault(row.SourceDocumentId.Value);
                }
            }
        }
    }
}
