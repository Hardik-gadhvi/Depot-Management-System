using Application.DTOs;
using Application.Interfaces;
using Core.Enums;
using Infrastructure.Data;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Infrastructure.Services
{
    public class StockIssueService : IStockIssueService
    {
        private readonly DataContext _context;
        private readonly IUnitOfWork _unitOfWork;
        private readonly StockPoster _stockPoster;
        private readonly ILogger<StockIssueService> _logger;

        private readonly ICurrentUserService _currentUser;

        public StockIssueService(
            DataContext context,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            ILogger<StockIssueService> logger)
        {
            _currentUser = currentUser;
            _context = context;
            _unitOfWork = unitOfWork;
            _stockPoster = new StockPoster(context);
            _logger = logger;
        }

        public async Task IssueAsync(
            CreateStockIssueDto dto,
            Guid issuedByUserId,
            CancellationToken cancellationToken = default)
        {
            // All lines land together or none do. A partial issue would leave some
            // parts decremented and the rest not, with no record of which.
            await using var transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);

            await _context.EnsureDepotIsInScopeAsync(_currentUser.Scope, dto.DepotId, cancellationToken);
            await _context.EnsurePartsExistAsync(dto.Items.Select(i => i.PartId), cancellationToken);

            var now = DateTime.UtcNow;

            foreach (var item in dto.Items)
            {
                await _stockPoster.PostAsync(
                    dto.DepotId,
                    item.PartId,
                    -item.Quantity,
                    TransactionType.ISSUE,
                    issuedByUserId,
                    now,
                    sourceDocumentId: null,
                    reason: dto.Reason,
                    cancellationToken);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation(
                "Stock issued from depot {DepotId} by {UserId} for {Reason}, {LineCount} lines",
                dto.DepotId, issuedByUserId, dto.Reason, dto.Items.Count);
        }
    }
}
